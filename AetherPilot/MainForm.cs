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

        private readonly ConfigService _configService;
        private readonly Config _config;
        private readonly ProcessService _processService;
        private readonly HdrService _hdrService;
        private readonly Panel[] _pages;

        private Point _windowLocation;
        private Size _windowSize;
        private bool _notifyOnce;
        private bool _initializing = true;
        private bool _syncing;
        private int _currentPage = -1;

        public MainForm(ConfigService configService, ProcessService processService, HdrService hdrService)
        {
            InitializeComponent();
            Localizer.Apply(this);
            InputFPS.Controls[0].Visible = false; // hide the little spinner arrows: the big number is typed or dragged with the slider

            _configService = configService;
            _config = configService.Config;
            _processService = processService;
            _hdrService = hdrService;
            _processService.AutoCloseRequested += () => BeginInvoke(Application.Exit);

            _pages = new[] { HomePage, PickupPage, OptionsPage, MorePage };

            NavBar.SetLabels(new[] {
                Strings.NavHome, Strings.NavPickup, Strings.NavOptions, Strings.NavMore
            });

            WireOptionsWheel();
            SetupBindings();
            UpdatePathLabel();
            UpdateStatusSummary();
            UpdateLaunchState();

            _initializing = false;
            NavBar.ResetSelection(0);
            ShowPage(0);
        }

        // ---------------------------------------------------------------- bindings

        private void SetupBindings()
        {
            _initializing = true;
            InputFPS.DataBindings.Add(nameof(NumericUpDown.Value), _config, nameof(Config.FPSTarget), true, DataSourceUpdateMode.OnPropertyChanged);
            SliderFPS.DataBindings.Add(nameof(ElasticSlider.Value), _config, nameof(Config.FPSTarget), true, DataSourceUpdateMode.OnPropertyChanged);

            // home page: independent feature switches, saved the moment they change.
            // Auto Pickup is owned by the single config binding on ToggleAutoPickup; the mirror switch
            // on the pickup page only reflects / forwards through the guarded handler below (a second
            // DataBinding to the same property fought with the first and corrupted the OFF state).
            BindToggle(ToggleFpsUnlock, nameof(Config.FpsUnlock));
            BindToggle(ToggleAutoPickup, nameof(Config.AutoPickup));
            TogglePickupPage.CheckedChanged += TogglePickupPage_CheckedChanged;
            BindToggle(ToggleHdr, nameof(Config.UseHDR));
            BindToggle(TogglePowerSave, nameof(Config.UsePowerSave));
            BindToggle(ToggleMobileUI, nameof(Config.UseMobileUI));
            BindToggle(ToggleAutoClose, nameof(Config.AutoClose));
            BindToggle(ToggleAutoStart, nameof(Config.AutoStart));

            // page 4: launch options
            BindOption(ToggleBorderless, nameof(Config.PopupWindow));
            BindOption(ToggleFullscreen, nameof(Config.Fullscreen));
            BindOption(ToggleExclusive, nameof(Config.IsExclusiveFullscreen));
            BindOption(ToggleCustomRes, nameof(Config.UseCustomRes));
            BindOption(ToggleStartMinimized, nameof(Config.StartMinimized));
            BindOption(ToggleSuspendLoad, nameof(Config.SuspendLoad));

            InputResX.DataBindings.Add(nameof(NumericUpDown.Value), _config, nameof(Config.CustomResX), true, DataSourceUpdateMode.OnPropertyChanged);
            InputResY.DataBindings.Add(nameof(NumericUpDown.Value), _config, nameof(Config.CustomResY), true, DataSourceUpdateMode.OnPropertyChanged);
            InputMonitorNum.DataBindings.Add(nameof(NumericUpDown.Value), _config, nameof(Config.MonitorNum), true, DataSourceUpdateMode.OnPropertyChanged);
            ComboPriority.DataBindings.Add(nameof(ComboBox.SelectedIndex), _config, nameof(Config.Priority), true, DataSourceUpdateMode.OnPropertyChanged);

            InputResX.ValueChanged += OptionValueChanged;
            InputResY.ValueChanged += OptionValueChanged;
            InputMonitorNum.ValueChanged += OptionValueChanged;
            ComboPriority.SelectedIndexChanged += OptionValueChanged;

            RefreshDllList();

            _initializing = false;
        }


        /// <summary>Forwards mouse-wheel input from the option rows/cards to the scrolling options panel.</summary>
        private void WireOptionsWheel()
        {
            void Attach(Control control, Panel scroll)
            {
                control.MouseWheel += (_, e) => {
                    var bar = scroll.VerticalScroll;
                    if (!bar.Visible)
                        return;
                    var y = Math.Clamp(bar.Value - e.Delta, bar.Minimum, bar.Maximum);
                    scroll.AutoScrollPosition = new Point(0, y);
                };
                foreach (Control child in control.Controls)
                    Attach(child, scroll);
            }

            foreach (var scroll in new[] { PageHomeScroll, PageOptionsScroll })
                foreach (Control child in scroll.Controls)
                    Attach(child, scroll);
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

        private void BindToggle(CheckBox toggle, string propertyName)
        {
            toggle.DataBindings.Add(nameof(CheckBox.Checked), _config, propertyName, true, DataSourceUpdateMode.OnPropertyChanged);
            toggle.CheckedChanged += FeatureToggle_CheckedChanged;
        }

        private void BindOption(CheckBox toggle, string propertyName)
        {
            toggle.DataBindings.Add(nameof(CheckBox.Checked), _config, propertyName, true, DataSourceUpdateMode.OnPropertyChanged);
            toggle.CheckedChanged += OptionToggle_CheckedChanged;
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
            _configService.Save();
        }

        private void UpdateLaunchState()
        {
            InputResX.Enabled = _config.UseCustomRes;
            InputResY.Enabled = _config.UseCustomRes;
            ToggleExclusive.Enabled = _config is { Fullscreen: true, PopupWindow: false };
        }

        /// <summary>Re-reads every switch from the config (keeps the duplicated toggles consistent across pages).</summary>
        private void SyncTogglesFromConfig()
        {
            _initializing = true;
            try {
                ToggleFpsUnlock.Checked = _config.FpsUnlock;
                ToggleAutoPickup.Checked = _config.AutoPickup;
                TogglePickupPage.Checked = _config.AutoPickup;
                ToggleHdr.Checked = _config.UseHDR;
                TogglePowerSave.Checked = _config.UsePowerSave;
                ToggleMobileUI.Checked = _config.UseMobileUI;
                ToggleAutoClose.Checked = _config.AutoClose;
                ToggleAutoStart.Checked = _config.AutoStart;
                ToggleBorderless.Checked = _config.PopupWindow;
                ToggleFullscreen.Checked = _config.Fullscreen;
                ToggleExclusive.Checked = _config.IsExclusiveFullscreen;
                ToggleCustomRes.Checked = _config.UseCustomRes;
                ToggleStartMinimized.Checked = _config.StartMinimized;
                ToggleSuspendLoad.Checked = _config.SuspendLoad;
            }
            finally {
                _initializing = false;
            }
            UpdateLaunchState();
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

            _currentPage = index;
            for (var i = 0; i < _pages.Length; i++)
                _pages[i].Visible = i == index;

            if (NavBar.SelectedIndex != index)
                NavBar.SelectedIndex = index;

            SyncTogglesFromConfig();
            UpdateStatusSummary();
            UpdatePathLabel();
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
            CaptionFit.Apply(this);
            _windowLocation = Location;
            _windowSize = Size;

            if (_config.AutoStart)
                StartGame();
            else if (_config.StartMinimized)
                WindowState = FormWindowState.Minimized;
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            _configService.Save();
            NotifyIconMain.Visible = false;
        }

        private void MainForm_Resize(object sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized)
                NotifyAndHide();
        }

        // ---------------------------------------------------------------- actions

        private void BtnStartGame_Click(object sender, EventArgs e) => StartGame();
        private void StartGameMenuItem_Click(object sender, EventArgs e) => StartGame();

        private void StartGame()
        {
            if (!File.Exists(_config.GamePath))
                ShowSetupForm();

            if (_processService.StartGame())
                WindowState = FormWindowState.Minimized;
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

        private void BtnExit_Click(object sender, EventArgs e) => Application.Exit();
        private void ExitMenuItem_Click(object sender, EventArgs e) => Application.Exit();

        private void BtnOpenPickupConfig_Click(object sender, EventArgs e) => AutopickupService.OpenConfig();

        // ---------------------------------------------------------------- third party dlls

        private void RefreshDllList()
        {
            _config.DllList = _config.DllList.Where(VerifyDll).ToList();

            ListBoxDlls.Items.Clear();
            ListBoxDlls.Items.AddRange(_config.DllList.ToArray<object>());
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
