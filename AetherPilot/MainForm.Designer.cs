using AetherPilot.Controls;

namespace AetherPilot
{
    partial class MainForm
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null)) {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            var resources = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));

            // ------------------------------------------------------------ header
            LabelBrand = new Label();
            LabelBrandSub = new Label();
            LabelBrand.AutoSize = true;
            LabelBrand.BackColor = Color.Transparent;
            LabelBrand.Font = new Font("Segoe UI", 17F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelBrand.ForeColor = Theme.TextPrimary;
            LabelBrand.Location = new Point(24, 12);
            LabelBrand.Name = "LabelBrand";
            LabelBrand.Text = "AetherPilot";

            LabelBrandSub.AutoSize = true;
            LabelBrandSub.BackColor = Color.Transparent;
            LabelBrandSub.Font = new Font("Segoe UI", 8F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelBrandSub.ForeColor = Theme.TextSecondary;
            LabelBrandSub.Location = new Point(27, 46);
            LabelBrandSub.Name = "LabelBrandSub";
            LabelBrandSub.Text = "FPS UNLOCK  ·  AUTO PICKUP";

            // ------------------------------------------------------------ page host
            PageHost = new Panel();
            // Bounds are managed explicitly in ApplyResponsiveLayout (no Anchor/Dock there to fight the resize handler).
            PageHost.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            PageHost.BackColor = Theme.WindowBack;
            PageHost.Location = new Point(0, 80);
            PageHost.Name = "PageHost";
            PageHost.Size = new Size(420, 528);

            HomePage = new Panel { Name = "HomePage", BackColor = Theme.WindowBack, Dock = DockStyle.Fill };
            PickupPage = new Panel { Name = "PickupPage", BackColor = Theme.WindowBack, Dock = DockStyle.Fill, Visible = false };
            OptionsPage = new Panel { Name = "OptionsPage", BackColor = Theme.WindowBack, Dock = DockStyle.Fill, Visible = false };
            MorePage = new Panel { Name = "MorePage", BackColor = Theme.WindowBack, Dock = DockStyle.Fill, Visible = false };

            // ------------------------------------------------------------ page 1 · home (target FPS + feature switches, merged & scrollable)
            PageHomeScroll = new Panel();
            PageHomeScroll.AutoScroll = true;
            PageHomeScroll.BackColor = Theme.WindowBack;
            PageHomeScroll.Dock = DockStyle.Fill;
            PageHomeScroll.Name = "PageHomeScroll";

            LabelFpsTarget = new Label();
            LabelFpsTarget.AutoSize = true;
            LabelFpsTarget.BackColor = Color.Transparent;
            LabelFpsTarget.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelFpsTarget.ForeColor = Theme.TextSecondary;
            LabelFpsTarget.Location = new Point(28, 8);
            LabelFpsTarget.Name = "LabelFpsTarget";
            LabelFpsTarget.Text = "Target FPS";

            CardFps = new CardPanel();
            CardFps.Location = new Point(24, 34);
            CardFps.Name = "CardFps";
            CardFps.Size = new Size(372, 194);
            CardFps.TabIndex = 1;

            InputFPS = new BigNumberInput();
            InputFPS.Font = new Font("Segoe UI", 24F, FontStyle.Bold, GraphicsUnit.Point, 0);
            InputFPS.ForeColor = Theme.TextPrimary;
            InputFPS.Location = new Point(20, 12);
            InputFPS.Maximum = new decimal(new int[] { 1000, 0, 0, 0 });
            InputFPS.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            InputFPS.Name = "InputFPS";
            InputFPS.Size = new Size(142, 48);
            InputFPS.TabIndex = 1;
            InputFPS.Value = new decimal(new int[] { 120, 0, 0, 0 });

            LabelUnit = new Label();
            LabelUnit.AutoSize = true;
            LabelUnit.BackColor = Color.Transparent;
            LabelUnit.Font = new Font("Segoe UI", 11F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelUnit.ForeColor = Theme.TextSecondary;
            LabelUnit.Location = new Point(166, 33);
            LabelUnit.Name = "LabelUnit";
            LabelUnit.Text = "FPS";

            SliderFPS = new ElasticSlider();
            SliderFPS.Location = new Point(8, 80);
            SliderFPS.Maximum = 1000;
            SliderFPS.Minimum = 1;
            SliderFPS.Name = "SliderFPS";
            SliderFPS.Size = new Size(356, 110);
            SliderFPS.TabIndex = 2;
            SliderFPS.Value = 120;

            CardFps.Controls.Add(LabelFpsTarget);
            CardFps.Controls.Add(InputFPS);
            CardFps.Controls.Add(LabelUnit);
            CardFps.Controls.Add(SliderFPS);

            CardStatus = new CardPanel();
            CardStatus.Location = new Point(24, 240);
            CardStatus.Name = "CardStatus";
            CardStatus.Size = new Size(372, 84);

            LabelStatusTitle = new Label();
            LabelStatusTitle.AutoSize = true;
            LabelStatusTitle.BackColor = Color.Transparent;
            LabelStatusTitle.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelStatusTitle.ForeColor = Theme.TextSecondary;
            LabelStatusTitle.Location = new Point(18, 10);
            LabelStatusTitle.Name = "LabelStatusTitle";
            LabelStatusTitle.Text = "Status";

            LabelHomeStatus = new Label();
            LabelHomeStatus.AutoSize = false;
            LabelHomeStatus.BackColor = Color.Transparent;
            LabelHomeStatus.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelHomeStatus.ForeColor = Theme.TextPrimary;
            LabelHomeStatus.Location = new Point(18, 36);
            LabelHomeStatus.Name = "LabelHomeStatus";
            LabelHomeStatus.Size = new Size(336, 26);
            LabelHomeStatus.Text = "—";

            CardStatus.Controls.Add(LabelStatusTitle);
            CardStatus.Controls.Add(LabelHomeStatus);

            BtnStartGame = new PillButton();
            BtnStartGame.Kind = PillButtonKind.Primary;
            BtnStartGame.Cursor = Cursors.Hand;
            BtnStartGame.Font = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnStartGame.Location = new Point(24, 338);
            BtnStartGame.Name = "BtnStartGame";
            BtnStartGame.Size = new Size(372, 52);
            BtnStartGame.TabIndex = 4;
            BtnStartGame.Text = "Start Game";
            BtnStartGame.Click += BtnStartGame_Click;

            LabelHomeTip = new Label();
            LabelHomeTip.AutoSize = false;
            LabelHomeTip.BackColor = Color.Transparent;
            LabelHomeTip.Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelHomeTip.ForeColor = Theme.TextSecondary;
            LabelHomeTip.Location = new Point(24, 396);
            LabelHomeTip.Name = "LabelHomeTip";
            LabelHomeTip.Size = new Size(372, 18);
            LabelHomeTip.Text = "The unlocker minimizes to tray after launch";
            LabelHomeTip.TextAlign = ContentAlignment.MiddleCenter;

            // feature switches (formerly the separate "switches" page) live in the same scroll view
            LabelSwitches = new Label();
            LabelSwitches.AutoSize = true;
            LabelSwitches.BackColor = Color.Transparent;
            LabelSwitches.Font = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelSwitches.ForeColor = Theme.TextPrimary;
            LabelSwitches.Location = new Point(28, 430);
            LabelSwitches.Name = "LabelSwitches";
            LabelSwitches.Text = "Features";

            CardToggles = new CardPanel();
            CardToggles.Location = new Point(24, 464);
            CardToggles.Name = "CardToggles";
            CardToggles.Size = new Size(372, 328);

            LabelRowFpsUnlock = new Label();
            ToggleFpsUnlock = new ToggleSwitch();
            AddToggleRow(CardToggles, LabelRowFpsUnlock, ToggleFpsUnlock, 0, "Unlock FPS");
            LabelRowFpsUnlock.Name = "LabelRowFpsUnlock";
            ToggleFpsUnlock.Name = "ToggleFpsUnlock";

            LabelRowAutoPickup = new Label();
            ToggleAutoPickup = new ToggleSwitch();
            AddToggleRow(CardToggles, LabelRowAutoPickup, ToggleAutoPickup, 1, "Auto Pickup");
            LabelRowAutoPickup.Name = "LabelRowAutoPickup";
            ToggleAutoPickup.Name = "ToggleAutoPickup";

            LabelRowHdr = new Label();
            ToggleHdr = new ToggleSwitch();
            AddToggleRow(CardToggles, LabelRowHdr, ToggleHdr, 2, "Enable HDR");
            LabelRowHdr.Name = "LabelRowHdr";
            ToggleHdr.Name = "ToggleHdr";

            LabelRowPowerSave = new Label();
            TogglePowerSave = new ToggleSwitch();
            AddToggleRow(CardToggles, LabelRowPowerSave, TogglePowerSave, 3, "Power Saving");
            LabelRowPowerSave.Name = "LabelRowPowerSave";
            TogglePowerSave.Name = "TogglePowerSave";

            LabelRowMobileUi = new Label();
            ToggleMobileUI = new ToggleSwitch();
            AddToggleRow(CardToggles, LabelRowMobileUi, ToggleMobileUI, 4, "Mobile UI");
            LabelRowMobileUi.Name = "LabelRowMobileUi";
            ToggleMobileUI.Name = "ToggleMobileUI";

            LabelRowAutoClose = new Label();
            ToggleAutoClose = new ToggleSwitch();
            AddToggleRow(CardToggles, LabelRowAutoClose, ToggleAutoClose, 5, "Quit Fully When Game Closes");
            LabelRowAutoClose.Name = "LabelRowAutoClose";
            ToggleAutoClose.Name = "ToggleAutoClose";

            CBAutoStart = new Label();
            ToggleAutoStart = new ToggleSwitch();
            AddToggleRow(CardToggles, CBAutoStart, ToggleAutoStart, 6, "Start Game Automatically");
            CBAutoStart.Name = "CBAutoStart";
            ToggleAutoStart.Name = "ToggleAutoStart";

            LabelRowBetterGi = new Label();
            ToggleBetterGiLink = new ToggleSwitch();
            AddToggleRow(CardToggles, LabelRowBetterGi, ToggleBetterGiLink, 7, "Link BetterGI");
            LabelRowBetterGi.Name = "LabelRowBetterGi";
            ToggleBetterGiLink.Name = "ToggleBetterGiLink";

            AddSeparators(CardToggles, 8, 40, 8, 18, 356);

            LabelSwitchesHint = new Label();
            LabelSwitchesHint.AutoSize = true;
            LabelSwitchesHint.BackColor = Color.Transparent;
            LabelSwitchesHint.Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelSwitchesHint.ForeColor = Theme.TextSecondary;
            LabelSwitchesHint.Location = new Point(28, 804);
            LabelSwitchesHint.Name = "LabelSwitchesHint";
            LabelSwitchesHint.Text = "Changes are saved immediately";

            PageHomeScroll.Controls.Add(LabelSwitchesHint);
            PageHomeScroll.Controls.Add(CardToggles);
            PageHomeScroll.Controls.Add(LabelSwitches);
            PageHomeScroll.Controls.Add(LabelHomeTip);
            PageHomeScroll.Controls.Add(BtnStartGame);
            PageHomeScroll.Controls.Add(CardStatus);
            PageHomeScroll.Controls.Add(CardFps);
            PageHomeScroll.Controls.Add(LabelFpsTarget);
            HomePage.Controls.Add(PageHomeScroll);
            // ------------------------------------------------------------ page 3 · pickup
            PagePickupScroll = new Panel();
            PagePickupScroll.AutoScroll = true;
            PagePickupScroll.BackColor = Theme.WindowBack;
            PagePickupScroll.Dock = DockStyle.Fill;
            PagePickupScroll.Name = "PagePickupScroll";

            LabelPickupTitle = new Label();
            LabelPickupTitle.AutoSize = true;
            LabelPickupTitle.BackColor = Color.Transparent;
            LabelPickupTitle.Font = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelPickupTitle.ForeColor = Theme.TextPrimary;
            LabelPickupTitle.Location = new Point(28, 10);
            LabelPickupTitle.Name = "LabelPickupTitle";
            LabelPickupTitle.Text = "Auto Pickup";

            CardPickup = new CardPanel();
            CardPickup.Location = new Point(24, 44);
            CardPickup.Name = "CardPickup";
            CardPickup.Size = new Size(372, 240);

            LabelPickupEnable = new Label();
            LabelPickupEnable.AutoSize = true;
            LabelPickupEnable.BackColor = Color.Transparent;
            LabelPickupEnable.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelPickupEnable.ForeColor = Theme.TextPrimary;
            LabelPickupEnable.Location = new Point(18, 20);
            LabelPickupEnable.Name = "LabelPickupEnable";
            LabelPickupEnable.Text = "Enable Auto Pickup";

            TogglePickupPage = new ToggleSwitch();
            TogglePickupPage.Location = new Point(308, 16);
            TogglePickupPage.Name = "TogglePickupPage";
            TogglePickupPage.Size = new Size(46, 24);
            TogglePickupPage.TabIndex = 1;

            LabelPickupNote2 = new Label();
            LabelPickupNote2.AutoSize = false;
            LabelPickupNote2.BackColor = Color.Transparent;
            LabelPickupNote2.Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelPickupNote2.ForeColor = Theme.TextSecondary;
            LabelPickupNote2.Location = new Point(18, 72);
            LabelPickupNote2.Name = "LabelPickupNote2";
            LabelPickupNote2.Size = new Size(336, 130);
            LabelPickupNote2.Text = "Built-in plugin: picks up drops, relics and collectibles automatically.\r\nConfig: plugins\\Autopickup\\config.ini (changes apply within about 1 second).\r\nTemporarily blacklisted items are written to Autopickup.black in the same folder.";

            BtnOpenPickupConfig = new PillButton();
            BtnOpenPickupConfig.Kind = PillButtonKind.Dark;
            BtnOpenPickupConfig.Cursor = Cursors.Hand;
            BtnOpenPickupConfig.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnOpenPickupConfig.Location = new Point(16, 178);
            BtnOpenPickupConfig.Name = "BtnOpenPickupConfig";
            BtnOpenPickupConfig.Size = new Size(340, 46);
            BtnOpenPickupConfig.TabIndex = 3;
            BtnOpenPickupConfig.Text = "Open config.ini";
            BtnOpenPickupConfig.Click += BtnOpenPickupConfig_Click;

            CardPickup.Controls.Add(BtnOpenPickupConfig);
            CardPickup.Controls.Add(LabelPickupNote2);
            CardPickup.Controls.Add(TogglePickupPage);
            CardPickup.Controls.Add(LabelPickupEnable);
            CardPickup.Controls.Add(new Panel {
                Name = "PickupSeparator", BackColor = Theme.Divider, Location = new Point(16, 56), Size = new Size(340, 1)
            });

            // pickup lists card: whitelist mode, blacklist preset 1..3, black/white item editors
            LabelPickupListsTitle = new Label();
            LabelPickupListsTitle.AutoSize = true;
            LabelPickupListsTitle.BackColor = Color.Transparent;
            LabelPickupListsTitle.Font = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelPickupListsTitle.ForeColor = Theme.TextPrimary;
            LabelPickupListsTitle.Location = new Point(28, 296);
            LabelPickupListsTitle.Name = "LabelPickupListsTitle";
            LabelPickupListsTitle.Text = "Pickup Lists";

            CardPickupLists = new CardPanel();
            CardPickupLists.Location = new Point(24, 328);
            CardPickupLists.Name = "CardPickupLists";
            CardPickupLists.Size = new Size(372, 732);

            LabelRowWhitelistMode = new Label();
            LabelRowWhitelistMode.AutoSize = true;
            LabelRowWhitelistMode.BackColor = Color.Transparent;
            LabelRowWhitelistMode.Font = new Font("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelRowWhitelistMode.ForeColor = Theme.TextPrimary;
            LabelRowWhitelistMode.Location = new Point(18, 20);
            LabelRowWhitelistMode.Name = "LabelRowWhitelistMode";
            LabelRowWhitelistMode.Text = "Whitelist Mode";

            ToggleWhitelistMode = new ToggleSwitch();
            ToggleWhitelistMode.Location = new Point(308, 16);
            ToggleWhitelistMode.Name = "ToggleWhitelistMode";
            ToggleWhitelistMode.Size = new Size(46, 24);
            ToggleWhitelistMode.TabIndex = 1;

            LabelWhitelistModeHint = new Label();
            LabelWhitelistModeHint.AutoSize = false;
            LabelWhitelistModeHint.BackColor = Color.Transparent;
            LabelWhitelistModeHint.Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelWhitelistModeHint.ForeColor = Theme.TextSecondary;
            LabelWhitelistModeHint.Location = new Point(18, 48);
            LabelWhitelistModeHint.Name = "LabelWhitelistModeHint";
            LabelWhitelistModeHint.Size = new Size(336, 28);
            LabelWhitelistModeHint.Text = "On: custom whitelist; if empty, built-in BetterGI whitelist. Blacklist still excludes.";

            var pickupListsSeparator = new Panel {
                Name = "PickupListsSeparator",
                BackColor = Theme.Divider,
                Location = new Point(16, 82),
                Size = new Size(340, 1)
            };

            LabelRowPreset = new Label();
            LabelRowPreset.AutoSize = true;
            LabelRowPreset.BackColor = Color.Transparent;
            LabelRowPreset.Font = new Font("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelRowPreset.ForeColor = Theme.TextPrimary;
            LabelRowPreset.Location = new Point(18, 96);
            LabelRowPreset.Name = "LabelRowPreset";
            LabelRowPreset.Text = "Blacklist Preset";

            BtnPreset1 = new PillButton();
            BtnPreset1.Kind = PillButtonKind.Ghost;
            BtnPreset1.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnPreset1.Location = new Point(210, 90);
            BtnPreset1.Name = "BtnPreset1";
            BtnPreset1.Size = new Size(44, 30);
            BtnPreset1.TabIndex = 2;
            BtnPreset1.Text = "1";
            BtnPreset1.Click += PresetButton_Click;

            BtnPreset2 = new PillButton();
            BtnPreset2.Kind = PillButtonKind.Ghost;
            BtnPreset2.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnPreset2.Location = new Point(260, 90);
            BtnPreset2.Name = "BtnPreset2";
            BtnPreset2.Size = new Size(44, 30);
            BtnPreset2.TabIndex = 3;
            BtnPreset2.Text = "2";
            BtnPreset2.Click += PresetButton_Click;

            BtnPreset3 = new PillButton();
            BtnPreset3.Kind = PillButtonKind.Ghost;
            BtnPreset3.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnPreset3.Location = new Point(310, 90);
            BtnPreset3.Name = "BtnPreset3";
            BtnPreset3.Size = new Size(44, 30);
            BtnPreset3.TabIndex = 4;
            BtnPreset3.Text = "3";
            BtnPreset3.Click += PresetButton_Click;

            LabelBlacklistTitle = new Label();
            LabelBlacklistTitle.AutoSize = true;
            LabelBlacklistTitle.BackColor = Color.Transparent;
            LabelBlacklistTitle.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelBlacklistTitle.ForeColor = Theme.TextPrimary;
            LabelBlacklistTitle.Location = new Point(18, 132);
            LabelBlacklistTitle.Name = "LabelBlacklistTitle";
            LabelBlacklistTitle.Text = "Blacklist Items";

            TextBoxBlacklist = new MonochromeTextArea();
            TextBoxBlacklist.BackColor = Theme.CardBack;
            TextBoxBlacklist.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 0);
            TextBoxBlacklist.ForeColor = Theme.TextPrimary;
            TextBoxBlacklist.Location = new Point(18, 158);
            TextBoxBlacklist.Name = "TextBoxBlacklist";
            TextBoxBlacklist.Size = new Size(336, 96);
            TextBoxBlacklist.TabIndex = 5;
            TextBoxBlacklist.TextChanged += BlacklistBox_TextChanged;

            LabelWhitelistTitle = new Label();
            LabelWhitelistTitle.AutoSize = true;
            LabelWhitelistTitle.BackColor = Color.Transparent;
            LabelWhitelistTitle.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelWhitelistTitle.ForeColor = Theme.TextPrimary;
            LabelWhitelistTitle.Location = new Point(18, 266);
            LabelWhitelistTitle.Name = "LabelWhitelistTitle";
            LabelWhitelistTitle.Text = "Whitelist Items";

            TextBoxWhitelist = new MonochromeTextArea();
            TextBoxWhitelist.BackColor = Theme.CardBack;
            TextBoxWhitelist.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 0);
            TextBoxWhitelist.ForeColor = Theme.TextPrimary;
            TextBoxWhitelist.Location = new Point(18, 292);
            TextBoxWhitelist.Name = "TextBoxWhitelist";
            TextBoxWhitelist.Size = new Size(336, 66);
            TextBoxWhitelist.TabIndex = 6;
            TextBoxWhitelist.TextChanged += ListsDraft_Changed;

            LabelFuzzyTitle = new Label();
            LabelFuzzyTitle.AutoSize = true;
            LabelFuzzyTitle.BackColor = Color.Transparent;
            LabelFuzzyTitle.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelFuzzyTitle.ForeColor = Theme.TextPrimary;
            LabelFuzzyTitle.Location = new Point(18, 368);
            LabelFuzzyTitle.Name = "LabelFuzzyTitle";
            LabelFuzzyTitle.Text = "Fuzzy Whitelist (pattern=item)";

            TextBoxFuzzyWhitelist = new MonochromeTextArea();
            TextBoxFuzzyWhitelist.BackColor = Theme.CardBack;
            TextBoxFuzzyWhitelist.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 0);
            TextBoxFuzzyWhitelist.ForeColor = Theme.TextPrimary;
            TextBoxFuzzyWhitelist.Location = new Point(18, 394);
            TextBoxFuzzyWhitelist.Name = "TextBoxFuzzyWhitelist";
            TextBoxFuzzyWhitelist.Size = new Size(336, 64);
            TextBoxFuzzyWhitelist.TabIndex = 7;
            TextBoxFuzzyWhitelist.TextChanged += ListsDraft_Changed;

            BtnSaveLists = new PillButton();
            BtnSaveLists.Kind = PillButtonKind.Dark;
            BtnSaveLists.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnSaveLists.Location = new Point(18, 472);
            BtnSaveLists.Name = "BtnSaveLists";
            BtnSaveLists.Size = new Size(336, 42);
            BtnSaveLists.TabIndex = 8;
            BtnSaveLists.Text = "Save Lists";
            BtnSaveLists.Click += BtnSaveLists_Click;

            LabelListsStatus = new Label();
            LabelListsStatus.AutoSize = false;
            LabelListsStatus.BackColor = Color.Transparent;
            LabelListsStatus.Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelListsStatus.ForeColor = Theme.TextSecondary;
            LabelListsStatus.Location = new Point(18, 522);
            LabelListsStatus.Name = "LabelListsStatus";
            LabelListsStatus.Size = new Size(336, 32);
            LabelListsStatus.Text = "One item per line · saved to config.ini and applied within about 1 second";

            var pickupBlackSeparator = new Panel {
                Name = "PickupBlackSeparator",
                BackColor = Theme.Divider,
                Location = new Point(16, 560),
                Size = new Size(340, 1)
            };

            LabelTempBlacklistTitle = new Label();
            LabelTempBlacklistTitle.AutoSize = true;
            LabelTempBlacklistTitle.BackColor = Color.Transparent;
            LabelTempBlacklistTitle.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelTempBlacklistTitle.ForeColor = Theme.TextPrimary;
            LabelTempBlacklistTitle.Location = new Point(18, 574);
            LabelTempBlacklistTitle.Name = "LabelTempBlacklistTitle";
            LabelTempBlacklistTitle.Text = "Temporary Blacklist";

            LabelTempBlacklistHint = new Label();
            LabelTempBlacklistHint.AutoSize = false;
            LabelTempBlacklistHint.BackColor = Color.Transparent;
            LabelTempBlacklistHint.Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelTempBlacklistHint.ForeColor = Theme.TextSecondary;
            LabelTempBlacklistHint.Location = new Point(18, 596);
            LabelTempBlacklistHint.Name = "LabelTempBlacklistHint";
            LabelTempBlacklistHint.Size = new Size(336, 46);
            LabelTempBlacklistHint.Text = "Items the plugin could not pick up are temporarily written to Autopickup.black.";

            BtnClearTempBlacklist = new PillButton();
            BtnClearTempBlacklist.Kind = PillButtonKind.Ghost;
            BtnClearTempBlacklist.Cursor = Cursors.Hand;
            BtnClearTempBlacklist.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnClearTempBlacklist.Location = new Point(18, 648);
            BtnClearTempBlacklist.Name = "BtnClearTempBlacklist";
            BtnClearTempBlacklist.Size = new Size(336, 38);
            BtnClearTempBlacklist.TabIndex = 9;
            BtnClearTempBlacklist.Text = "Clear Temporary Blacklist";
            BtnClearTempBlacklist.Click += BtnClearTempBlacklist_Click;

            LabelTempBlacklistStatus = new Label();
            LabelTempBlacklistStatus.AutoSize = false;
            LabelTempBlacklistStatus.BackColor = Color.Transparent;
            LabelTempBlacklistStatus.Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelTempBlacklistStatus.ForeColor = Theme.TextSecondary;
            LabelTempBlacklistStatus.Location = new Point(18, 694);
            LabelTempBlacklistStatus.Name = "LabelTempBlacklistStatus";
            LabelTempBlacklistStatus.Size = new Size(336, 24);
            LabelTempBlacklistStatus.Text = "0 item(s)";

            CardPickupLists.Controls.Add(LabelTempBlacklistStatus);
            CardPickupLists.Controls.Add(BtnClearTempBlacklist);
            CardPickupLists.Controls.Add(LabelTempBlacklistHint);
            CardPickupLists.Controls.Add(LabelTempBlacklistTitle);
            CardPickupLists.Controls.Add(pickupBlackSeparator);
            CardPickupLists.Controls.Add(LabelListsStatus);
            CardPickupLists.Controls.Add(BtnSaveLists);
            CardPickupLists.Controls.Add(TextBoxFuzzyWhitelist);
            CardPickupLists.Controls.Add(LabelFuzzyTitle);
            CardPickupLists.Controls.Add(TextBoxWhitelist);
            CardPickupLists.Controls.Add(LabelWhitelistTitle);
            CardPickupLists.Controls.Add(TextBoxBlacklist);
            CardPickupLists.Controls.Add(LabelBlacklistTitle);
            CardPickupLists.Controls.Add(BtnPreset3);
            CardPickupLists.Controls.Add(BtnPreset2);
            CardPickupLists.Controls.Add(BtnPreset1);
            CardPickupLists.Controls.Add(LabelRowPreset);
            CardPickupLists.Controls.Add(pickupListsSeparator);
            CardPickupLists.Controls.Add(LabelWhitelistModeHint);
            CardPickupLists.Controls.Add(ToggleWhitelistMode);
            CardPickupLists.Controls.Add(LabelRowWhitelistMode);

            PagePickupScroll.Controls.Add(CardPickupLists);
            PagePickupScroll.Controls.Add(LabelPickupListsTitle);
            PagePickupScroll.Controls.Add(CardPickup);
            PagePickupScroll.Controls.Add(LabelPickupTitle);
            PickupPage.Controls.Add(PagePickupScroll);

            // ------------------------------------------------------------ page 4 · options
            LabelOptionsTitle = new Label();
            LabelOptionsTitle.AutoSize = true;
            LabelOptionsTitle.BackColor = Color.Transparent;
            LabelOptionsTitle.Font = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelOptionsTitle.ForeColor = Theme.TextPrimary;
            LabelOptionsTitle.Location = new Point(28, 10);
            LabelOptionsTitle.Name = "LabelOptionsTitle";
            LabelOptionsTitle.Text = "Launch Options";

            PageOptionsScroll = new Panel();
            PageOptionsScroll.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            PageOptionsScroll.AutoScroll = true;
            PageOptionsScroll.BackColor = Theme.WindowBack;
            PageOptionsScroll.Location = new Point(0, 42);
            PageOptionsScroll.Name = "PageOptionsScroll";
            PageOptionsScroll.Size = new Size(420, 486);

            // display card
            OptCardDisplay = new CardPanel();
            OptCardDisplay.Location = new Point(24, 4);
            OptCardDisplay.Name = "OptCardDisplay";
            OptCardDisplay.Size = new Size(364, 258);

            LabelRowBorderless = new Label();
            ToggleBorderless = new ToggleSwitch();
            AddToggleRow(OptCardDisplay, LabelRowBorderless, ToggleBorderless, 0, "Borderless Window");
            LabelRowBorderless.Name = "LabelRowBorderless";
            ToggleBorderless.Name = "ToggleBorderless";

            LabelRowFullscreen = new Label();
            ToggleFullscreen = new ToggleSwitch();
            AddToggleRow(OptCardDisplay, LabelRowFullscreen, ToggleFullscreen, 1, "Fullscreen");
            LabelRowFullscreen.Name = "LabelRowFullscreen";
            ToggleFullscreen.Name = "ToggleFullscreen";

            LabelRowExclusive = new Label();
            ToggleExclusive = new ToggleSwitch();
            AddToggleRow(OptCardDisplay, LabelRowExclusive, ToggleExclusive, 2, "Exclusive Fullscreen");
            LabelRowExclusive.Name = "LabelRowExclusive";
            ToggleExclusive.Name = "ToggleExclusive";

            LabelRowCustomRes = new Label();
            ToggleCustomRes = new ToggleSwitch();
            AddToggleRow(OptCardDisplay, LabelRowCustomRes, ToggleCustomRes, 3, "Custom Resolution");
            LabelRowCustomRes.Name = "LabelRowCustomRes";
            ToggleCustomRes.Name = "ToggleCustomRes";

            // row 4: resolution x × y (owner-drawn monochrome steppers)
            var resRowTop = 8 + 4 * 40;
            LabelRowResolution = MakeRowLabel("LabelRowResolution", "Resolution", 18, resRowTop + 12);
            OptCardDisplay.Controls.Add(LabelRowResolution);
            InputResX = new NumberStepper();
            InputResX.Font = new Font("Segoe UI", 9.75F, FontStyle.Regular, GraphicsUnit.Point, 0);
            InputResX.Location = new Point(150, resRowTop + 4);
            InputResX.Maximum = new decimal(new int[] { 7680, 0, 0, 0 });
            InputResX.Minimum = new decimal(new int[] { 200, 0, 0, 0 });
            InputResX.Name = "InputResX";
            InputResX.Size = new Size(86, 32);
            InputResX.TabIndex = 5;
            InputResX.Value = new decimal(new int[] { 1920, 0, 0, 0 });
            LabelX = new Label();
            LabelX.AutoSize = true;
            LabelX.BackColor = Color.Transparent;
            LabelX.ForeColor = Theme.TextSecondary;
            LabelX.Location = new Point(240, resRowTop + 11);
            LabelX.Name = "LabelX";
            LabelX.Text = "×";
            InputResY = new NumberStepper();
            InputResY.Font = new Font("Segoe UI", 9.75F, FontStyle.Regular, GraphicsUnit.Point, 0);
            InputResY.Location = new Point(252, resRowTop + 4);
            InputResY.Maximum = new decimal(new int[] { 4320, 0, 0, 0 });
            InputResY.Minimum = new decimal(new int[] { 200, 0, 0, 0 });
            InputResY.Name = "InputResY";
            InputResY.Size = new Size(86, 32);
            InputResY.TabIndex = 7;
            InputResY.Value = new decimal(new int[] { 1080, 0, 0, 0 });
            OptCardDisplay.Controls.Add(InputResX);
            OptCardDisplay.Controls.Add(LabelX);
            OptCardDisplay.Controls.Add(InputResY);

            // row 5: monitor
            var monitorRowTop = 8 + 5 * 40;
            LabelRowMonitor = MakeRowLabel("LabelRowMonitor", "Monitor", 18, monitorRowTop + 12);
            OptCardDisplay.Controls.Add(LabelRowMonitor);
            InputMonitorNum = new NumberStepper();
            InputMonitorNum.Font = new Font("Segoe UI", 9.75F, FontStyle.Regular, GraphicsUnit.Point, 0);
            InputMonitorNum.Location = new Point(252, monitorRowTop + 4);
            InputMonitorNum.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            InputMonitorNum.Maximum = new decimal(new int[] { 99, 0, 0, 0 });
            InputMonitorNum.Name = "InputMonitorNum";
            InputMonitorNum.Size = new Size(86, 32);
            InputMonitorNum.TabIndex = 9;
            InputMonitorNum.Value = new decimal(new int[] { 1, 0, 0, 0 });
            OptCardDisplay.Controls.Add(InputMonitorNum);
            AddSeparators(OptCardDisplay, 6, 40, 8, 16, 332);

            // performance card
            OptCardPerf = new CardPanel();
            OptCardPerf.Location = new Point(24, 268);
            OptCardPerf.Name = "OptCardPerf";
            OptCardPerf.Size = new Size(364, 136);

            LabelRowPriority = MakeRowLabel("LabelRowPriority", "Game Process Priority", 18, 8 + 12);
            ComboPriority = new ComboBox();
            ComboPriority.DropDownStyle = ComboBoxStyle.DropDownList;
            ComboPriority.FlatStyle = FlatStyle.Flat;
            ComboPriority.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 0);
            ComboPriority.ForeColor = Theme.TextPrimary;
            ComboPriority.BackColor = Theme.CardBack;
            ComboPriority.Items.AddRange(new object[] { "Realtime", "High", "Above Normal", "Normal", "Below Normal", "Low" });
            ComboPriority.Location = new Point(196, 8 + 2);
            ComboPriority.Name = "ComboPriority";
            ComboPriority.Size = new Size(150, 26);
            ComboPriority.TabIndex = 1;
            ComboPriority.SelectedIndex = 3;

            LabelRowStartMinimized = new Label();
            ToggleStartMinimized = new ToggleSwitch();
            AddToggleRow(OptCardPerf, LabelRowStartMinimized, ToggleStartMinimized, 1, "Start Minimized");
            LabelRowStartMinimized.Name = "LabelRowStartMinimized";
            ToggleStartMinimized.Name = "ToggleStartMinimized";

            LabelRowSuspendLoad = new Label();
            ToggleSuspendLoad = new ToggleSwitch();
            AddToggleRow(OptCardPerf, LabelRowSuspendLoad, ToggleSuspendLoad, 2, "Suspend Load");
            LabelRowSuspendLoad.Name = "LabelRowSuspendLoad";
            ToggleSuspendLoad.Name = "ToggleSuspendLoad";
            AddSeparators(OptCardPerf, 3, 40, 8, 16, 332);

            OptCardPerf.Controls.Add(LabelRowPriority);
            OptCardPerf.Controls.Add(ComboPriority);

            // in-game tweaks card (formerly FocalorsLauncher plugin features)
            OptCardGame = new CardPanel();
            OptCardGame.Location = new Point(24, 416);
            OptCardGame.Name = "OptCardGame";
            OptCardGame.Size = new Size(364, 356);

            LabelRowPreventPopup = new Label();
            TogglePreventPopup = new ToggleSwitch();
            AddToggleRow(OptCardGame, LabelRowPreventPopup, TogglePreventPopup, 0, "Prevent FPS Detection Popup");
            LabelRowPreventPopup.Name = "LabelRowPreventPopup";
            TogglePreventPopup.Name = "TogglePreventPopup";

            LabelRowDisableVSync = new Label();
            ToggleDisableVSync = new ToggleSwitch();
            AddToggleRow(OptCardGame, LabelRowDisableVSync, ToggleDisableVSync, 1, "Disable VSync");
            LabelRowDisableVSync.Name = "LabelRowDisableVSync";
            ToggleDisableVSync.Name = "ToggleDisableVSync";

            LabelRowRenderScale = new Label();
            ToggleRenderScale = new ToggleSwitch();
            AddToggleRow(OptCardGame, LabelRowRenderScale, ToggleRenderScale, 2, "Render Scale");
            LabelRowRenderScale.Name = "LabelRowRenderScale";
            ToggleRenderScale.Name = "ToggleRenderScale";

            LabelRowRenderScaleValue = MakeRowLabel("LabelRowRenderScaleValue", "Render Scale (%)", 18, 8 + 3 * 40 + 12);
            OptCardGame.Controls.Add(LabelRowRenderScaleValue);
            InputRenderScale = new NumberStepper();
            InputRenderScale.Font = new Font("Segoe UI", 9.75F, FontStyle.Regular, GraphicsUnit.Point, 0);
            InputRenderScale.Location = new Point(252, 8 + 3 * 40 + 4);
            InputRenderScale.Minimum = new decimal(new int[] { 10, 0, 0, 0 });
            InputRenderScale.Maximum = new decimal(new int[] { 300, 0, 0, 0 });
            InputRenderScale.Name = "InputRenderScale";
            InputRenderScale.Size = new Size(86, 32);
            InputRenderScale.TabIndex = 4;
            InputRenderScale.Value = new decimal(new int[] { 100, 0, 0, 0 });
            OptCardGame.Controls.Add(InputRenderScale);

            LabelRowFov = new Label();
            ToggleFov = new ToggleSwitch();
            AddToggleRow(OptCardGame, LabelRowFov, ToggleFov, 4, "FOV / Wide Angle Override");
            LabelRowFov.Name = "LabelRowFov";
            ToggleFov.Name = "ToggleFov";

            LabelRowFovValue = MakeRowLabel("LabelRowFovValue", "FOV Value (degrees)", 18, 8 + 5 * 40 + 12);
            OptCardGame.Controls.Add(LabelRowFovValue);
            InputFov = new NumberStepper();
            InputFov.Font = new Font("Segoe UI", 9.75F, FontStyle.Regular, GraphicsUnit.Point, 0);
            InputFov.Location = new Point(252, 8 + 5 * 40 + 4);
            InputFov.Minimum = new decimal(new int[] { 20, 0, 0, 0 });
            InputFov.Maximum = new decimal(new int[] { 120, 0, 0, 0 });
            InputFov.Name = "InputFov";
            InputFov.Size = new Size(86, 32);
            InputFov.TabIndex = 7;
            InputFov.Value = new decimal(new int[] { 45, 0, 0, 0 });
            OptCardGame.Controls.Add(InputFov);

            LabelRowCustomTitle = new Label();
            ToggleCustomTitle = new ToggleSwitch();
            AddToggleRow(OptCardGame, LabelRowCustomTitle, ToggleCustomTitle, 6, "Custom Window Title");
            LabelRowCustomTitle.Name = "LabelRowCustomTitle";
            ToggleCustomTitle.Name = "ToggleCustomTitle";

            LabelRowCustomTitleText = MakeRowLabel("LabelRowCustomTitleText", "Window Title Text", 18, 8 + 7 * 40 + 8);
            OptCardGame.Controls.Add(LabelRowCustomTitleText);
            InputCustomTitle = new MonochromeTextBox();
            InputCustomTitle.Font = new Font("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point, 0);
            InputCustomTitle.Location = new Point(18, 8 + 7 * 40 + 28);
            InputCustomTitle.MaxLength = 96;
            InputCustomTitle.Name = "InputCustomTitle";
            InputCustomTitle.Size = new Size(328, 28);
            InputCustomTitle.TabIndex = 10;
            InputCustomTitle.Text = "AetherPilot";
            OptCardGame.Controls.Add(InputCustomTitle);

            // dll card
            OptCardDll = new CardPanel();
            OptCardDll.Location = new Point(24, 794);
            OptCardDll.Name = "OptCardDll";
            OptCardDll.Size = new Size(364, 236);

            LabelDllOrder = new Label();
            LabelDllOrder.AutoSize = false;
            LabelDllOrder.BackColor = Color.Transparent;
            LabelDllOrder.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelDllOrder.ForeColor = Theme.TextSecondary;
            LabelDllOrder.Location = new Point(16, 12);
            LabelDllOrder.Name = "LabelDllOrder";
            LabelDllOrder.Size = new Size(332, 32);
            LabelDllOrder.Text = "DLLs will be injected in the order of this list";

            ListBoxDlls = new ListBox();
            ListBoxDlls.BorderStyle = BorderStyle.FixedSingle;
            ListBoxDlls.Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 0);
            ListBoxDlls.ForeColor = Theme.TextPrimary;
            ListBoxDlls.BackColor = Theme.CardBack;
            ListBoxDlls.IntegralHeight = false;
            ListBoxDlls.Location = new Point(16, 50);
            ListBoxDlls.Name = "ListBoxDlls";
            ListBoxDlls.Size = new Size(200, 158);
            ListBoxDlls.TabIndex = 1;
            ListBoxDlls.Format += ListBoxDlls_Format;
            ListBoxDlls.MouseMove += ListBoxDlls_MouseMove;

            BtnAddDll = new PillButton();
            BtnAddDll.Kind = PillButtonKind.Ghost;
            BtnAddDll.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnAddDll.Location = new Point(228, 50);
            BtnAddDll.Name = "BtnAddDll";
            BtnAddDll.Size = new Size(120, 38);
            BtnAddDll.TabIndex = 2;
            BtnAddDll.Text = "Add";
            BtnAddDll.Click += BtnAddDll_Click;

            BtnRemoveDll = new PillButton();
            BtnRemoveDll.Kind = PillButtonKind.Ghost;
            BtnRemoveDll.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnRemoveDll.Location = new Point(228, 96);
            BtnRemoveDll.Name = "BtnRemoveDll";
            BtnRemoveDll.Size = new Size(120, 38);
            BtnRemoveDll.TabIndex = 3;
            BtnRemoveDll.Text = "Remove";
            BtnRemoveDll.Click += BtnRemoveDll_Click;

            OptCardDll.Controls.Add(BtnRemoveDll);
            OptCardDll.Controls.Add(BtnAddDll);
            OptCardDll.Controls.Add(ListBoxDlls);
            OptCardDll.Controls.Add(LabelDllOrder);

            PageOptionsScroll.Controls.Add(OptCardDll);
            PageOptionsScroll.Controls.Add(OptCardGame);
            PageOptionsScroll.Controls.Add(OptCardPerf);
            PageOptionsScroll.Controls.Add(OptCardDisplay);

            OptionsPage.Controls.Add(PageOptionsScroll);
            OptionsPage.Controls.Add(LabelOptionsTitle);

            // ------------------------------------------------------------ page 5 · more
            PageMoreScroll = new Panel();
            PageMoreScroll.AutoScroll = true;
            PageMoreScroll.BackColor = Theme.WindowBack;
            PageMoreScroll.Dock = DockStyle.Fill;
            PageMoreScroll.Name = "PageMoreScroll";

            LabelMoreApp = new Label();
            LabelMoreApp.AutoSize = true;
            LabelMoreApp.BackColor = Color.Transparent;
            LabelMoreApp.Font = new Font("Segoe UI", 18F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelMoreApp.ForeColor = Theme.TextPrimary;
            LabelMoreApp.Location = new Point(28, 6);
            LabelMoreApp.Name = "LabelMoreApp";
            LabelMoreApp.Text = "AetherPilot";

            LabelMoreTagline = new Label();
            LabelMoreTagline.AutoSize = true;
            LabelMoreTagline.BackColor = Color.Transparent;
            LabelMoreTagline.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelMoreTagline.ForeColor = Theme.TextSecondary;
            LabelMoreTagline.Location = new Point(30, 42);
            LabelMoreTagline.Name = "LabelMoreTagline";
            LabelMoreTagline.Text = "FPS unlock · Auto pickup";

            CardPath = new CardPanel();
            CardPath.Location = new Point(24, 72);
            CardPath.Name = "CardPath";
            CardPath.Size = new Size(372, 112);

            LabelPathTitle = new Label();
            LabelPathTitle.AutoSize = true;
            LabelPathTitle.BackColor = Color.Transparent;
            LabelPathTitle.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelPathTitle.ForeColor = Theme.TextSecondary;
            LabelPathTitle.Location = new Point(18, 12);
            LabelPathTitle.Name = "LabelPathTitle";
            LabelPathTitle.Text = "Game path";

            LabelPathValue = new Label();
            LabelPathValue.AutoSize = false;
            LabelPathValue.AutoEllipsis = true;
            LabelPathValue.BackColor = Color.Transparent;
            LabelPathValue.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelPathValue.ForeColor = Theme.TextPrimary;
            LabelPathValue.Location = new Point(18, 34);
            LabelPathValue.Name = "LabelPathValue";
            LabelPathValue.Size = new Size(336, 22);
            LabelPathValue.Text = "—";

            BtnSetup = new PillButton();
            BtnSetup.Kind = PillButtonKind.Ghost;
            BtnSetup.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnSetup.Location = new Point(18, 64);
            BtnSetup.Name = "BtnSetup";
            BtnSetup.Size = new Size(140, 34);
            BtnSetup.TabIndex = 2;
            BtnSetup.Text = "Change path";
            BtnSetup.Click += BtnSetup_Click;

            CardPath.Controls.Add(BtnSetup);
            CardPath.Controls.Add(LabelPathValue);
            CardPath.Controls.Add(LabelPathTitle);

            CardMore = new CardPanel();
            CardMore.Location = new Point(24, 200);
            CardMore.Name = "CardMore";
            CardMore.Size = new Size(372, 188);

            BtnAbout = new PillButton();
            BtnAbout.Kind = PillButtonKind.Ghost;
            BtnAbout.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnAbout.Location = new Point(16, 14);
            BtnAbout.Name = "BtnAbout";
            BtnAbout.Size = new Size(340, 44);
            BtnAbout.TabIndex = 0;
            BtnAbout.Text = "About AetherPilot";
            BtnAbout.Click += BtnAbout_Click;

            BtnRepo = new PillButton();
            BtnRepo.Kind = PillButtonKind.Ghost;
            BtnRepo.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnRepo.Location = new Point(16, 68);
            BtnRepo.Name = "BtnRepo";
            BtnRepo.Size = new Size(340, 44);
            BtnRepo.TabIndex = 1;
            BtnRepo.Text = "GitHub Repository";
            BtnRepo.Click += BtnRepo_Click;

            BtnExit = new PillButton();
            BtnExit.Kind = PillButtonKind.Dark;
            BtnExit.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnExit.Location = new Point(16, 122);
            BtnExit.Name = "BtnExit";
            BtnExit.Size = new Size(340, 44);
            BtnExit.TabIndex = 2;
            BtnExit.Text = "Exit";
            BtnExit.Click += BtnExit_Click;

            CardMore.Controls.Add(BtnExit);
            CardMore.Controls.Add(BtnRepo);
            CardMore.Controls.Add(BtnAbout);

            LabelMoreTip = new Label();
            LabelMoreTip.AutoSize = false;
            LabelMoreTip.BackColor = Color.Transparent;
            LabelMoreTip.Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelMoreTip.ForeColor = Theme.TextSecondary;
            LabelMoreTip.Location = new Point(24, 488);
            LabelMoreTip.Name = "LabelMoreTip";
            LabelMoreTip.Size = new Size(372, 18);
            LabelMoreTip.Text = "AetherPilot · Open Source";
            LabelMoreTip.TextAlign = ContentAlignment.MiddleCenter;

            PageMoreScroll.Controls.Add(LabelMoreTip);
            PageMoreScroll.Controls.Add(CardMore);
            PageMoreScroll.Controls.Add(CardPath);
            PageMoreScroll.Controls.Add(LabelMoreTagline);
            PageMoreScroll.Controls.Add(LabelMoreApp);
            MorePage.Controls.Add(PageMoreScroll);

            PageHost.Controls.Add(HomePage);
            PageHost.Controls.Add(PickupPage);
            PageHost.Controls.Add(OptionsPage);
            PageHost.Controls.Add(MorePage);

            // ------------------------------------------------------------ bottom navigation
            NavBar = new PillNavBar();
            NavBar.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            NavBar.Location = new Point(0, 600);
            NavBar.Name = "NavBar";
            NavBar.Size = new Size(420, 92);
            NavBar.TabIndex = 20;
            NavBar.SelectedIndexChanged += NavBar_SelectedIndexChanged;

            // ------------------------------------------------------------ tray
            ToolTipMain = new ToolTip(components);
            ToolTipMain.AutoPopDelay = 6000;
            ToolTipMain.InitialDelay = 450;
            ToolTipMain.ReshowDelay = 300;
            ToolTipMain.SetToolTip(CBAutoStart, "This will take effect on subsequent launch");
            ToolTipMain.SetToolTip(ToggleSuspendLoad, "Starts the game suspended so DLLs load before it runs; uncheck if the game crashes");
            ToolTipMain.SetToolTip(TogglePickupPage, "Loads the built-in Autopickup plugin into the game when launching it");
            ToolTipMain.SetToolTip(LabelRowBetterGi, "Launches BetterGI 3 seconds after the game starts and closes it when the game exits");

            NotifyIconMain = new NotifyIcon(components);
            NotifyIconMain.BalloonTipIcon = ToolTipIcon.Info;
            NotifyIconMain.BalloonTipText = "Minimized to tray";
            NotifyIconMain.BalloonTipTitle = "AetherPilot";
            NotifyIconMain.Icon = (Icon)resources.GetObject("NotifyIconMain.Icon");
            NotifyIconMain.Text = "AetherPilot";
            NotifyIconMain.Visible = true;
            NotifyIconMain.DoubleClick += NotifyIconMain_DoubleClick;

            ContextNotify = new ContextMenuStrip(components);
            ExitMenuItem = new ToolStripMenuItem();
            StartGameMenuItem = new ToolStripMenuItem();
            StartGameMenuItem.Name = "StartGameMenuItem";
            StartGameMenuItem.Size = new Size(180, 22);
            StartGameMenuItem.Text = "Start Game";
            StartGameMenuItem.Click += StartGameMenuItem_Click;
            ExitMenuItem.Name = "ExitMenuItem";
            ExitMenuItem.Size = new Size(180, 22);
            ExitMenuItem.Text = "Exit";
            ExitMenuItem.Click += ExitMenuItem_Click;
            ContextNotify.Items.AddRange(new ToolStripItem[] { StartGameMenuItem, ExitMenuItem });
            ContextNotify.Name = "ContextNotify";
            ContextNotify.Size = new Size(181, 70);
            NotifyIconMain.ContextMenuStrip = ContextNotify;

            DllAddDialog = new OpenFileDialog();
            DllAddDialog.Filter = "DLL (*.dll)|*.dll|All files (*.*)|*.*";
            DllAddDialog.Multiselect = true;
            DllAddDialog.RestoreDirectory = true;

            // ------------------------------------------------------------ form
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Theme.WindowBack;
            ClientSize = new Size(420, 704);
            Controls.Add(NavBar);
            Controls.Add(PageHost);
            Controls.Add(LabelBrandSub);
            Controls.Add(LabelBrand);
            FormBorderStyle = FormBorderStyle.Sizable;
            Icon = (Icon)resources.GetObject("$this.Icon");
            MaximizeBox = true;
            MinimumSize = new Size(400, 620);
            Name = "MainForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "AetherPilot";
            FormClosing += MainForm_FormClosing;
            Load += MainForm_Load;
            Resize += MainForm_Resize;

            ContextNotify.ResumeLayout(false);
        }

        private static Label MakeRowLabel(string name, string text, int x, int y)
        {
            return new Label {
                Name = name,
                Text = text,
                AutoSize = true,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point, 0),
                ForeColor = Theme.TextPrimary,
                Location = new Point(x, y)
            };
        }

        private static void AddToggleRow(CardPanel card, Label label, ToggleSwitch toggle, int row, string text)
        {
            var top = 8 + row * 40;
            label.AutoSize = true;
            label.BackColor = Color.Transparent;
            label.Font = new Font("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point, 0);
            label.ForeColor = Theme.TextPrimary;
            label.Location = new Point(18, top + 12);
            // Name is assigned by the caller (or stays empty); field names are used by Localizer
            label.Text = text;

            toggle.Location = new Point(card.Width - 18 - toggle.Width, top + 8);
            // Name is assigned by the caller so Controls.Find / accessibility can see it
            toggle.Size = new Size(46, 24);
            toggle.TabIndex = row + 1;

            card.Controls.Add(label);
            card.Controls.Add(toggle);
        }

        private static void AddSeparators(CardPanel card, int count, int rowHeight, int firstRowTop, int x, int width)
        {
            for (var i = 1; i < count; i++) {
                var separator = new Panel {
                    Name = "RowSeparator" + i,
                    BackColor = Theme.Divider,
                    Location = new Point(x, firstRowTop + i * rowHeight),
                    Size = new Size(width, 1)
                };
                card.Controls.Add(separator);
                separator.BringToFront();
            }
        }

        #endregion

        private Label LabelBrand;
        private Label LabelBrandSub;
        private Panel PageHost;
        private Panel HomePage;
        private Panel PageHomeScroll;
        private Panel PickupPage;
        private Panel OptionsPage;
        private Panel MorePage;
        private Panel PageMoreScroll;
        private PillNavBar NavBar;

        private Label LabelFpsTarget;
        private CardPanel CardFps;
        private BigNumberInput InputFPS;
        private Label LabelUnit;
        private ElasticSlider SliderFPS;
        private CardPanel CardStatus;
        private Label LabelStatusTitle;
        private Label LabelHomeStatus;
        private PillButton BtnStartGame;
        private Label LabelHomeTip;

        private Label LabelSwitches;
        private CardPanel CardToggles;
        private Label LabelRowFpsUnlock;
        private ToggleSwitch ToggleFpsUnlock;
        private Label LabelRowAutoPickup;
        private ToggleSwitch ToggleAutoPickup;
        private Label LabelRowHdr;
        private ToggleSwitch ToggleHdr;
        private Label LabelRowPowerSave;
        private ToggleSwitch TogglePowerSave;
        private Label LabelRowMobileUi;
        private ToggleSwitch ToggleMobileUI;
        private Label LabelRowAutoClose;
        private ToggleSwitch ToggleAutoClose;
        private Label CBAutoStart;
        private ToggleSwitch ToggleAutoStart;
        private Label LabelRowBetterGi;
        private ToggleSwitch ToggleBetterGiLink;
        private Label LabelSwitchesHint;

        private Label LabelPickupTitle;
        private Panel PagePickupScroll;
        private CardPanel CardPickup;
        private Label LabelPickupEnable;
        private ToggleSwitch TogglePickupPage;
        private Label LabelPickupNote2;
        private PillButton BtnOpenPickupConfig;

        private Label LabelPickupListsTitle;
        private CardPanel CardPickupLists;
        private Label LabelRowWhitelistMode;
        private ToggleSwitch ToggleWhitelistMode;
        private Label LabelWhitelistModeHint;
        private Label LabelRowPreset;
        private PillButton BtnPreset1;
        private PillButton BtnPreset2;
        private PillButton BtnPreset3;
        private Label LabelBlacklistTitle;
        private MonochromeTextArea TextBoxBlacklist;
        private Label LabelWhitelistTitle;
        private MonochromeTextArea TextBoxWhitelist;
        private Label LabelFuzzyTitle;
        private MonochromeTextArea TextBoxFuzzyWhitelist;
        private PillButton BtnSaveLists;
        private Label LabelListsStatus;
        private Label LabelTempBlacklistTitle;
        private Label LabelTempBlacklistHint;
        private PillButton BtnClearTempBlacklist;
        private Label LabelTempBlacklistStatus;

        private Label LabelOptionsTitle;
        private Panel PageOptionsScroll;
        private CardPanel OptCardDisplay;
        private Label LabelRowBorderless;
        private ToggleSwitch ToggleBorderless;
        private Label LabelRowFullscreen;
        private ToggleSwitch ToggleFullscreen;
        private Label LabelRowExclusive;
        private ToggleSwitch ToggleExclusive;
        private Label LabelRowCustomRes;
        private ToggleSwitch ToggleCustomRes;
        private Label LabelRowResolution;
        private NumberStepper InputResX;
        private Label LabelX;
        private NumberStepper InputResY;
        private Label LabelRowMonitor;
        private NumberStepper InputMonitorNum;
        private CardPanel OptCardPerf;
        private Label LabelRowPriority;
        private ComboBox ComboPriority;
        private Label LabelRowStartMinimized;
        private ToggleSwitch ToggleStartMinimized;
        private Label LabelRowSuspendLoad;
        private ToggleSwitch ToggleSuspendLoad;
        private CardPanel OptCardGame;
        private Label LabelRowPreventPopup;
        private ToggleSwitch TogglePreventPopup;
        private Label LabelRowDisableVSync;
        private ToggleSwitch ToggleDisableVSync;
        private Label LabelRowRenderScale;
        private ToggleSwitch ToggleRenderScale;
        private Label LabelRowRenderScaleValue;
        private NumberStepper InputRenderScale;
        private Label LabelRowFov;
        private ToggleSwitch ToggleFov;
        private Label LabelRowFovValue;
        private NumberStepper InputFov;
        private Label LabelRowCustomTitle;
        private ToggleSwitch ToggleCustomTitle;
        private Label LabelRowCustomTitleText;
        private MonochromeTextBox InputCustomTitle;
        private CardPanel OptCardDll;
        private Label LabelDllOrder;
        private ListBox ListBoxDlls;
        private PillButton BtnAddDll;
        private PillButton BtnRemoveDll;
        private OpenFileDialog DllAddDialog;

        private Label LabelMoreApp;
        private Label LabelMoreTagline;
        private CardPanel CardPath;
        private Label LabelPathTitle;
        private Label LabelPathValue;
        private PillButton BtnSetup;
        private CardPanel CardMore;
        private PillButton BtnAbout;
        private PillButton BtnRepo;
        private PillButton BtnExit;
        private Label LabelMoreTip;

        private ToolTip ToolTipMain;
        private NotifyIcon NotifyIconMain;
        private ContextMenuStrip ContextNotify;
        private ToolStripMenuItem ExitMenuItem;
        private ToolStripMenuItem StartGameMenuItem;
    }
}
