using System.Diagnostics;
using AetherPilot.Model;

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
        private readonly Action _killBetterGi;
        private readonly Action<string>? _onLaunchFailed;
        private readonly int _delayMs;
        private readonly object _gate = new();

        private CancellationTokenSource? _pending;
        private int _linkedGamePid;
        private bool _launched;
        private bool _disposed;

        public BetterGiLinkService(Config config, Action<string>? onLaunchFailed = null)
            : this(config, LaunchViaProtocol, IsProcessAlive, KillBetterGiProcesses, onLaunchFailed, DefaultLaunchDelayMs)
        {
        }

        /// <summary>Testable constructor with injectable launch / liveness / kill hooks.</summary>
        internal BetterGiLinkService(Config config, Func<string?> launchBetterGi, Func<int, bool> isGameAlive,
            Action killBetterGi, Action<string>? onLaunchFailed, int delayMs)
        {
            _config = config;
            _launchBetterGi = launchBetterGi;
            _isGameAlive = isGameAlive;
            _killBetterGi = killBetterGi;
            _onLaunchFailed = onLaunchFailed;
            _delayMs = Math.Max(0, delayMs);
        }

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
                Process.Start(new ProcessStartInfo(ProtocolUrl) { UseShellExecute = true });
                return null;
            }
            catch (Exception ex) {
                return ex.Message;
            }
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
