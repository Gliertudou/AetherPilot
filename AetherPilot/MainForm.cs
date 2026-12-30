using AetherPilot.Controls;
using AetherPilot.Model;
using AetherPilot.Resources;
using AetherPilot.Service;
using AetherPilot.Utility;

namespace AetherPilot
{
    public partial class MainForm : Form
    {
        private readonly ConfigService _configService;
        private readonly Config _config;
        private readonly ProcessService _processService;
        private readonly HdrService _hdrService;

        private Point _windowLocation;
        private Size _windowSize;
        private bool _notifyOnce;
        private bool _initializing = true;

        public MainForm(ConfigService configService, ProcessService processService, HdrService hdrService)
        {
            InitializeComponent();
            Localizer.Apply(this);
            Theme.ApplyRoundedRegion(BtnStartGame, 12);
            _configService = configService;
            _config = configService.Config;
            _processService = processService;
            _hdrService = hdrService;
            _processService.AutoCloseRequested += () => BeginInvoke(Application.Exit);

            SetupBindings();
            _initializing = false;
        }

        private void SetupBindings()
        {
            InputFPS.DataBindings.Add(nameof(InputFPS.Value), _config, nameof(Config.FPSTarget), true, DataSourceUpdateMode.OnPropertyChanged);
            SliderFPS.DataBindings.Add(nameof(SliderFPS.Value), _config, nameof(Config.FPSTarget), true, DataSourceUpdateMode.OnPropertyChanged);

            // independent feature switches on the main page (saved immediately when toggled)
            BindToggle(ToggleFpsUnlock, nameof(Config.FpsUnlock));
            BindToggle(ToggleAutoPickup, nameof(Config.AutoPickup));
            BindToggle(ToggleHdr, nameof(Config.UseHDR));
            BindToggle(TogglePowerSave, nameof(Config.UsePowerSave));
            BindToggle(ToggleMobileUI, nameof(Config.UseMobileUI));
            BindToggle(ToggleAutoClose, nameof(Config.AutoClose));
            BindToggle(ToggleAutoStart, nameof(Config.AutoStart));
        }

        private void BindToggle(CheckBox toggle, string propertyName)
        {
            toggle.DataBindings.Add(nameof(CheckBox.Checked), _config, propertyName, true, DataSourceUpdateMode.OnPropertyChanged);
            toggle.CheckedChanged += FeatureToggle_CheckedChanged;
        }

        private void FeatureToggle_CheckedChanged(object? sender, EventArgs e)
        {
            if (_initializing)
                return;

            _configService.Save();

            // HDR is forced on by a registry watcher: restart it when the switch changes
            if (ReferenceEquals(sender, ToggleHdr))
                _hdrService.Refresh();
        }

        /// <summary>Re-reads the switches from the config after the settings dialog was closed (it edits the same Config instance).</summary>
        private void ReloadToggles()
        {
            _initializing = true;
            try {
                ToggleFpsUnlock.Checked = _config.FpsUnlock;
                ToggleAutoPickup.Checked = _config.AutoPickup;
                ToggleHdr.Checked = _config.UseHDR;
                TogglePowerSave.Checked = _config.UsePowerSave;
                ToggleMobileUI.Checked = _config.UseMobileUI;
                ToggleAutoClose.Checked = _config.AutoClose;
                ToggleAutoStart.Checked = _config.AutoStart;
            }
            finally {
                _initializing = false;
            }
        }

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

        private void BtnStartGame_Click(object sender, EventArgs e) => StartGame();

        private void StartGameMenuItem_Click(object sender, EventArgs e) => StartGame();

        private void StartGame()
        {
            if (!File.Exists(_config.GamePath))
                ShowSetupForm();

            if (_processService.StartGame())
                WindowState = FormWindowState.Minimized;
        }

        private void SettingsMenuItem_Click(object sender, EventArgs e)
        {
            using var settingsForm = new SettingsForm(_configService);
            settingsForm.ShowDialog(this);
            ReloadToggles();
            _hdrService.Refresh();
        }

        private void SetupMenuItem_Click(object sender, EventArgs e) => ShowSetupForm();

        private void ShowSetupForm()
        {
            using var setupForm = new SetupForm(_configService);
            setupForm.ShowDialog(this);
            _hdrService.Refresh();
        }

        private void AboutMenuItem_Click(object sender, EventArgs e)
        {
            using var aboutForm = new AboutForm();
            aboutForm.ShowDialog(this);
        }

        private void ExitMenuItem_Click(object sender, EventArgs e) => Application.Exit();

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
