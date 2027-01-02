using System.Diagnostics;
using System.Reflection.PortableExecutable;
using AetherPilot.Controls;
using AetherPilot.Model;
using AetherPilot.Resources;
using AetherPilot.Service;
using AetherPilot.Utility;

namespace AetherPilot
{
    public partial class MainForm : Form
    {
        private const string RepoUrl = "https://github.com/Gliertudou/AetherPilot";
        private const int NavBarHeight = 92;
        private const int MaxContentWidth = 720;

        /// <summary>Test hook: when set, responsive layout uses this DPI instead of the monitor's runtime DPI.</summary>
        internal static int LayoutDpiOverride = 0;

        private float LayoutScale
        {
            get {
                var dpi = LayoutDpiOverride > 0 ? LayoutDpiOverride : DeviceDpi;
                return dpi > 0 ? dpi / 96f : 1f;
            }
        }

        private int S(float logicalPx) => (int)Math.Round(logicalPx * LayoutScale);
        private bool _layingOut;

        private readonly ConfigService _configService;
        private readonly Config _config;
        private readonly ProcessService _processService;
        private readonly HdrService _hdrService;
        private readonly Panel[] _pages;
        private readonly Panel[] _pageScrolls;
        private readonly Dictionary<Panel, SmoothScrollState> _scrollStates = new();

        private Point _windowLocation;
        private Size _windowSize;
        private bool _notifyOnce;
        private bool _initializing = true;
        private bool _syncing;
        private bool _exiting;
        private int _currentPage = -1;

        // In-app Auto Pickup blacklist preset / whitelist drafts (three blacklist presets + one whitelist).
        private readonly string[] _presetDrafts = { "", "", "" };
        private int _activePreset;
        private bool _loadingLists;
        private bool _listsDirty;
        private string _loadedConfigPath = "";

        // plugin config editor entry + third-party DLL trust controls (built in code, monochrome theme)
        private readonly PluginTrustService _trustService = new();
        private PillButton _btnOpenPluginEditor = null!;
        private PillButton _btnTrustDll = null!;
        private PillButton _btnRevokeDll = null!;
        private Label _labelDllTrustStatus = null!;

        // in-app update check / download card on the More page
        private CardPanel _cardUpdate = null!;
        private Label _labelUpdateTitle = null!;
        private Label _labelUpdateStatus = null!;
        private MonochromeProgressBar _progressUpdate = null!;
        private PillButton _btnCheckUpdate = null!;
        private PillButton _btnDownloadUpdate = null!;
        private UpdateInfo? _pendingUpdate;
        private string? _downloadedUpdatePath;
        private bool _updateBusy;
        private CancellationTokenSource? _updateCts;

        public MainForm(ConfigService configService, ProcessService processService, HdrService hdrService)
        {
            InitializeComponent();
            BuildExtendedUi();
            Localizer.Apply(this);

            _configService = configService;
            _config = configService.Config;
            _processService = processService;
            _hdrService = hdrService;
            _processService.AutoCloseRequested += OnAutoCloseRequested;
            _processService.BetterGiLaunchFailed += OnBetterGiLaunchFailed;
            _processService.MultipleGamesDetected += OnMultipleGamesDetected;

            _pages = new[] { HomePage, PickupPage, OptionsPage, MorePage };
            _pageScrolls = new[] { PageHomeScroll, PagePickupScroll, PageOptionsScroll, PageMoreScroll };

            NavBar.SetLabels(new[] {
                Strings.NavHome, Strings.NavPickup, Strings.NavOptions, Strings.NavMore
            });

            WireOptionsWheel();
            SetupBindings();
            LoadListsFromConfig();
            UpdatePickupConfigUi();
            RefreshTempBlacklistStatus(cleared: false);
            UpdatePathLabel();
            UpdateStatusSummary();
            UpdateLaunchState();

            _initializing = false;
            NavBar.ResetSelection(0);
            ShowPage(0);
        }

        // ---------------------------------------------------------------- extended plugin ui

        /// <summary>
        /// Creates the controls added on top of the designer layout: the plugin config editor button on the pickup
        /// page, and the trust / revoke buttons plus status line in the third-party DLL card on the options page.
        /// </summary>
        private void BuildExtendedUi()
        {
            _btnOpenPluginEditor = new PillButton {
                Name = "BtnOpenPluginEditor",
                Kind = PillButtonKind.Ghost,
                Cursor = Cursors.Hand,
                Font = new Font(BtnOpenPickupConfig.Font.FontFamily, 9.5F, FontStyle.Bold, GraphicsUnit.Point, 0),
                TabIndex = 4,
                Text = Strings.PluginEditorOpen
            };
            _btnOpenPluginEditor.Click += BtnOpenPluginEditor_Click;
            CardPickup.Controls.Add(_btnOpenPluginEditor);

            _btnTrustDll = new PillButton {
                Name = "BtnTrustDll",
                Kind = PillButtonKind.Ghost,
                Font = new Font(BtnAddDll.Font.FontFamily, BtnAddDll.Font.Size, FontStyle.Bold, GraphicsUnit.Point, 0),
                Cursor = Cursors.Hand,
                TabIndex = 4,
                Text = Strings.DllTrustButton
            };
            _btnTrustDll.Click += BtnTrustDll_Click;

            _btnRevokeDll = new PillButton {
                Name = "BtnRevokeDll",
                Kind = PillButtonKind.Ghost,
                Font = new Font(BtnAddDll.Font.FontFamily, BtnAddDll.Font.Size, FontStyle.Bold, GraphicsUnit.Point, 0),
                Cursor = Cursors.Hand,
                TabIndex = 5,
                Text = Strings.DllRevokeButton
            };
            _btnRevokeDll.Click += BtnRevokeDll_Click;

            _labelDllTrustStatus = new Label {
                Name = "LabelDllTrustStatus",
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextSecondary,
                Font = new Font(LabelDllOrder.Font.FontFamily, 8.25F, FontStyle.Regular, GraphicsUnit.Point, 0),
                AutoEllipsis = true,
                Text = Strings.DllTrustSelectHint
            };

            OptCardDll.Controls.Add(_btnRevokeDll);
            OptCardDll.Controls.Add(_btnTrustDll);
            OptCardDll.Controls.Add(_labelDllTrustStatus);
            ListBoxDlls.SelectedIndexChanged += (_, _) => UpdateDllTrustUi();

            // More page: software update card (check GitHub Releases / download / install & restart)
            _cardUpdate = new CardPanel {
                Name = "CardUpdate",
                Location = new Point(24, 200),
                Size = new Size(372, 114)
            };

            _labelUpdateTitle = new Label {
                Name = "LabelUpdateTitle",
                AutoSize = true,
                BackColor = Color.Transparent,
                Font = new Font(LabelPathTitle.Font.FontFamily, 8.25F, FontStyle.Bold, GraphicsUnit.Point, 0),
                ForeColor = Theme.TextSecondary,
                Location = new Point(18, 12),
                Text = Strings.UpdateSectionTitle
            };

            _labelUpdateStatus = new Label {
                Name = "LabelUpdateStatus",
                AutoSize = false,
                BackColor = Color.Transparent,
                Font = new Font(LabelPathValue.Font.FontFamily, 8.5F, FontStyle.Regular, GraphicsUnit.Point, 0),
                ForeColor = Theme.TextPrimary,
                Location = new Point(18, 32),
                Size = new Size(336, 38),
                Text = string.Format(Strings.UpdateCurrentVersionFormat, UpdateService.FormatVersion(UpdateService.CurrentVersion))
            };

            _progressUpdate = new MonochromeProgressBar {
                Name = "ProgressUpdate",
                Location = new Point(18, 49),
                Size = new Size(336, 8),
                Visible = false
            };

            _btnCheckUpdate = new PillButton {
                Name = "BtnCheckUpdate",
                Kind = PillButtonKind.Ghost,
                Font = new Font(BtnSetup.Font.FontFamily, 9F, FontStyle.Bold, GraphicsUnit.Point, 0),
                Cursor = Cursors.Hand,
                Location = new Point(18, 76),
                Size = new Size(160, 36),
                TabIndex = 0,
                Text = Strings.UpdateCheckButton
            };
            _btnCheckUpdate.Click += BtnCheckUpdate_Click;

            _btnDownloadUpdate = new PillButton {
                Name = "BtnDownloadUpdate",
                Kind = PillButtonKind.Primary,
                Font = new Font(BtnSetup.Font.FontFamily, 9F, FontStyle.Bold, GraphicsUnit.Point, 0),
                Cursor = Cursors.Hand,
                Location = new Point(186, 76),
                Size = new Size(160, 36),
                TabIndex = 1,
                Text = Strings.UpdateDownloadButton,
                Enabled = false
            };
            _btnDownloadUpdate.Click += BtnDownloadUpdate_Click;

            _cardUpdate.Controls.Add(_labelUpdateTitle);
            _cardUpdate.Controls.Add(_labelUpdateStatus);
            _cardUpdate.Controls.Add(_progressUpdate);
            _cardUpdate.Controls.Add(_btnCheckUpdate);
            _cardUpdate.Controls.Add(_btnDownloadUpdate);
            PageMoreScroll.Controls.Add(_cardUpdate);
        }

        // ---------------------------------------------------------------- bindings

        private void SetupBindings()
        {
            // Deliberately NO WinForms DataBindings here: every control bound to the shared Config object would
            // share one PropertyManager, and changing the FPS slider pushed stale values back into unrelated
            // switches (dragging the slider silently turned Fullscreen off). Explicit events keep config and UI
            // in lock-step, one writer per property.

            // home: target FPS — the big number field and the elastic slider
            InputFPS.ValueChanged += InputFPS_ValueChanged;
            InputFPS.PreviewChanged += InputFPS_PreviewChanged;
            SliderFPS.ValueChanged += SliderFPS_ValueChanged;

            // home: independent feature switches, saved the moment they change
            ToggleFpsUnlock.CheckedChanged += FeatureToggle_CheckedChanged;
            ToggleAutoPickup.CheckedChanged += FeatureToggle_CheckedChanged;
            TogglePickupPage.CheckedChanged += TogglePickupPage_CheckedChanged;
            ToggleHdr.CheckedChanged += FeatureToggle_CheckedChanged;
            TogglePowerSave.CheckedChanged += FeatureToggle_CheckedChanged;
            ToggleMobileUI.CheckedChanged += FeatureToggle_CheckedChanged;
            ToggleAutoClose.CheckedChanged += FeatureToggle_CheckedChanged;
            ToggleAutoStart.CheckedChanged += FeatureToggle_CheckedChanged;
            ToggleBetterGiLink.CheckedChanged += FeatureToggle_CheckedChanged;

            // pickup lists: draft state is saved explicitly with the Save Lists button
            ToggleWhitelistMode.CheckedChanged += ListsDraft_Changed;

            // options: launch options
            ToggleBorderless.CheckedChanged += OptionToggle_CheckedChanged;
            ToggleFullscreen.CheckedChanged += OptionToggle_CheckedChanged;
            ToggleExclusive.CheckedChanged += OptionToggle_CheckedChanged;
            ToggleCustomRes.CheckedChanged += OptionToggle_CheckedChanged;
            ToggleStartMinimized.CheckedChanged += OptionToggle_CheckedChanged;
            ToggleSuspendLoad.CheckedChanged += OptionToggle_CheckedChanged;

            InputResX.ValueChanged += OptionValueChanged;
            InputResY.ValueChanged += OptionValueChanged;
            InputMonitorNum.ValueChanged += OptionValueChanged;
            ComboPriority.SelectedIndexChanged += OptionValueChanged;

            // options: in-game tweaks (injected stub features + custom window title)
            TogglePreventPopup.CheckedChanged += GameTweakToggle_CheckedChanged;
            ToggleDisableVSync.CheckedChanged += GameTweakToggle_CheckedChanged;
            ToggleRenderScale.CheckedChanged += GameTweakToggle_CheckedChanged;
            ToggleFov.CheckedChanged += GameTweakToggle_CheckedChanged;
            ToggleCustomTitle.CheckedChanged += GameTweakToggle_CheckedChanged;
            InputRenderScale.ValueChanged += GameTweakValue_Changed;
            InputFov.ValueChanged += GameTweakValue_Changed;
            InputCustomTitle.TextChanged += GameTweakTitle_Changed;

            SyncTogglesFromConfig();
            RefreshDllList();
        }

        private void InputFPS_ValueChanged(object? sender, EventArgs e)
        {
            if (_initializing || _syncing)
                return;
            _syncing = true;
            try {
                var value = Math.Clamp((int)InputFPS.Value, ConfigService.MinFps, ConfigService.MaxFps);
                _config.FPSTarget = value;
                if (SliderFPS.Value != value)
                    SliderFPS.Value = value;
            }
            finally {
                _syncing = false;
            }
            _configService.Save();
        }

        /// <summary>Lets the elastic slider and its badge follow typed digits before Enter/focus loss commits the value.</summary>
        private void InputFPS_PreviewChanged(object? sender, EventArgs e)
        {
            if (_initializing)
                return;
            int target;
            if (!InputFPS.IsEditing)
                target = Math.Clamp((int)InputFPS.Value, ConfigService.MinFps, ConfigService.MaxFps);
            else if (InputFPS.PreviewValue is decimal preview)
                target = Math.Clamp((int)preview, ConfigService.MinFps, ConfigService.MaxFps);
            else
                return;

            _syncing = true;
            try {
                if (SliderFPS.Value != target)
                    SliderFPS.Value = target;
            }
            finally {
                _syncing = false;
            }
        }

        private void SliderFPS_ValueChanged(object? sender, EventArgs e)
        {
            if (_initializing || _syncing)
                return;
            _syncing = true;
            try {
                var value = SliderFPS.Value;
                _config.FPSTarget = value;
                if ((int)InputFPS.Value != value)
                    InputFPS.Value = Math.Clamp(value, ConfigService.MinFps, ConfigService.MaxFps);
            }
            finally {
                _syncing = false;
            }
            _configService.Save();
        }


        /// <summary>
        /// Routes mouse-wheel input from every control on each page to an animated scroller, so the page glides
        /// towards the new offset instead of jumping a whole notch in one frame. Inner lists and text areas keep
        /// their own wheel handling; only the page background scrolls smoothly.
        /// </summary>
        private void WireOptionsWheel()
        {
            foreach (var scroll in _pageScrolls) {
                var state = new SmoothScrollState(scroll);
                _scrollStates[scroll] = state;

                void Attach(Control control)
                {
                    control.MouseWheel += (_, e) => ForwardWheel(state, control, e);
                    foreach (Control child in control.Controls)
                        Attach(child);
                }

                foreach (Control child in scroll.Controls)
                    Attach(child);
            }

            PageHost.MouseWheel += (_, e) => ForwardWheelToCurrentPage(e);
            MouseWheel += (_, e) => ForwardWheelToCurrentPage(e);
        }

        private void ForwardWheelToCurrentPage(MouseEventArgs e)
        {
            if (_currentPage < 0 || _currentPage >= _pageScrolls.Length)
                return;
            if (_scrollStates.TryGetValue(_pageScrolls[_currentPage], out var state))
                ForwardWheel(state, null, e);
        }

        private void ForwardWheel(SmoothScrollState state, Control? source, MouseEventArgs e)
        {
            if (e.Delta == 0)
                return;

            // An inner scrolling control (list box, owner-drawn text area) consumes its own wheel input.
            if (IsInnerScrolling(source, e)) {
                if (e is HandledMouseEventArgs handledInner)
                    handledInner.Handled = true;
                return;
            }

            if (!state.CanScroll)
                return;

            // Positive wheel delta means scroll up = smaller offset; a notch is 100 logical pixels.
            state.AddWheel(-e.Delta / 120.0 * S(100));
            if (e is HandledMouseEventArgs handled)
                handled.Handled = true;
        }

        private static bool IsInnerScrolling(Control? source, MouseEventArgs e)
        {
            if (e is HandledMouseEventArgs { Handled: true })
                return true;
            for (var control = source; control != null; control = control.Parent) {
                if (control is MonochromeTextArea area)
                    return area.CanScroll;
                if (control is ListBox listBox) {
                    var visibleRows = Math.Max(1, listBox.ClientSize.Height / Math.Max(1, listBox.ItemHeight));
                    return listBox.Items.Count > visibleRows;
                }
            }
            return false;
        }

        /// <summary>Critically damped wheel glide for one AutoScroll panel.</summary>
        private sealed class SmoothScrollState : IDisposable
        {
            private const double TimeConstantSeconds = 0.055;
            private const double StopThreshold = 0.45;
            private const int TimerIntervalMs = 15;

            private readonly System.Windows.Forms.Timer _timer = new() { Interval = TimerIntervalMs };
            private readonly Panel _panel;
            private double _current;
            private double _target;
            private int _applied;
            private long _lastTimestamp;

            public SmoothScrollState(Panel panel)
            {
                _panel = panel;
                _timer.Tick += (_, _) => Tick();
            }

            public bool CanScroll
            {
                get {
                    if (!_panel.IsHandleCreated || !_panel.Visible || _panel.ClientSize.Height <= 0)
                        return false;
                    var bar = _panel.VerticalScroll;
                    return bar.Visible && MaxOffset() > 0;
                }
            }

            public void AddWheel(double pixels)
            {
                var max = MaxOffset();
                if (max <= 0)
                    return;

                var actual = -_panel.AutoScrollPosition.Y;
                if (_timer.Enabled) {
                    // A scrollbar drag during the glide: adopt the user's position before continuing.
                    if (Math.Abs(actual - _applied) > 1) {
                        _current = actual;
                        _target = actual;
                    }
                }
                else {
                    _current = actual;
                    _target = actual;
                    _applied = actual;
                }

                _target = Math.Clamp(_target + pixels, 0, max);
                _lastTimestamp = Stopwatch.GetTimestamp();
                if (!_timer.Enabled)
                    _timer.Start();
            }

            public void Stop() => _timer.Stop();

            public void Dispose()
            {
                _timer.Stop();
                _timer.Dispose();
            }

            private int MaxOffset()
            {
                var bar = _panel.VerticalScroll;
                if (!bar.Visible)
                    return 0;
                return Math.Max(0, bar.Maximum - bar.LargeChange + 1);
            }

            private void Tick()
            {
                var now = Stopwatch.GetTimestamp();
                var dt = Math.Clamp((now - _lastTimestamp) / (double)Stopwatch.Frequency, 0.001, 0.05);
                _lastTimestamp = now;

                var max = MaxOffset();
                if (max <= 0) {
                    _timer.Stop();
                    return;
                }

                _target = Math.Clamp(_target, 0, max);
                var diff = _target - _current;
                if (Math.Abs(diff) < StopThreshold) {
                    _current = _target;
                    Apply();
                    _timer.Stop();
                    return;
                }

                var response = 1 - Math.Exp(-dt / TimeConstantSeconds);
                _current += diff * response;
                Apply();
            }

            private void Apply()
            {
                var offset = (int)Math.Round(_current);
                if (offset == _applied)
                    return;
                _panel.AutoScrollPosition = new Point(0, offset);
                _applied = -_panel.AutoScrollPosition.Y;
                if (Math.Abs(_applied - offset) > 1)
                    _current = _target = _applied;
            }
        }

        /// <summary>Mirror switch on the pickup page: forwards to the owning ToggleAutoPickup instead of binding separately.</summary>
        private void TogglePickupPage_CheckedChanged(object? sender, EventArgs e)
        {
            if (_initializing || _syncing)
                return;

            _syncing = true;
            try {
                if (ToggleAutoPickup.Checked != TogglePickupPage.Checked)
                    ToggleAutoPickup.Checked = TogglePickupPage.Checked;
                _config.AutoPickup = TogglePickupPage.Checked;
            }
            finally {
                _syncing = false;
            }

            _configService.Save();
            UpdateStatusSummary();
        }

        private void FeatureToggle_CheckedChanged(object? sender, EventArgs e)
        {
            if (_initializing || _syncing)
                return;

            // keep the duplicated Auto Pickup switches on page 2 and page 3 in step
            _syncing = true;
            try {
                if (ReferenceEquals(sender, ToggleAutoPickup))
                    TogglePickupPage.Checked = ToggleAutoPickup.Checked;
                else if (ReferenceEquals(sender, TogglePickupPage))
                    ToggleAutoPickup.Checked = TogglePickupPage.Checked;
            }
            finally {
                _syncing = false;
            }

            // The data bindings may push into the config after this handler, so mirror the current switch
            // states explicitly: Save() and the status line must see the value the user just chose.
            _config.FpsUnlock = ToggleFpsUnlock.Checked;
            _config.AutoPickup = ToggleAutoPickup.Checked;
            _config.UseHDR = ToggleHdr.Checked;
            _config.UsePowerSave = TogglePowerSave.Checked;
            _config.UseMobileUI = ToggleMobileUI.Checked;
            _config.AutoClose = ToggleAutoClose.Checked;
            _config.AutoStart = ToggleAutoStart.Checked;
            _config.LinkBetterGi = ToggleBetterGiLink.Checked;

            _configService.Save();

            // HDR is forced on by a registry watcher: restart it when the switch changes
            if (ReferenceEquals(sender, ToggleHdr))
                _hdrService.Refresh();

            UpdateStatusSummary();
        }

        private void OptionToggle_CheckedChanged(object? sender, EventArgs e)
        {
            if (_initializing || _syncing)
                return;

            _syncing = true;
            try {
                // borderless window and fullscreen are mutually exclusive
                if (ReferenceEquals(sender, ToggleBorderless) && ToggleBorderless.Checked && ToggleFullscreen.Checked)
                    ToggleFullscreen.Checked = false;
                else if (ReferenceEquals(sender, ToggleFullscreen) && ToggleFullscreen.Checked && ToggleBorderless.Checked)
                    ToggleBorderless.Checked = false;

                // mirror the switch states explicitly (see FeatureToggle_CheckedChanged)
                _config.PopupWindow = ToggleBorderless.Checked;
                _config.Fullscreen = ToggleFullscreen.Checked;
                _config.IsExclusiveFullscreen = ToggleExclusive.Checked;
                _config.UseCustomRes = ToggleCustomRes.Checked;
                _config.StartMinimized = ToggleStartMinimized.Checked;
                _config.SuspendLoad = ToggleSuspendLoad.Checked;
                UpdateLaunchState();
            }
            finally {
                _syncing = false;
            }

            _configService.Save();
        }

        private void OptionValueChanged(object? sender, EventArgs e)
        {
            if (_initializing || _syncing)
                return;

            _config.CustomResX = (int)InputResX.Value;
            _config.CustomResY = (int)InputResY.Value;
            _config.MonitorNum = (int)InputMonitorNum.Value;
            if (ComboPriority.SelectedIndex >= 0)
                _config.Priority = ComboPriority.SelectedIndex;
            _configService.Save();
        }

        private void UpdateLaunchState()
        {
            InputResX.Enabled = _config.UseCustomRes;
            InputResY.Enabled = _config.UseCustomRes;
            ToggleExclusive.Enabled = _config is { Fullscreen: true, PopupWindow: false };
        }

        private void GameTweakToggle_CheckedChanged(object? sender, EventArgs e)
        {
            if (_initializing || _syncing)
                return;

            _config.PreventFpsPopup = TogglePreventPopup.Checked;
            _config.DisableVSync = ToggleDisableVSync.Checked;
            _config.RenderScaleEnabled = ToggleRenderScale.Checked;
            _config.FovEnabled = ToggleFov.Checked;
            _config.CustomTitleEnabled = ToggleCustomTitle.Checked;

            UpdateGameTweakState();
            _configService.Save();
            UpdateStatusSummary();
        }

        private void GameTweakValue_Changed(object? sender, EventArgs e)
        {
            if (_initializing || _syncing)
                return;

            _config.RenderScalePercent = Math.Clamp((int)InputRenderScale.Value, 10, 300);
            _config.FovValue = Math.Clamp((int)InputFov.Value, 20, 120);
            _configService.Save();
        }

        private void GameTweakTitle_Changed(object? sender, EventArgs e)
        {
            if (_initializing || _syncing)
                return;

            _config.CustomTitle = InputCustomTitle.Text.Length > 96
                ? InputCustomTitle.Text[..96]
                : InputCustomTitle.Text;
            _configService.Save();
        }

        private void UpdateGameTweakState()
        {
            InputRenderScale.Enabled = _config.RenderScaleEnabled;
            InputFov.Enabled = _config.FovEnabled;
            InputCustomTitle.Enabled = _config.CustomTitleEnabled;
        }

        /// <summary>Re-reads every switch from the config (keeps the duplicated toggles consistent across pages).</summary>
        private void SyncTogglesFromConfig()
        {
            _initializing = true;
            try {
                InputFPS.Value = Math.Clamp(_config.FPSTarget, ConfigService.MinFps, ConfigService.MaxFps);
                SliderFPS.Value = Math.Clamp(_config.FPSTarget, ConfigService.MinFps, ConfigService.MaxFps);
                ToggleFpsUnlock.Checked = _config.FpsUnlock;
                ToggleAutoPickup.Checked = _config.AutoPickup;
                TogglePickupPage.Checked = _config.AutoPickup;
                ToggleHdr.Checked = _config.UseHDR;
                TogglePowerSave.Checked = _config.UsePowerSave;
                ToggleMobileUI.Checked = _config.UseMobileUI;
                ToggleAutoClose.Checked = _config.AutoClose;
                ToggleAutoStart.Checked = _config.AutoStart;
                ToggleBetterGiLink.Checked = _config.LinkBetterGi;
                ToggleBorderless.Checked = _config.PopupWindow;
                ToggleFullscreen.Checked = _config.Fullscreen;
                ToggleExclusive.Checked = _config.IsExclusiveFullscreen;
                ToggleCustomRes.Checked = _config.UseCustomRes;
                ToggleStartMinimized.Checked = _config.StartMinimized;
                ToggleSuspendLoad.Checked = _config.SuspendLoad;
                TogglePreventPopup.Checked = _config.PreventFpsPopup;
                ToggleDisableVSync.Checked = _config.DisableVSync;
                ToggleRenderScale.Checked = _config.RenderScaleEnabled;
                InputRenderScale.Value = Math.Clamp(_config.RenderScalePercent, 10, 300);
                ToggleFov.Checked = _config.FovEnabled;
                InputFov.Value = Math.Clamp(_config.FovValue, 20, 120);
                ToggleCustomTitle.Checked = _config.CustomTitleEnabled;
                InputCustomTitle.Text = _config.CustomTitle;
                InputResX.Value = Math.Clamp(_config.CustomResX, 200, 7680);
                InputResY.Value = Math.Clamp(_config.CustomResY, 200, 4320);
                InputMonitorNum.Value = Math.Clamp(_config.MonitorNum, 1, 99);
                ComboPriority.SelectedIndex = Math.Clamp(_config.Priority, 0, ComboPriority.Items.Count - 1);
            }
            finally {
                _initializing = false;
            }
            UpdateLaunchState();
            UpdateGameTweakState();
        }

        // ---------------------------------------------------------------- navigation

        private void NavBar_SelectedIndexChanged(object? sender, EventArgs e)
        {
            ShowPage(NavBar.SelectedIndex);
        }

        /// <summary>Switches the visible page (0 home · 1 pickup · 2 options · 3 more).</summary>
        public void ShowPage(int index)
        {
            if (index < 0 || index >= _pages.Length)
                return;
            if (_currentPage == index)
                return;

            foreach (var state in _scrollStates.Values)
                state.Stop();
            _currentPage = index;
            for (var i = 0; i < _pages.Length; i++)
                _pages[i].Visible = i == index;

            if (NavBar.SelectedIndex != index)
                NavBar.SelectedIndex = index;

            SyncTogglesFromConfig();
            UpdateStatusSummary();
            UpdatePathLabel();

            if (index == 1) {
                UpdatePickupConfigUi();
                if (!_listsDirty && !string.Equals(_loadedConfigPath, AutopickupService.ConfigPath, StringComparison.OrdinalIgnoreCase))
                    LoadListsFromConfig();
                RefreshTempBlacklistStatus(cleared: false);
            }
            else if (index == 2) {
                UpdateDllTrustUi();
            }
        }

        private void UpdateStatusSummary()
        {
            string OnOff(bool value) => value ? Strings.StatusOn : Strings.StatusOff;
            LabelHomeStatus.Text =
                $"{Strings.StatusFpsUnlock} · {OnOff(_config.FpsUnlock)}    " +
                $"{Strings.StatusAutoPickup} · {OnOff(_config.AutoPickup)}    " +
                $"{Strings.StatusHdr} · {OnOff(_config.UseHDR)}";
        }

        private void UpdatePathLabel()
        {
            LabelPathValue.Text = string.IsNullOrWhiteSpace(_config.GamePath) || !File.Exists(_config.GamePath)
                ? Strings.PathNotSet
                : _config.GamePath;
        }

        // ---------------------------------------------------------------- lifecycle

        private void MainForm_Load(object sender, EventArgs e)
        {
            FitToScreen();
            ApplyResponsiveLayout();
            CaptionFit.Apply(this);
            _windowLocation = Location;
            _windowSize = Size;

            if (_config.AutoStart) {
                // If the game is already running (for example started from the launcher), attach to it instead of
                // launching a second instance: Genshin aborts the second copy with "(3,0,0) Multiple games are detected".
                if (_processService.HasRunningGame()) {
                    if (_config.StartMinimized)
                        WindowState = FormWindowState.Minimized;
                    ShowTrayBalloon(Strings.ExistingGameNoticeTitle, Strings.ExistingGameNoticeBody, ToolTipIcon.Info);
                }
                else {
                    StartGame(autoStarted: true);
                }
            }
            else if (_config.StartMinimized)
                WindowState = FormWindowState.Minimized;
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (!_exiting && !ConfirmUnsavedListsBeforeExit()) {
                e.Cancel = true;
                return;
            }
            _configService.Save();
            NotifyIconMain.Visible = false;
            CancelPendingUpdate();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            foreach (var state in _scrollStates.Values)
                state.Dispose();
            _scrollStates.Clear();
            base.OnFormClosed(e);
        }

        private void MainForm_Resize(object sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized) {
                NotifyAndHide();
                return;
            }
            ApplyResponsiveLayout();
        }

        // ---------------------------------------------------------------- responsive layout

        /// <summary>
        /// Reflows every page for the current client size: the page host and bottom navigation always span the
        /// window, cards keep a 24px gutter (capped at 720px and centred on wide windows), and the controls inside
        /// each card stay pinned to the correct edge.
        /// </summary>
        private void ApplyResponsiveLayout()
        {
            if (_layingOut || IsDisposed || !IsHandleCreated)
                return;
            var width = ClientSize.Width;
            var height = ClientSize.Height;
            if (width <= 0 || height <= 0)
                return;

            _layingOut = true;
            foreach (var state in _scrollStates.Values)
                state.Stop();
            SuspendLayout();
            try {
                var top = S(80);
                var navHeight = S(NavBarHeight);
                PageHost.Bounds = new Rectangle(0, top, width, Math.Max(S(180), height - top - navHeight));
                NavBar.Bounds = new Rectangle(0, Math.Max(0, height - navHeight), width, navHeight);

                LayoutHomePage(width);
                LayoutPickupPage(width);
                LayoutOptionsPage(width);
                LayoutMorePage(width);
            }
            finally {
                ResumeLayout(true);
                _layingOut = false;
            }
        }

        private int ContentCardWidth(int pageWidth)
            => Math.Clamp(pageWidth - S(48), S(280), S(MaxContentWidth));

        private void LayoutToggleCard(CardPanel card)
        {
            foreach (Control child in card.Controls) {
                if (child is ToggleSwitch toggle) {
                    toggle.Left = card.Width - S(18) - toggle.Width;
                }
                else if (child.Name != null && child.Name.StartsWith("RowSeparator", StringComparison.Ordinal)) {
                    child.Left = S(16);
                    child.Width = Math.Max(0, card.Width - S(32));
                }
            }
        }

        private void LayoutHomePage(int pageWidth)
        {
            var cardW = ContentCardWidth(pageWidth);
            var left = (pageWidth - cardW) / 2;
            var labelLeft = left + S(4);

            LabelFpsTarget.Left = labelLeft;
            CardFps.Left = left;
            CardFps.Width = cardW;
            SliderFPS.Left = S(8);
            SliderFPS.Width = Math.Max(S(80), cardW - S(16));

            CardStatus.Left = left;
            CardStatus.Width = cardW;
            LabelHomeStatus.Width = Math.Max(S(60), cardW - S(36));

            BtnStartGame.Left = left;
            BtnStartGame.Width = cardW;
            LabelHomeTip.Left = left;
            LabelHomeTip.Width = cardW;

            LabelSwitches.Left = labelLeft;
            CardToggles.Left = left;
            CardToggles.Width = cardW;
            LayoutToggleCard(CardToggles);
            LabelSwitchesHint.Left = labelLeft;
        }

        private void LayoutPickupPage(int pageWidth)
        {
            var cardW = ContentCardWidth(pageWidth);
            var left = (pageWidth - cardW) / 2;

            LabelPickupTitle.Left = left + S(4);
            CardPickup.Left = left;
            CardPickup.Width = cardW;
            TogglePickupPage.Left = CardPickup.Width - S(18) - TogglePickupPage.Width;
            LabelPickupNote2.Width = Math.Max(S(60), CardPickup.Width - S(36));
            if (CardPickup.Controls["PickupSeparator"] is Control sep) {
                sep.Left = S(16);
                sep.Width = Math.Max(0, CardPickup.Width - S(32));
            }
            BtnOpenPickupConfig.Left = S(16);
            BtnOpenPickupConfig.Width = Math.Max(S(80), CardPickup.Width - S(32));
            _btnOpenPluginEditor.Left = S(16);
            _btnOpenPluginEditor.Width = Math.Max(S(80), CardPickup.Width - S(32));
            _btnOpenPluginEditor.Height = Math.Max(S(34), BtnOpenPickupConfig.Height);
            _btnOpenPluginEditor.Top = BtnOpenPickupConfig.Bottom + S(8);
            CardPickup.Height = _btnOpenPluginEditor.Bottom + S(16);
            LabelPickupListsTitle.Top = CardPickup.Bottom + S(12);
            CardPickupLists.Top = LabelPickupListsTitle.Bottom + S(6);

            LabelPickupListsTitle.Left = left + S(4);
            CardPickupLists.Left = left;
            CardPickupLists.Width = cardW;
            ToggleWhitelistMode.Left = CardPickupLists.Width - S(18) - ToggleWhitelistMode.Width;
            LabelWhitelistModeHint.Width = Math.Max(S(60), CardPickupLists.Width - S(36));
            if (CardPickupLists.Controls["PickupListsSeparator"] is Control listSep) {
                listSep.Left = S(16);
                listSep.Width = Math.Max(0, CardPickupLists.Width - S(32));
            }
            // Preset buttons 1·2·3 pinned to the right edge, right-to-left.
            var preset3 = CardPickupLists.Width - S(18) - BtnPreset3.Width;
            var preset2 = preset3 - S(6) - BtnPreset2.Width;
            var preset1 = preset2 - S(6) - BtnPreset1.Width;
            BtnPreset1.Left = preset1;
            BtnPreset2.Left = preset2;
            BtnPreset3.Left = preset3;
            foreach (var box in new[] { TextBoxBlacklist, TextBoxWhitelist, TextBoxFuzzyWhitelist }) {
                box.Left = S(18);
                box.Width = Math.Max(S(80), CardPickupLists.Width - S(36));
            }
            BtnSaveLists.Left = S(18);
            BtnSaveLists.Width = Math.Max(S(80), CardPickupLists.Width - S(36));
            LabelListsStatus.Left = S(18);
            LabelListsStatus.Width = Math.Max(S(80), CardPickupLists.Width - S(36));
            if (CardPickupLists.Controls["PickupBlackSeparator"] is Control blackSep) {
                blackSep.Left = S(16);
                blackSep.Width = Math.Max(0, CardPickupLists.Width - S(32));
            }
            LabelTempBlacklistHint.Width = Math.Max(S(60), CardPickupLists.Width - S(36));
            BtnClearTempBlacklist.Left = S(18);
            BtnClearTempBlacklist.Width = Math.Max(S(80), CardPickupLists.Width - S(36));
            LabelTempBlacklistStatus.Left = S(18);
            LabelTempBlacklistStatus.Width = Math.Max(S(80), CardPickupLists.Width - S(36));
        }

        // ---------------------------------------------------------------- auto pickup lists

        private void LoadListsFromConfig()
        {
            LabelFuzzyTitle.Text = Strings.PickupFuzzyTitle;
            _loadingLists = true;
            try {
                var data = AutopickupService.ReadLists(out var error);
                if (!string.IsNullOrEmpty(error)) {
                    LabelListsStatus.Text = error;
                    return;
                }
                for (var i = 0; i < 3; i++)
                    _presetDrafts[i] = string.Join(Environment.NewLine, data.PresetNames[i]);
                _activePreset = Math.Clamp(data.Preset - 1, 0, 2);
                ToggleWhitelistMode.Checked = data.WhitelistMode;
                TextBoxBlacklist.Text = _presetDrafts[_activePreset];
                TextBoxWhitelist.Text = string.Join(Environment.NewLine, data.WhiteNames);
                TextBoxFuzzyWhitelist.Text = string.Join(Environment.NewLine, data.FuzzyRules);
                UpdatePresetButtonStyles();
                _loadedConfigPath = AutopickupService.ConfigPath;
                LabelListsStatus.Text = string.Format(Strings.PickupListsHintFormat, AutopickupService.ConfigFileName);
                _listsDirty = false;
            }
            finally {
                _loadingLists = false;
            }
        }

        private void PresetButton_Click(object? sender, EventArgs e)
        {
            if (_loadingLists)
                return;
            var target = ReferenceEquals(sender, BtnPreset1) ? 0 : ReferenceEquals(sender, BtnPreset2) ? 1 : 2;
            if (target == _activePreset)
                return;
            _presetDrafts[_activePreset] = TextBoxBlacklist.Text;
            _activePreset = target;
            _loadingLists = true;
            try {
                TextBoxBlacklist.Text = _presetDrafts[target];
            }
            finally {
                _loadingLists = false;
            }
            UpdatePresetButtonStyles();
            _listsDirty = true;
            LabelListsStatus.Text = string.Format(Strings.PickupListsPresetSwitchedFormat, target + 1);
        }

        private void UpdatePresetButtonStyles()
        {
            BtnPreset1.Kind = _activePreset == 0 ? PillButtonKind.Primary : PillButtonKind.Ghost;
            BtnPreset2.Kind = _activePreset == 1 ? PillButtonKind.Primary : PillButtonKind.Ghost;
            BtnPreset3.Kind = _activePreset == 2 ? PillButtonKind.Primary : PillButtonKind.Ghost;
        }

        private void BlacklistBox_TextChanged(object? sender, EventArgs e)
        {
            if (_loadingLists)
                return;
            _presetDrafts[_activePreset] = TextBoxBlacklist.Text;
            MarkListsDirty();
        }

        private void ListsDraft_Changed(object? sender, EventArgs e)
        {
            if (_loadingLists)
                return;
            if (ReferenceEquals(sender, ToggleWhitelistMode)) {
                _listsDirty = true;
                LabelListsStatus.Text = ToggleWhitelistMode.Checked
                    ? Strings.PickupListsWhitelistOnHint
                    : Strings.PickupListsWhitelistOffHint;
                return;
            }
            MarkListsDirty();
        }

        private void MarkListsDirty()
        {
            if (_listsDirty)
                return;
            _listsDirty = true;
            LabelListsStatus.Text = Strings.PickupListsUnsaved;
        }

        private void BtnSaveLists_Click(object? sender, EventArgs e) => SaveListsFromUi(showError: true);

        private bool SaveListsFromUi(bool showError)
        {
            var presets = new List<string>[3];
            for (var i = 0; i < 3; i++) {
                var raw = i == _activePreset ? TextBoxBlacklist.Text : _presetDrafts[i];
                presets[i] = AutopickupService.ParseNames(raw).ToList();
            }
            var white = AutopickupService.ParseNames(TextBoxWhitelist.Text).ToList();
            var fuzzy = AutopickupService.ParseFuzzyRules(TextBoxFuzzyWhitelist.Text, out var invalidFuzzy).ToList();
            if (invalidFuzzy > 0) {
                LabelListsStatus.Text = Strings.PickupFuzzyInvalidFormat;
                if (showError) {
                    MessageBox.Show(this, Strings.PickupFuzzyInvalidFormat, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return false;
            }

            if (!AutopickupService.SaveLists(ToggleWhitelistMode.Checked, _activePreset + 1, presets, white, fuzzy, out var error)) {
                var message = string.Format(Strings.PickupListsSaveFailedFormat, error);
                LabelListsStatus.Text = message;
                if (showError) {
                    MessageBox.Show(this, message, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return false;
            }

            _loadingLists = true;
            try {
                for (var i = 0; i < 3; i++)
                    _presetDrafts[i] = string.Join(Environment.NewLine, presets[i]);
                TextBoxBlacklist.Text = _presetDrafts[_activePreset];
                TextBoxWhitelist.Text = string.Join(Environment.NewLine, white);
                TextBoxFuzzyWhitelist.Text = string.Join(Environment.NewLine, fuzzy);
            }
            finally {
                _loadingLists = false;
            }
            _listsDirty = false;
            _loadedConfigPath = AutopickupService.ConfigPath;
            LabelListsStatus.Text = Strings.PickupListsSaved;
            return true;
        }

        /// <summary>
        /// Asks what to do with unsaved Auto Pickup list edits before closing / exiting.
        /// Returns true when it is OK to continue closing (saved or explicitly discarded); false keeps the app open.
        /// </summary>
        private bool ConfirmUnsavedListsBeforeExit()
        {
            if (!_listsDirty)
                return true;
            if (!Visible || WindowState == FormWindowState.Minimized)
                RestoreFromTray();
            var choice = MessageBox.Show(this, Strings.PickupListsUnsavedPrompt, Strings.PickupListsUnsavedPromptTitle,
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1);
            if (choice == DialogResult.Cancel)
                return false;
            if (choice == DialogResult.Yes)
                return SaveListsFromUi(showError: true);
            _listsDirty = false;
            return true;
        }

        /// <summary>Updates the pickup page texts with the config file the plugin actually reads.</summary>
        private void UpdatePickupConfigUi()
        {
            var fileName = AutopickupService.ConfigFileName;
            BtnOpenPickupConfig.Text = string.Format(Strings.PickupOpenConfigFormat, fileName);
            LabelPickupNote2.Text = string.Format(Strings.PickupNoteFormat, fileName);
            if (!_listsDirty)
                LabelListsStatus.Text = string.Format(Strings.PickupListsHintFormat, fileName);
        }

        private void RefreshTempBlacklistStatus(bool cleared)
        {
            var names = AutopickupService.ReadTemporaryBlacklist(out var error);
            if (!string.IsNullOrEmpty(error) && !cleared) {
                LabelTempBlacklistStatus.Text = string.Format(Strings.PickupTempBlacklistReadFailedFormat, error);
                return;
            }
            LabelTempBlacklistStatus.Text = cleared
                ? string.Format(Strings.PickupTempBlacklistClearedFormat, names.Length)
                : string.Format(Strings.PickupTempBlacklistCountFormat, names.Length);
        }

        private void BtnClearTempBlacklist_Click(object? sender, EventArgs e)
        {
            if (!AutopickupService.ClearTemporaryBlacklist(out var error)) {
                LabelTempBlacklistStatus.Text = string.Format(Strings.PickupTempBlacklistClearFailedFormat, error);
                return;
            }
            RefreshTempBlacklistStatus(cleared: true);
        }

        private void LayoutOptionsPage(int pageWidth)
        {
            var cardW = ContentCardWidth(pageWidth);
            var left = (pageWidth - cardW) / 2;

            LabelOptionsTitle.Left = left + S(4);
            var optionsHeight = Math.Max(S(60), PageHost.Height - S(42));
            PageOptionsScroll.Bounds = new Rectangle(0, S(42), pageWidth, optionsHeight);

            OptCardDisplay.Left = left;
            OptCardDisplay.Width = cardW;
            LayoutToggleCard(OptCardDisplay);
            // Keep the resolution steppers pinned to the right edge without letting "×" overlap either box.
            InputResY.Left = OptCardDisplay.Width - S(26) - InputResY.Width;
            LabelX.Left = InputResY.Left - LabelX.Width - S(2);
            InputResX.Left = LabelX.Left - S(4) - InputResX.Width;
            InputMonitorNum.Left = OptCardDisplay.Width - S(26) - InputMonitorNum.Width;

            OptCardPerf.Left = left;
            OptCardPerf.Width = cardW;
            LayoutToggleCard(OptCardPerf);
            ComboPriority.Left = Math.Max(S(130), OptCardPerf.Width - S(18) - ComboPriority.Width);

            OptCardGame.Left = left;
            OptCardGame.Width = cardW;
            LayoutToggleCard(OptCardGame);
            InputRenderScale.Left = OptCardGame.Width - S(26) - InputRenderScale.Width;
            InputFov.Left = OptCardGame.Width - S(26) - InputFov.Width;
            InputCustomTitle.Left = S(18);
            InputCustomTitle.Width = Math.Max(S(100), OptCardGame.Width - S(36));

            OptCardDll.Left = left;
            OptCardDll.Width = cardW;
            LabelDllOrder.Width = Math.Max(S(80), OptCardDll.Width - S(32));
            var dllButtonLeft = Math.Max(S(70), OptCardDll.Width - S(16) - BtnAddDll.Width);
            BtnAddDll.Left = dllButtonLeft;
            BtnRemoveDll.Left = dllButtonLeft;
            _btnTrustDll.Left = dllButtonLeft;
            _btnRevokeDll.Left = dllButtonLeft;
            _btnTrustDll.Size = BtnAddDll.Size;
            _btnRevokeDll.Size = BtnAddDll.Size;
            BtnAddDll.Top = ListBoxDlls.Top;
            BtnRemoveDll.Top = BtnAddDll.Bottom + S(6);
            _btnTrustDll.Top = BtnRemoveDll.Bottom + S(6);
            _btnRevokeDll.Top = _btnTrustDll.Bottom + S(6);
            ListBoxDlls.Width = Math.Max(S(60), dllButtonLeft - S(28));
            ListBoxDlls.Height = Math.Max(S(120), _btnRevokeDll.Bottom - ListBoxDlls.Top);
            _labelDllTrustStatus.Left = S(16);
            _labelDllTrustStatus.Width = Math.Max(S(80), OptCardDll.Width - S(32));
            _labelDllTrustStatus.Top = Math.Max(ListBoxDlls.Bottom, _btnRevokeDll.Bottom) + S(10);
            _labelDllTrustStatus.Height = S(44);
            OptCardDll.Height = _labelDllTrustStatus.Bottom + S(14);
            PageOptionsScroll.AutoScrollMinSize = new Size(0, OptCardDll.Bottom + S(24));
        }

        private void LayoutMorePage(int pageWidth)
        {
            var cardW = ContentCardWidth(pageWidth);
            var left = (pageWidth - cardW) / 2;
            var labelLeft = left + S(4);

            LabelMoreApp.Left = labelLeft;
            LabelMoreTagline.Left = labelLeft + S(2);

            CardPath.Left = left;
            CardPath.Width = cardW;
            LabelPathValue.Width = Math.Max(S(60), CardPath.Width - S(36));

            _cardUpdate.Left = left;
            _cardUpdate.Width = cardW;
            _cardUpdate.Top = CardPath.Bottom + S(16);
            _labelUpdateTitle.Left = S(18);
            _labelUpdateTitle.Top = S(10);
            _labelUpdateStatus.Left = S(18);
            _labelUpdateStatus.Top = S(27);
            _labelUpdateStatus.Width = Math.Max(S(60), cardW - S(36));
            _labelUpdateStatus.Height = S(_progressUpdate.Visible ? 18 : 36);
            _progressUpdate.SetBounds(S(18), S(49), Math.Max(S(60), cardW - S(36)), S(8));
            var updateGap = S(8);
            var updateButtonWidth = Math.Max(S(80), (cardW - S(36) - updateGap) / 2);
            _btnCheckUpdate.SetBounds(S(18), S(68), updateButtonWidth, S(34));
            _btnDownloadUpdate.SetBounds(_btnCheckUpdate.Right + updateGap, S(68),
                Math.Max(S(80), cardW - S(18) - (_btnCheckUpdate.Right + updateGap)), S(34));
            _cardUpdate.Height = _btnCheckUpdate.Bottom + S(12);

            CardMore.Left = left;
            CardMore.Top = _cardUpdate.Bottom + S(12);
            CardMore.Width = cardW;
            // Compact vertical rhythm so the whole More page fits the default 420x704 window without scrolling.
            CardMore.Height = S(170);
            BtnAbout.Top = S(10);
            BtnRepo.Top = S(62);
            BtnExit.Top = S(114);
            foreach (var button in new[] { BtnAbout, BtnRepo, BtnExit }) {
                button.Left = S(16);
                button.Width = Math.Max(S(80), CardMore.Width - S(32));
            }

            LabelMoreTip.Left = left;
            LabelMoreTip.Width = cardW;
            // Keep the footer near the bottom of tall windows; shorter windows scroll to it.
            LabelMoreTip.Top = Math.Max(CardMore.Bottom + S(10), PageHost.Height - S(30));
            PageMoreScroll.AutoScrollMinSize = new Size(0, LabelMoreTip.Bottom + S(6));
        }

        // ---------------------------------------------------------------- actions

        private void BtnStartGame_Click(object sender, EventArgs e) => StartGame();
        private void StartGameMenuItem_Click(object sender, EventArgs e) => StartGame();

        private bool StartGame(bool autoStarted = false)
        {
            if (!File.Exists(_config.GamePath))
                ShowSetupForm();

            if (_processService.StartGame()) {
                WindowState = FormWindowState.Minimized;
                if (autoStarted)
                    ShowTrayBalloon(Strings.AutoStartNoticeTitle, Strings.AutoStartNoticeBody, ToolTipIcon.Info);
                return true;
            }
            return false;
        }

        private void BtnSetup_Click(object sender, EventArgs e) => ShowSetupForm();

        private void ShowSetupForm()
        {
            using var setupForm = new SetupForm(_configService);
            setupForm.ShowDialog(this);
            _hdrService.Refresh();
            UpdatePathLabel();
        }

        private void BtnAbout_Click(object sender, EventArgs e)
        {
            using var aboutForm = new AboutForm();
            aboutForm.ShowDialog(this);
        }

        private void BtnRepo_Click(object sender, EventArgs e)
        {
            try {
                Process.Start(new ProcessStartInfo(RepoUrl) { UseShellExecute = true });
            }
            catch {
                // ignore: opening the browser is best-effort
            }
        }

        // ---------------------------------------------------------------- software update

        private void CancelPendingUpdate()
        {
            try { _updateCts?.Cancel(); } catch { /* best effort */ }
            _updateCts?.Dispose();
            _updateCts = null;
        }

        private void SetUpdateProgressVisible(bool visible)
        {
            if (_progressUpdate.Visible == visible)
                return;
            _progressUpdate.Visible = visible;
            _labelUpdateStatus.Height = S(visible ? 18 : 36);
            if (!visible)
                _progressUpdate.Value = 0;
        }

        private async void BtnCheckUpdate_Click(object? sender, EventArgs e)
        {
            if (_updateBusy)
                return;

            CancelPendingUpdate();
            var cts = new CancellationTokenSource();
            _updateCts = cts;
            _updateBusy = true;
            _pendingUpdate = null;
            _downloadedUpdatePath = null;
            _btnCheckUpdate.Enabled = false;
            _btnDownloadUpdate.Enabled = false;
            _btnDownloadUpdate.Kind = PillButtonKind.Primary;
            _btnDownloadUpdate.Text = Strings.UpdateDownloadButton;
            SetUpdateProgressVisible(false);
            _labelUpdateStatus.Text = Strings.UpdateChecking;

            try {
                var info = await UpdateService.CheckForUpdatesAsync(cts.Token);
                if (IsDisposed || cts.IsCancellationRequested)
                    return;

                if (info.IsNewerThan(UpdateService.CurrentVersion)) {
                    _pendingUpdate = info;
                    _labelUpdateStatus.Text = string.Format(Strings.UpdateAvailableFormat,
                        UpdateService.FormatVersion(info.LatestVersion),
                        UpdateService.FormatVersion(UpdateService.CurrentVersion));
                    if (info.DownloadUrl != null) {
                        _btnDownloadUpdate.Text = string.Format(Strings.UpdateDownloadVersionFormat,
                            UpdateService.FormatVersion(info.LatestVersion));
                        _btnDownloadUpdate.Enabled = true;
                    }
                    else {
                        _labelUpdateStatus.Text = Strings.UpdateErrorNoAsset;
                    }
                }
                else {
                    _labelUpdateStatus.Text = string.Format(Strings.UpdateUpToDateFormat,
                        UpdateService.FormatVersion(UpdateService.CurrentVersion));
                }
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested) {
                // cancelling on exit
            }
            catch (Exception ex) {
                if (!IsDisposed)
                    _labelUpdateStatus.Text = string.Format(Strings.UpdateCheckFailedFormat, ex.Message);
            }
            finally {
                _updateBusy = false;
                if (!IsDisposed) {
                    _btnCheckUpdate.Enabled = true;
                    if (_pendingUpdate?.DownloadUrl != null && _downloadedUpdatePath == null)
                        _btnDownloadUpdate.Enabled = true;
                }
                if (ReferenceEquals(_updateCts, cts))
                    _updateCts = null;
                cts.Dispose();
            }
        }

        private async void BtnDownloadUpdate_Click(object? sender, EventArgs e)
        {
            if (_updateBusy)
                return;

            // Second click after a successful download: install and restart.
            if (_downloadedUpdatePath != null && File.Exists(_downloadedUpdatePath)) {
                if (MessageBox.Show(this, Strings.UpdateInstallConfirm, Strings.AppName,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
                if (!ConfirmUnsavedListsBeforeExit())
                    return;
                try {
                    UpdateService.LaunchInstaller(_downloadedUpdatePath, UpdateService.ExecutablePath, Environment.ProcessId);
                }
                catch (Exception ex) {
                    MessageBox.Show(this, string.Format(Strings.UpdateInstallFailedFormat, ex.Message),
                        Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                ExitCompletely();
                return;
            }

            if (_pendingUpdate?.DownloadUrl == null)
                return;

            CancelPendingUpdate();
            var cts = new CancellationTokenSource();
            _updateCts = cts;
            _updateBusy = true;
            _btnCheckUpdate.Enabled = false;
            _btnDownloadUpdate.Enabled = false;
            _progressUpdate.Value = 0;
            SetUpdateProgressVisible(true);
            _labelUpdateStatus.Text = string.Format(Strings.UpdateDownloadingSpeedFormat, 0, UpdateService.FormatSpeed(0));

            var downloaded = false;
            try {
                var destination = UpdateService.UpdateFilePath;
                var progress = new Progress<DownloadProgress>(snapshot => {
                    if (!IsDisposed && _progressUpdate.Visible) {
                        _progressUpdate.Value = snapshot.Percent;
                        _labelUpdateStatus.Text = string.Format(Strings.UpdateDownloadingSpeedFormat,
                            (int)Math.Round(snapshot.Percent), UpdateService.FormatSpeed(snapshot.BytesPerSecond));
                    }
                });
                await UpdateService.DownloadUpdateAsync(_pendingUpdate, destination, progress, cts.Token);
                if (IsDisposed || cts.IsCancellationRequested)
                    return;

                _progressUpdate.Value = 100;
                _downloadedUpdatePath = destination;
                downloaded = true;
                SetUpdateProgressVisible(false);
                _labelUpdateStatus.Text = string.Format(Strings.UpdateDownloadedFormat, Path.GetFileName(destination));
                _btnDownloadUpdate.Text = Strings.UpdateInstallButton;
                _btnDownloadUpdate.Kind = PillButtonKind.Dark;

                // Apply the update automatically after a successful download: no second click or confirmation needed.
                // Keep the manual button as a fallback only when the user cancels the unsaved-lists prompt or launching fails.
                if (ConfirmUnsavedListsBeforeExit()) {
                    try {
                        UpdateService.LaunchInstaller(destination, UpdateService.ExecutablePath, Environment.ProcessId);
                        _labelUpdateStatus.Text = Strings.UpdateAutoInstalling;
                        _updateBusy = false;
                        ExitCompletely();
                        return;
                    }
                    catch (Exception ex) {
                        _labelUpdateStatus.Text = string.Format(Strings.UpdateInstallFailedFormat, ex.Message);
                        MessageBox.Show(this, string.Format(Strings.UpdateInstallFailedFormat, ex.Message),
                            Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested) {
                // cancelling on exit
            }
            catch (Exception ex) {
                if (!IsDisposed) {
                    SetUpdateProgressVisible(false);
                    _labelUpdateStatus.Text = string.Format(Strings.UpdateDownloadFailedFormat, ex.Message);
                }
            }
            finally {
                _updateBusy = false;
                if (!IsDisposed) {
                    SetUpdateProgressVisible(false);
                    _btnCheckUpdate.Enabled = true;
                    if (downloaded)
                        _btnDownloadUpdate.Enabled = true;
                    else if (_pendingUpdate?.DownloadUrl != null)
                        _btnDownloadUpdate.Enabled = true;
                }
                if (ReferenceEquals(_updateCts, cts))
                    _updateCts = null;
                cts.Dispose();
            }
        }

        private void BtnExit_Click(object sender, EventArgs e) => ExitCompletely();
        private void ExitMenuItem_Click(object sender, EventArgs e) => ExitCompletely();

        /// <summary>Clamps the window to the current screen so the initial layout never hangs off a small display.</summary>
        private void FitToScreen()
        {
            var area = Screen.FromControl(this).WorkingArea;
            var chromeW = Width - ClientSize.Width;
            var chromeH = Height - ClientSize.Height;
            var maxClientWidth = Math.Max(S(400), area.Width - chromeW - S(12));
            var maxClientHeight = Math.Max(S(560), area.Height - chromeH - S(12));
            var newW = Math.Min(ClientSize.Width, maxClientWidth);
            var newH = Math.Min(ClientSize.Height, maxClientHeight);
            if (newW != ClientSize.Width || newH != ClientSize.Height)
                ClientSize = new Size(newW, newH);
        }

        private void ShowTrayBalloon(string title, string body, ToolTipIcon icon = ToolTipIcon.Info)
        {
            if (_exiting || IsDisposed)
                return;

            void Show()
            {
                if (_exiting || IsDisposed)
                    return;
                try {
                    NotifyIconMain.Visible = true;
                    NotifyIconMain.ShowBalloonTip(5000, title, body, icon);
                }
                catch {
                    // best effort notification only
                }
            }

            try {
                if (!IsHandleCreated)
                    return;
                if (InvokeRequired)
                    BeginInvoke(new Action(Show));
                else
                    Show();
            }
            catch (InvalidOperationException) {
                // form already closing or disposed
            }
        }

        private void OnMultipleGamesDetected(int count)
        {
            ShowTrayBalloon(Strings.MultipleGamesTitle,
                string.Format(Strings.MultipleGamesBodyFormat, count), ToolTipIcon.Warning);
        }

        private void OnBetterGiLaunchFailed(string error)
        {
            if (_exiting || IsDisposed)
                return;

            void ShowBalloon()
            {
                if (_exiting || IsDisposed)
                    return;
                try {
                    NotifyIconMain.Visible = true;
                    NotifyIconMain.ShowBalloonTip(4000, Strings.AppName,
                        string.Format(Strings.BetterGiLaunchFailedFormat, error), ToolTipIcon.Warning);
                }
                catch {
                    // best effort notification only
                }
            }

            try {
                if (IsHandleCreated)
                    BeginInvoke(new Action(ShowBalloon));
            }
            catch (InvalidOperationException) {
                // form already closing or disposed
            }
        }

        private void OnAutoCloseRequested()
        {
            if (_exiting || IsDisposed)
                return;
            try {
                if (IsHandleCreated)
                    BeginInvoke(new Action(ExitCompletely));
            }
            catch (InvalidOperationException) {
                // form already closing or disposed
            }
        }

        /// <summary>
        /// Completely exits the app (game closed with "quit fully when game closes" on, or Exit pressed):
        /// saves the config, removes the tray icon and terminates the process, leaving nothing in the tray or background.
        /// </summary>
        public void ExitCompletely()
        {
            if (InvokeRequired) {
                try {
                    BeginInvoke(new Action(ExitCompletely));
                }
                catch (InvalidOperationException) {
                    // form already closing or disposed
                }
                return;
            }
            if (_exiting)
                return;
            if (!ConfirmUnsavedListsBeforeExit())
                return;
            _exiting = true;
            CancelPendingUpdate();

            try { _processService.CloseLinkedBetterGi(); } catch { /* best effort */ }
            try { _configService.Save(); } catch { /* best effort */ }
            try {
                NotifyIconMain.Visible = false;
                NotifyIconMain.Dispose();
            }
            catch { /* best effort */ }
            try { Application.Exit(); } catch { /* best effort */ }

            // Guarantee that no message loop, hidden form or tray icon keeps the process alive.
            Environment.Exit(0);
        }

        private void BtnOpenPickupConfig_Click(object sender, EventArgs e) => AutopickupService.OpenConfig();

        private void BtnOpenPluginEditor_Click(object? sender, EventArgs e)
        {
            if (!AutopickupService.EnsureExtracted(out var extractError)) {
                MessageBox.Show(this, string.Format(Strings.PluginEditorOpenFailedFormat, extractError),
                    Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            try {
                using var form = new PluginConfigForm(AutopickupService.ConfigPath);
                form.ShowDialog(this);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                MessageBox.Show(this, string.Format(Strings.PluginEditorOpenFailedFormat, ex.Message),
                    Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (!_listsDirty)
                LoadListsFromConfig();
            UpdatePickupConfigUi();
            RefreshTempBlacklistStatus(cleared: false);
        }

        // ---------------------------------------------------------------- third party dlls

        private void RefreshDllList()
        {
            _config.DllList = _config.DllList.Where(VerifyDll).ToList();

            ListBoxDlls.Items.Clear();
            ListBoxDlls.Items.AddRange(_config.DllList.ToArray<object>());
            UpdateDllTrustUi();
        }

        private void BtnAddDll_Click(object sender, EventArgs e)
        {
            if (DllAddDialog.ShowDialog(this) != DialogResult.OK)
                return;

            foreach (var file in DllAddDialog.FileNames) {
                if (!VerifyDll(file)) {
                    MessageBox.Show(this, string.Format(Strings.InvalidDllFormat, file),
                        Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    continue;
                }

                var info = _trustService.Inspect(file);
                if (info.State == PluginTrustState.Invalid) {
                    MessageBox.Show(this, Strings.DllTrustInvalid,
                        Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    continue;
                }
                if (!info.Allowed) {
                    var prompt = string.Format(Strings.PluginTrustPromptFormat, Path.GetFileName(file),
                        Environment.NewLine, info.Folder, ShortFingerprint(info.Fingerprint));
                    if (MessageBox.Show(this, prompt, Strings.PluginTrustPromptTitle,
                            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                        continue;
                    if (!_trustService.Approve(file)) {
                        MessageBox.Show(this, Strings.DllTrustApprovalFailed,
                            Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
                        continue;
                    }
                }

                if (!_config.DllList.Contains(file, StringComparer.OrdinalIgnoreCase))
                    _config.DllList.Add(file);
            }

            RefreshDllList();
            _configService.Save();
        }

        private void BtnRemoveDll_Click(object sender, EventArgs e)
        {
            var selectedIndex = ListBoxDlls.SelectedIndex;
            if (selectedIndex == -1)
                return;

            _config.DllList.RemoveAt(selectedIndex);
            RefreshDllList();
            _configService.Save();
        }

        private void BtnTrustDll_Click(object? sender, EventArgs e)
        {
            var index = ListBoxDlls.SelectedIndex;
            if (index < 0 || index >= _config.DllList.Count)
                return;
            var path = _config.DllList[index];
            var info = _trustService.Inspect(path);
            if (info.State == PluginTrustState.Invalid) {
                _labelDllTrustStatus.Text = Strings.DllTrustInvalid;
                return;
            }
            if (!_trustService.Approve(path)) {
                _labelDllTrustStatus.Text = Strings.DllTrustApprovalFailed;
                return;
            }
            UpdateDllTrustUi();
        }

        private void BtnRevokeDll_Click(object? sender, EventArgs e)
        {
            var index = ListBoxDlls.SelectedIndex;
            if (index < 0 || index >= _config.DllList.Count)
                return;
            var path = _config.DllList[index];
            _trustService.Revoke(path);
            UpdateDllTrustUi();
        }

        private void UpdateDllTrustUi()
        {
            if (_labelDllTrustStatus == null || _btnTrustDll == null || _btnRevokeDll == null)
                return;

            var index = ListBoxDlls.SelectedIndex;
            string status;
            if (index < 0 || index >= _config.DllList.Count) {
                status = Strings.DllTrustSelectHint;
                _btnTrustDll.Enabled = false;
                _btnRevokeDll.Enabled = false;
            }
            else {
                var info = _trustService.Inspect(_config.DllList[index]);
                status = info.State switch
                {
                    PluginTrustState.Trusted => string.Format(Strings.DllTrustTrustedFormat, ShortFingerprint(info.Fingerprint)),
                    PluginTrustState.Changed => Strings.DllTrustChanged,
                    PluginTrustState.Untrusted => Strings.DllTrustUntrusted,
                    _ => Strings.DllTrustInvalid
                };
                _btnTrustDll.Enabled = info.State is PluginTrustState.Untrusted or PluginTrustState.Changed;
                _btnRevokeDll.Enabled = info.State is PluginTrustState.Trusted or PluginTrustState.Changed;
            }

            var conflictNames = GetConflictNames();
            if (conflictNames.Count > 0)
                status += Environment.NewLine + string.Format(Strings.DllConflictStatusFormat, string.Join(", ", conflictNames));
            _labelDllTrustStatus.Text = status;
        }

        private List<string> GetConflictNames()
        {
            try {
                return PluginTrustService.FindConflicts(_config.DllList, Path.Combine(AppContext.BaseDirectory, "plugins"))
                    .Select(conflict => conflict.DllName)
                    .ToList();
            }
            catch {
                return new List<string>();
            }
        }

        private static string ShortFingerprint(string fingerprint)
        {
            if (string.IsNullOrEmpty(fingerprint))
                return "-";
            return fingerprint.Length <= 16 ? fingerprint : fingerprint[..16] + "…";
        }

        private static bool VerifyDll(string fullPath)
        {
            if (!File.Exists(fullPath))
                return false;

            try {
                using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var peReader = new PEReader(fs);
                return !peReader.HasMetadata && peReader.PEHeaders.CoffHeader.Machine == Machine.Amd64;
            }
            catch (BadImageFormatException) {
                return false;
            }
            catch (IOException) {
                return false;
            }
        }

        private void ListBoxDlls_Format(object sender, ListControlConvertEventArgs e)
        {
            e.Value = Path.GetFileName(e.Value as string);
        }

        private void ListBoxDlls_MouseMove(object sender, MouseEventArgs e)
        {
            var index = ListBoxDlls.IndexFromPoint(e.Location);
            if (index < 0 || index >= _config.DllList.Count)
                return;

            ToolTipMain.SetToolTip(ListBoxDlls, _config.DllList[index]);
        }

        // ---------------------------------------------------------------- tray

        private void NotifyIconMain_DoubleClick(object sender, EventArgs e) => RestoreFromTray();

        private void NotifyAndHide()
        {
            NotifyIconMain.Visible = true;
            NotifyIconMain.Text = string.Format(Strings.TrayTextFormat, _config.FPSTarget);
            if (!_notifyOnce) {
                NotifyIconMain.ShowBalloonTip(500);
                _notifyOnce = true;
            }

            ShowInTaskbar = false;
            Hide();
        }

        public void RestoreFromTray()
        {
            if (InvokeRequired) {
                Invoke(RestoreFromTray);
                return;
            }

            WindowState = FormWindowState.Normal;
            ShowInTaskbar = true;
            TopMost = true;
            Show();
            Activate();
            TopMost = false;

            Location = _windowLocation;
            Size = _windowSize;
        }
    }
}
