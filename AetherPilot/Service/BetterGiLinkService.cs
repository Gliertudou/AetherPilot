using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AetherPilot.Model;
using AetherPilot.Utility;
using Microsoft.Win32;

namespace AetherPilot.Service
{
    /// <summary>
    /// Links BetterGI to a game session: starts BetterGI 3 seconds after the game starts through the
    /// bettergi://start URL protocol (https://www.bettergi.com/feats/command/introduce.html) and
    /// kills the BetterGI process as soon as the game exits.
    /// </summary>
    public sealed class BetterGiLinkService : IDisposable
    {
        public const string ProtocolUrl = "bettergi://start";
        public const string ProcessName = "BetterGI";
        public const int DefaultLaunchDelayMs = 3000;

        private readonly Config _config;
        private readonly Func<string?> _launchBetterGi;
        private readonly Func<int, bool> _isGameAlive;
        private readonly Func<int, bool>? _isGameWindowReady;
        private readonly Action _killBetterGi;
        private readonly Action<string>? _onLaunchFailed;
        private readonly int _delayMs;
        private readonly object _gate = new();

        private CancellationTokenSource? _pending;
        private int _linkedGamePid;
        private bool _launched;
        private bool _disposed;

        public BetterGiLinkService(Config config, Action<string>? onLaunchFailed = null)
            : this(config, LaunchViaProtocol, IsProcessAlive, KillBetterGiProcesses, onLaunchFailed, DefaultLaunchDelayMs,
                HasReadyGameWindow)
        {
        }

        /// <summary>Testable constructor with injectable launch / liveness / kill hooks.</summary>
        internal BetterGiLinkService(Config config, Func<string?> launchBetterGi, Func<int, bool> isGameAlive,
            Action killBetterGi, Action<string>? onLaunchFailed, int delayMs)
            : this(config, launchBetterGi, isGameAlive, killBetterGi, onLaunchFailed, delayMs, null)
        {
        }

        private BetterGiLinkService(Config config, Func<string?> launchBetterGi, Func<int, bool> isGameAlive,
            Action killBetterGi, Action<string>? onLaunchFailed, int delayMs, Func<int, bool>? isGameWindowReady)
        {
            _config = config;
            _launchBetterGi = launchBetterGi;
            _isGameAlive = isGameAlive;
            _isGameWindowReady = isGameWindowReady;
            _killBetterGi = killBetterGi;
            _onLaunchFailed = onLaunchFailed;
            _delayMs = Math.Max(0, delayMs);
        }

        /// <summary>The game's Unity window exists and is already drawing, so BetterGI can bind to it immediately.</summary>
        private static bool HasReadyGameWindow(int gamePid)
            => ProcessUtils.IsWindowDrawing(ProcessUtils.FindUnityWindow(gamePid));

        /// <summary>True while a game session is scheduled or linked.</summary>
        public bool HasActiveSession
        {
            get { lock (_gate) return _linkedGamePid != 0; }
        }

        /// <summary>True after BetterGI was started for the current session and not yet cleaned up.</summary>
        public bool HasLaunchedBetterGi
        {
            get { lock (_gate) return _launched; }
        }

        /// <summary>Called when the game starts (launched by us or detected by polling).</summary>
        public void OnGameStarted(int gamePid)
        {
            if (gamePid <= 0 || !_config.LinkBetterGi)
                return;

            CancellationToken token;
            bool killPrevious = false;
            lock (_gate) {
                if (_disposed)
                    return;
                if (_linkedGamePid == gamePid)
                    return;

                if (_linkedGamePid != 0) {
                    // A new game process while the previous session is still recorded: end the old session first.
                    CancelPendingLocked();
                    killPrevious = _launched;
                    _launched = false;
                }

                _linkedGamePid = gamePid;
                _launched = false;
                _pending = new CancellationTokenSource();
                token = _pending.Token;
            }

            if (killPrevious)
                SafeKill();

            _ = Task.Run(() => RunScheduledAsync(gamePid, token));
        }

        /// <summary>Cancels a pending launch and kills BetterGI if it was started for this session.</summary>
        /// <param name="gamePid">When set, only acts if it matches the linked game process.</param>
        public void OnGameExited(int? gamePid = null)
        {
            bool kill;
            lock (_gate) {
                if (_linkedGamePid == 0)
                    return;
                if (gamePid.HasValue && gamePid.Value != _linkedGamePid)
                    return;

                CancelPendingLocked();
                _linkedGamePid = 0;
                kill = _launched;
                _launched = false;
            }

            if (kill)
                SafeKill();
        }

        /// <summary>Called when AetherPilot itself is about to exit.</summary>
        public void OnAppExit() => OnGameExited();

        private async Task RunScheduledAsync(int gamePid, CancellationToken token)
        {
            try {
                if (_delayMs > 0)
                    await Task.Delay(_delayMs, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) {
                return;
            }

            lock (_gate) {
                if (_disposed || token.IsCancellationRequested || _linkedGamePid != gamePid)
                    return;
            }

            if (!_config.LinkBetterGi)
                return;

            if (!_isGameAlive(gamePid)) {
                OnGameExited(gamePid);
                return;
            }

            // Starting BetterGI through bettergi://start before the game window exists makes BetterGI's start action
            // fail (it stays idle and never binds). Wait until the window is visible, then trigger BetterGI.
            if (_isGameWindowReady != null) {
                try {
                    if (!await WaitForGameWindowAsync(gamePid, token).ConfigureAwait(false)) {
                        OnGameExited(gamePid);
                        return;
                    }
                }
                catch (OperationCanceledException) {
                    return;
                }
            }

            string? error;
            try {
                error = _launchBetterGi();
            }
            catch (Exception ex) {
                error = ex.Message;
            }

            if (error != null) {
                _onLaunchFailed?.Invoke(error);
                return;
            }

            bool stillCurrent;
            lock (_gate) {
                stillCurrent = !_disposed && !token.IsCancellationRequested && _linkedGamePid == gamePid;
                if (stillCurrent)
                    _launched = true;
            }

            // The game exited while BetterGI was being launched: don't leave it behind.
            if (!stillCurrent)
                SafeKill();
        }

        private async Task<bool> WaitForGameWindowAsync(int gamePid, CancellationToken token)
        {
            var stopwatch = Stopwatch.StartNew();
            var timeout = TimeSpan.FromSeconds(60);
            while (true) {
                if (_isGameWindowReady!(gamePid))
                    return true;
                if (!_isGameAlive(gamePid))
                    return false;
                if (stopwatch.Elapsed >= timeout)
                    return true; // fall back to launching BetterGI; never keep the session stuck forever
                await Task.Delay(300, token).ConfigureAwait(false);
            }
        }

        private void CancelPendingLocked()
        {
            if (_pending == null)
                return;
            try { _pending.Cancel(); } catch { /* best effort */ }
            _pending.Dispose();
            _pending = null;
        }

        private void SafeKill()
        {
            try { _killBetterGi(); } catch { /* best effort */ }
        }

        private static string? LaunchViaProtocol()
        {
            try {
                // BetterGI's "同时启动原神 / 联动启动" launches Genshin itself when it receives bettergi://start.
                // AetherPilot has already started the game, so leaving that option on makes Genshin show
                // "Multiple games are detected. Error Code:(3,0,0)". Turn it off before handing over to BetterGI.
                DisableBetterGiLinkedStart();

                Process.Start(new ProcessStartInfo(ProtocolUrl) { UseShellExecute = true });
                return null;
            }
            catch (Exception ex) {
                return ex.Message;
            }
        }

        private static void DisableBetterGiLinkedStart()
        {
            try {
                var configPath = FindBetterGiConfigPath();
                if (configPath != null)
                    EnsureBetterGiLinkedStartDisabled(configPath);
            }
            catch {
                // Best effort: never block launching BetterGI because its config could not be read or patched.
            }
        }

        private static string? FindBetterGiConfigPath()
        {
            try {
                using var key = Registry.ClassesRoot.OpenSubKey(@"bettergi\shell\open\command");
                if (key?.GetValue(null) is not string command || command.Length == 0)
                    return null;

                string exePath;
                if (command[0] == '"') {
                    var end = command.IndexOf('"', 1);
                    exePath = end > 1 ? command[1..end] : string.Empty;
                }
                else {
                    var space = command.IndexOf(' ');
                    exePath = space > 0 ? command[..space] : command;
                }

                var directory = Path.GetDirectoryName(exePath);
                if (string.IsNullOrEmpty(directory))
                    return null;

                var configPath = Path.Combine(directory, "User", "config.json");
                return File.Exists(configPath) ? configPath : null;
            }
            catch {
                return null;
            }
        }

        /// <summary>
        /// Sets genshinStartConfig.linkedStartEnabled to false in BetterGI's User\config.json while keeping every other
        /// byte of formatting intact. Returns true only when the value was actually changed from true to false.
        /// </summary>
        internal static bool EnsureBetterGiLinkedStartDisabled(string configPath)
        {
            try {
                if (!File.Exists(configPath))
                    return false;

                var bytes = File.ReadAllBytes(configPath);
                var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
                var offset = hasBom ? 3 : 0;
                var text = new UTF8Encoding(false).GetString(bytes, offset, bytes.Length - offset);

                using (var document = JsonDocument.Parse(text, new JsonDocumentOptions {
                           CommentHandling = JsonCommentHandling.Skip,
                           AllowTrailingCommas = true
                       })) {
                    if (document.RootElement.ValueKind != JsonValueKind.Object ||
                        !document.RootElement.TryGetProperty("genshinStartConfig", out var startConfig) ||
                        startConfig.ValueKind != JsonValueKind.Object ||
                        !startConfig.TryGetProperty("linkedStartEnabled", out var linkedStart) ||
                        linkedStart.ValueKind != JsonValueKind.True)
                        return false;
                }

                var patched = ReplaceLinkedStartTrue(text);
                if (patched == null)
                    return false;

                var payload = new UTF8Encoding(false).GetBytes(patched);
                var tempPath = configPath + ".aetherpilot.tmp";
                using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None)) {
                    if (hasBom)
                        stream.Write(new byte[] { 0xEF, 0xBB, 0xBF });
                    stream.Write(payload, 0, payload.Length);
                }
                File.Move(tempPath, configPath, overwrite: true);
                return true;
            }
            catch {
                return false;
            }
        }

        private static string? ReplaceLinkedStartTrue(string text)
        {
            var keyIndex = text.IndexOf("\"genshinStartConfig\"", StringComparison.Ordinal);
            if (keyIndex < 0)
                return null;

            var open = text.IndexOf('{', keyIndex + "\"genshinStartConfig\"".Length);
            if (open < 0)
                return null;

            var depth = 0;
            var inString = false;
            var escaped = false;
            var close = -1;
            for (var i = open; i < text.Length; i++) {
                var c = text[i];
                if (inString) {
                    if (escaped)
                        escaped = false;
                    else if (c == '\\')
                        escaped = true;
                    else if (c == '"')
                        inString = false;
                    continue;
                }

                if (c == '"') {
                    inString = true;
                    continue;
                }

                if (c == '{') {
                    depth++;
                }
                else if (c == '}') {
                    depth--;
                    if (depth == 0) {
                        close = i;
                        break;
                    }
                }
            }

            if (close < 0)
                return null;

            var segment = text.Substring(open, close - open + 1);
            var replaced = Regex.Replace(segment, "(\"linkedStartEnabled\"\\s*:\\s*)true", "${1}false",
                RegexOptions.CultureInvariant);
            if (string.Equals(replaced, segment, StringComparison.Ordinal))
                return null;

            return text[..open] + replaced + text[(close + 1)..];
        }

        private static bool IsProcessAlive(int pid)
        {
            if (pid <= 0)
                return false;
            try {
                using var process = Process.GetProcessById(pid);
                return !process.HasExited;
            }
            catch (ArgumentException) {
                return false;
            }
            catch (InvalidOperationException) {
                return false;
            }
        }

        private static void KillBetterGiProcesses()
        {
            Process[] processes;
            try {
                processes = Process.GetProcessesByName(ProcessName);
            }
            catch {
                return;
            }

            foreach (var process in processes) {
                try {
                    if (!process.HasExited)
                        process.Kill(entireProcessTree: true);
                }
                catch {
                    // already exited or access denied
                }
                finally {
                    process.Dispose();
                }
            }
        }

        public void Dispose()
        {
            OnGameExited();
            lock (_gate) {
                _disposed = true;
                CancelPendingLocked();
            }
        }
    }
}
