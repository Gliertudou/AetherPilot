using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using AetherPilot.Model;
using AetherPilot.Resources;
using AetherPilot.Utility;

namespace AetherPilot.Service
{
    public sealed class ProcessService : IDisposable
    {
        // Config.Priority index -> priority class (matches the combo box order in SettingsForm)
        private static readonly uint[] PriorityClasses =
        [
            0x00000100, // Realtime
            0x00000080, // High
            0x00008000, // Above normal
            0x00000020, // Normal
            0x00004000, // Below normal
            0x00000040, // Idle
        ];

        private readonly CancellationTokenSource _cts = new();
        private readonly Config _config;
        private readonly IpcService _ipcService;
        private readonly HdrService _hdrService;
        private readonly BetterGiLinkService _betterGiLink;

        private IntPtr _gameHandle = IntPtr.Zero;
        private int _gamePid;
        private int _observedGamePid;
        private IntPtr _titleWindow = IntPtr.Zero;
        private string _originalGameTitle = "";
        private bool _customTitleApplied;
        private long _lastTitlePollTick;
        private bool _multipleGamesWarned;

        /// <summary>Raised on a background thread when the tracked game exits and AutoClose is on (the app then shuts down completely).</summary>
        public event Action? AutoCloseRequested;

        /// <summary>Raised on a background thread when the BetterGI link could not start BetterGI.</summary>
        public event Action<string>? BetterGiLaunchFailed;

        /// <summary>Raised on a background thread when more than one game process is running at the same time.</summary>
        public event Action<int>? MultipleGamesDetected;

        public ProcessService(ConfigService configService, IpcService ipcService, HdrService hdrService)
        {
            _config = configService.Config;
            _ipcService = ipcService;
            _hdrService = hdrService;
            _betterGiLink = new BetterGiLinkService(_config, error => BetterGiLaunchFailed?.Invoke(error));

            _ = Task.Run(UnlockerPoll, _cts.Token);
        }

        public bool StartGame()
        {
            if (!File.Exists(_config.GamePath)) {
                ShowError(Strings.GamePathInvalid);
                return false;
            }

            if (IsGameRunning()) {
                ShowError(Strings.GameAlreadyRunning);
                return false;
            }

            if (_gameHandle != IntPtr.Zero) {
                Native.CloseHandle(_gameHandle);
                _gameHandle = IntPtr.Zero;
            }

            _hdrService.Apply();

            var si = new STARTUPINFO { cb = Marshal.SizeOf<STARTUPINFO>() };
            var creationFlags = _config.SuspendLoad ? Native.CREATE_SUSPENDED : 0u;
            var gameFolder = Path.GetDirectoryName(_config.GamePath) ?? "";

            if (!Native.CreateProcess(_config.GamePath, BuildCommandLine(), IntPtr.Zero, IntPtr.Zero, false, creationFlags,
                    IntPtr.Zero, gameFolder, ref si, out var pi)) {
                ShowError(string.Format(Strings.CreateProcessFailedFormat, ProcessUtils.LastErrorText()));
                return false;
            }

            if (!Native.SetPriorityClass(pi.hProcess, PriorityClasses[_config.Priority]))
                Debug.WriteLine($"SetPriorityClass failed {ProcessUtils.LastErrorText()}");

            var skipped = new List<string>();
            var gameVersion = PluginVersionGuard.ReadGameVersion(gameFolder);

#if !RELEASEMIN
            var conflictingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try {
                foreach (var conflict in PluginTrustService.FindConflicts(_config.DllList,
                             Path.Combine(AppContext.BaseDirectory, "plugins")))
                    conflictingNames.Add(conflict.DllName);
            }
            catch {
                // conflict scan is best effort; never block launch because of it
            }

            var trustService = new PluginTrustService();
            foreach (var dll in _config.DllList) {
                var dllName = Path.GetFileName(dll);
                if (conflictingNames.Contains(dllName)) {
                    skipped.Add(string.Format(Strings.DllConflictSkippedFormat, dllName));
                    continue;
                }

                if (!trustService.Inspect(dll).Allowed) {
                    skipped.Add(string.Format(Strings.DllSkippedUntrustedFormat, dllName));
                    continue;
                }

                var versionCheck = PluginVersionGuard.Inspect(Path.GetDirectoryName(dll), null, gameVersion);
                if (versionCheck.IsBlocked) {
                    skipped.Add(PluginVersionGuard.DescribeBlock(versionCheck, dllName));
                    continue;
                }

                if (!ProcessUtils.InjectDll(pi.hProcess, dll, out var error)) {
                    ShowError(string.Format(Strings.DllInjectionFailedFormat, dllName, error));
                    break;
                }
            }
#endif

            // Built-in Auto Pickup plugin (part of the unlocker in every configuration, not a third-party DLL)
            if (_config.AutoPickup) {
                AutopickupService.EnsureExtracted(out _);
                var pickupCheck = PluginVersionGuard.Inspect(AutopickupService.PluginDirectory,
                    AutopickupService.ConfigPath, gameVersion);
                if (pickupCheck.IsBlocked) {
                    var pickupName = IniFile.GetValue(IniFile.ReadSection(AutopickupService.ConfigPath, "General"), "Name");
                    skipped.Add(PluginVersionGuard.DescribeBlock(pickupCheck,
                        string.IsNullOrWhiteSpace(pickupName) ? "Auto Pickup" : pickupName.Trim()));
                }
                else if (!AutopickupService.Inject(pi.hProcess, out var autoPickupError)) {
                    ShowError(string.Format(Strings.AutoPickupInjectionFailedFormat, autoPickupError));
                }
            }

            if (_config.SuspendLoad)
                Native.ResumeThread(pi.hThread);

            _gamePid = pi.dwProcessId;
            _gameHandle = pi.hProcess;

            Native.CloseHandle(pi.hThread);
            _betterGiLink.OnGameStarted(_gamePid);

            if (skipped.Count > 0) {
                ShowWarning(string.Format(Strings.PluginSkippedBodyFormat, Environment.NewLine,
                    string.Join(Environment.NewLine, skipped.Select(message => "· " + message))));
            }
            return true;
        }

        /// <summary>True when any game client process is already running (started by us, the launcher or another tool).</summary>
        public bool HasRunningGame() => IsGameRunning();

        private bool IsGameRunning()
        {
            if (_gameHandle != IntPtr.Zero && Native.GetExitCodeProcess(_gameHandle, out var exitCode) && exitCode == Native.STILL_ACTIVE)
                return true;

            // also catch a game started by the launcher or a previous unlocker session
            using var process = FindGameProcess(out _);
            return process != null;
        }

        /// <summary>
        /// Finds running game clients and also returns how many were found. A second instance makes the game itself
        /// abort with the hard-error dialog "Multiple games are detected. Error Code:(3,0,0)".
        /// </summary>
        private Process? FindGameProcess(out int runningCount)
        {
            var names = new List<string>(GameInfo.ProcessNames);
            var configuredName = Path.GetFileNameWithoutExtension(_config.GamePath);
            if (!string.IsNullOrWhiteSpace(configuredName) &&
                !names.Contains(configuredName, StringComparer.OrdinalIgnoreCase))
                names.Add(configuredName);

            Process? first = null;
            var count = 0;
            foreach (var name in names) {
                Process[] processes;
                try {
                    processes = Process.GetProcessesByName(name);
                }
                catch {
                    continue;
                }

                foreach (var process in processes) {
                    count++;
                    if (first == null)
                        first = process;
                    else
                        process.Dispose();
                }
            }

            runningCount = count;
            return first;
        }

        private async Task UnlockerPoll()
        {
            var token = _cts.Token;
            try {
                while (!token.IsCancellationRequested) {
                    await Task.Delay(1000, token);

                    using var process = FindGameProcess(out var runningGameCount);
                    if (runningGameCount > 1) {
                        if (!_multipleGamesWarned) {
                            _multipleGamesWarned = true;
                            try { MultipleGamesDetected?.Invoke(runningGameCount); } catch { /* notification is best effort */ }
                        }
                    }
                    else {
                        _multipleGamesWarned = false;
                    }

                    if (process == null) {
                        // The game may have exited before the first poll (e.g. right after StartGame).
                        // If we launched it ourselves and its handle is still alive, keep the pending link session.
                        var launchedGameAlive = _gameHandle != IntPtr.Zero
                            && Native.GetExitCodeProcess(_gameHandle, out var launchedExitCode)
                            && launchedExitCode == Native.STILL_ACTIVE;
                        if (!launchedGameAlive)
                            _betterGiLink.OnGameExited();
                        continue;
                    }

                    // also track a game started outside the unlocker (launcher / already running), so AutoClose covers it too
                    var gamePid = process.Id;
                    if (_gamePid == 0 && _observedGamePid != gamePid)
                        _observedGamePid = gamePid;

                    // Link BetterGI for this game session (no-op when disabled or already linked)
                    _betterGiLink.OnGameStarted(gamePid);

                    // FpsUnlock off: leave the game at its native frame rate (the stub is never loaded).
                    // Even when the stub is not attached, keep polling so the custom window title still works.
                    var attached = _config.FpsUnlock && await AttachAsync(process, token);
                    while (!process.HasExited && !token.IsCancellationRequested) {
                        if (attached)
                            _ipcService.Update();
                        UpdateGameWindowTitle(process);
                        await Task.Delay(attached ? 62 : 250, token);
                    }

                    // Close the linked BetterGI immediately when the game exits
                    _betterGiLink.OnGameExited(gamePid);
                    _ipcService.OnGameExit();
                    ResetGameWindowTitleState();

                    var trackedPid = _gamePid != 0 ? _gamePid : _observedGamePid;
                    if (_config.AutoClose && gamePid == trackedPid) {
                        _observedGamePid = 0;
                        AutoCloseRequested?.Invoke();
                        return;
                    }

                    await Task.Delay(5000, token);
                }
            }
            catch (OperationCanceledException) {
            }
        }

        /// <summary>Waits for the game window to be drawn, then loads the stub into the game.</summary>
        private async Task<bool> AttachAsync(Process process, CancellationToken token)
        {
            IntPtr window;
            while (!ProcessUtils.IsWindowDrawing(window = ProcessUtils.FindUnityWindow(process.Id))) {
                if (process.HasExited)
                    return false;
                await Task.Delay(1000, token);
            }

            return await Task.Run(() => _ipcService.Attach(window, process), token);
        }

        /// <summary>
        /// Applies (or restores) the custom game window title. Polled because the game may reset its title
        /// after loading screens or focus changes. Runs on the background poll thread.
        /// </summary>
        private void UpdateGameWindowTitle(Process process)
        {
            if (_config.CustomTitleEnabled) {
                var now = Environment.TickCount64;
                if (now - _lastTitlePollTick < 400)
                    return;
                _lastTitlePollTick = now;

                var hwnd = ProcessUtils.FindUnityWindow(process.Id);
                if (hwnd == IntPtr.Zero)
                    return;

                if (_titleWindow != hwnd) {
                    _titleWindow = hwnd;
                    _originalGameTitle = ProcessUtils.GetWindowText(hwnd);
                    _customTitleApplied = false;
                }

                var desired = string.IsNullOrWhiteSpace(_config.CustomTitle) ? "AetherPilot" : _config.CustomTitle.Trim();
                if (desired.Length > 96)
                    desired = desired[..96];
                if (!string.Equals(ProcessUtils.GetWindowText(hwnd), desired, StringComparison.Ordinal))
                    Native.SetWindowText(hwnd, desired);
                _customTitleApplied = true;
            }
            else if (_customTitleApplied) {
                RestoreGameWindowTitle();
            }
        }

        private void RestoreGameWindowTitle()
        {
            if (_customTitleApplied && _titleWindow != IntPtr.Zero && Native.IsWindow(_titleWindow)) {
                Native.SetWindowText(_titleWindow, string.IsNullOrEmpty(_originalGameTitle) ? "Genshin Impact" : _originalGameTitle);
            }
            ResetGameWindowTitleState();
        }

        private void ResetGameWindowTitleState()
        {
            _titleWindow = IntPtr.Zero;
            _originalGameTitle = "";
            _customTitleApplied = false;
            _lastTitlePollTick = 0;
        }

        private string BuildCommandLine()
        {
            var commandLine = new StringBuilder($"\"{_config.GamePath}\" ");
            if (_config.PopupWindow)
                commandLine.Append("-popupwindow ");

            if (_config.UseCustomRes)
                commandLine.Append($"-screen-width {_config.CustomResX} -screen-height {_config.CustomResY} ");

            commandLine.Append($"-screen-fullscreen {(_config.Fullscreen ? 1 : 0)} ");
            if (_config.Fullscreen)
                commandLine.Append($"-window-mode {(_config.IsExclusiveFullscreen ? "exclusive" : "borderless")} ");

            commandLine.Append($"-monitor {_config.MonitorNum} ");
            commandLine.Append(_config.AdditionalCommandLine);
            return commandLine.ToString().TrimEnd();
        }

        private static void ShowError(string message)
            => MessageBox.Show(message, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);

        private static void ShowWarning(string message)
            => MessageBox.Show(message, Strings.PluginSkippedTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);

        /// <summary>Immediately cancels any pending BetterGI launch and closes a BetterGI started for the current game.</summary>
        public void CloseLinkedBetterGi() => _betterGiLink.OnAppExit();

        public void Dispose()
        {
            _cts.Cancel();
            RestoreGameWindowTitle();
            _betterGiLink.Dispose();
            if (_gameHandle != IntPtr.Zero) {
                Native.CloseHandle(_gameHandle);
                _gameHandle = IntPtr.Zero;
            }
        }
    }
}
