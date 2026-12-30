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
            if (disposing && (components != null))
            {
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
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));
            OptionsMenuStrip = new MenuStrip();
            optionsToolStripMenuItem = new ToolStripMenuItem();
            SettingsMenuItem = new ToolStripMenuItem();
            SetupMenuItem = new ToolStripMenuItem();
            AboutMenuItem = new ToolStripMenuItem();
            CardFps = new CardPanel();
            LabelFpsTarget = new Label();
            InputFPS = new NumericUpDown();
            SliderFPS = new TrackBar();
            LabelSwitches = new Label();
            CardToggles = new CardPanel();
            LabelRowFpsUnlock = new Label();
            ToggleFpsUnlock = new ToggleSwitch();
            LabelRowAutoPickup = new Label();
            ToggleAutoPickup = new ToggleSwitch();
            LabelRowHdr = new Label();
            ToggleHdr = new ToggleSwitch();
            LabelRowPowerSave = new Label();
            TogglePowerSave = new ToggleSwitch();
            LabelRowMobileUi = new Label();
            ToggleMobileUI = new ToggleSwitch();
            LabelRowAutoClose = new Label();
            ToggleAutoClose = new ToggleSwitch();
            CBAutoStart = new Label();
            ToggleAutoStart = new ToggleSwitch();
            BtnStartGame = new Button();
            LabelHint = new Label();
            ToolTipMain = new ToolTip(components);
            NotifyIconMain = new NotifyIcon(components);
            ContextNotify = new ContextMenuStrip(components);
            ExitMenuItem = new ToolStripMenuItem();
            StartGameMenuItem = new ToolStripMenuItem();
            OptionsMenuStrip.SuspendLayout();
            CardFps.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)InputFPS).BeginInit();
            ((System.ComponentModel.ISupportInitialize)SliderFPS).BeginInit();
            CardToggles.SuspendLayout();
            ContextNotify.SuspendLayout();
            SuspendLayout();
            // 
            // OptionsMenuStrip
            // 
            OptionsMenuStrip.Items.AddRange(new ToolStripItem[] { optionsToolStripMenuItem });
            OptionsMenuStrip.Location = new Point(0, 0);
            OptionsMenuStrip.Name = "OptionsMenuStrip";
            OptionsMenuStrip.Size = new Size(348, 24);
            OptionsMenuStrip.TabIndex = 0;
            OptionsMenuStrip.Text = "menuStrip1";
            // 
            // optionsToolStripMenuItem
            // 
            optionsToolStripMenuItem.DropDownItems.AddRange(new ToolStripItem[] { SettingsMenuItem, SetupMenuItem, AboutMenuItem });
            optionsToolStripMenuItem.Name = "optionsToolStripMenuItem";
            optionsToolStripMenuItem.Size = new Size(61, 20);
            optionsToolStripMenuItem.Text = "Options";
            // 
            // SettingsMenuItem
            // 
            SettingsMenuItem.Name = "SettingsMenuItem";
            SettingsMenuItem.Size = new Size(116, 22);
            SettingsMenuItem.Text = "Settings";
            SettingsMenuItem.Click += SettingsMenuItem_Click;
            // 
            // SetupMenuItem
            // 
            SetupMenuItem.Name = "SetupMenuItem";
            SetupMenuItem.Size = new Size(116, 22);
            SetupMenuItem.Text = "Setup";
            SetupMenuItem.Click += SetupMenuItem_Click;
            // 
            // AboutMenuItem
            // 
            AboutMenuItem.Name = "AboutMenuItem";
            AboutMenuItem.Size = new Size(116, 22);
            AboutMenuItem.Text = "About";
            AboutMenuItem.Click += AboutMenuItem_Click;
            // 
            // CardFps
            // 
            CardFps.Controls.Add(LabelFpsTarget);
            CardFps.Controls.Add(InputFPS);
            CardFps.Controls.Add(SliderFPS);
            CardFps.Location = new Point(14, 32);
            CardFps.Name = "CardFps";
            CardFps.Size = new Size(320, 90);
            CardFps.TabIndex = 1;
            // 
            // LabelFpsTarget
            // 
            LabelFpsTarget.AutoSize = true;
            LabelFpsTarget.BackColor = Color.Transparent;
            LabelFpsTarget.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelFpsTarget.ForeColor = Color.FromArgb(31, 41, 55);
            LabelFpsTarget.Location = new Point(16, 12);
            LabelFpsTarget.Name = "LabelFpsTarget";
            LabelFpsTarget.Size = new Size(73, 15);
            LabelFpsTarget.TabIndex = 0;
            LabelFpsTarget.Text = "Target FPS";
            // 
            // InputFPS
            // 
            InputFPS.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            InputFPS.BorderStyle = BorderStyle.FixedSingle;
            InputFPS.Location = new Point(226, 8);
            InputFPS.Maximum = new decimal(new int[] { 1000, 0, 0, 0 });
            InputFPS.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            InputFPS.Name = "InputFPS";
            InputFPS.Size = new Size(78, 23);
            InputFPS.TabIndex = 1;
            InputFPS.TextAlign = HorizontalAlignment.Right;
            InputFPS.Value = new decimal(new int[] { 120, 0, 0, 0 });
            // 
            // SliderFPS
            // 
            SliderFPS.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            SliderFPS.AutoSize = false;
            SliderFPS.BackColor = Color.White;
            SliderFPS.Location = new Point(10, 38);
            SliderFPS.Maximum = 1000;
            SliderFPS.Minimum = 1;
            SliderFPS.Name = "SliderFPS";
            SliderFPS.Size = new Size(300, 28);
            SliderFPS.TabIndex = 2;
            SliderFPS.TickStyle = TickStyle.None;
            SliderFPS.Value = 120;
            // 
            // LabelSwitches
            // 
            LabelSwitches.AutoSize = true;
            LabelSwitches.BackColor = Color.Transparent;
            LabelSwitches.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelSwitches.ForeColor = Color.FromArgb(120, 130, 145);
            LabelSwitches.Location = new Point(18, 132);
            LabelSwitches.Name = "LabelSwitches";
            LabelSwitches.Size = new Size(55, 15);
            LabelSwitches.TabIndex = 2;
            LabelSwitches.Text = "Features";
            // 
            // CardToggles
            // 
            CardToggles.Location = new Point(14, 152);
            CardToggles.Name = "CardToggles";
            CardToggles.Size = new Size(320, 240);
            CardToggles.TabIndex = 3;
            CardToggles.Controls.Add(LabelRowFpsUnlock);
            CardToggles.Controls.Add(ToggleFpsUnlock);
            CardToggles.Controls.Add(LabelRowAutoPickup);
            CardToggles.Controls.Add(ToggleAutoPickup);
            CardToggles.Controls.Add(LabelRowHdr);
            CardToggles.Controls.Add(ToggleHdr);
            CardToggles.Controls.Add(LabelRowPowerSave);
            CardToggles.Controls.Add(TogglePowerSave);
            CardToggles.Controls.Add(LabelRowMobileUi);
            CardToggles.Controls.Add(ToggleMobileUI);
            CardToggles.Controls.Add(LabelRowAutoClose);
            CardToggles.Controls.Add(ToggleAutoClose);
            CardToggles.Controls.Add(CBAutoStart);
            CardToggles.Controls.Add(ToggleAutoStart);
            // 
            // LabelRowFpsUnlock
            // 
            LabelRowFpsUnlock.AutoSize = true;
            LabelRowFpsUnlock.BackColor = Color.Transparent;
            LabelRowFpsUnlock.ForeColor = Color.FromArgb(31, 41, 55);
            LabelRowFpsUnlock.Location = new Point(16, 16);
            LabelRowFpsUnlock.Name = "LabelRowFpsUnlock";
            LabelRowFpsUnlock.Size = new Size(67, 15);
            LabelRowFpsUnlock.TabIndex = 0;
            LabelRowFpsUnlock.Text = "Unlock FPS";
            // 
            // ToggleFpsUnlock
            // 
            ToggleFpsUnlock.Location = new Point(262, 12);
            ToggleFpsUnlock.Name = "ToggleFpsUnlock";
            ToggleFpsUnlock.Size = new Size(42, 24);
            ToggleFpsUnlock.TabIndex = 1;
            // 
            // LabelRowAutoPickup
            // 
            LabelRowAutoPickup.AutoSize = true;
            LabelRowAutoPickup.BackColor = Color.Transparent;
            LabelRowAutoPickup.ForeColor = Color.FromArgb(31, 41, 55);
            LabelRowAutoPickup.Location = new Point(16, 48);
            LabelRowAutoPickup.Name = "LabelRowAutoPickup";
            LabelRowAutoPickup.Size = new Size(69, 15);
            LabelRowAutoPickup.TabIndex = 2;
            LabelRowAutoPickup.Text = "Auto Pickup";
            // 
            // ToggleAutoPickup
            // 
            ToggleAutoPickup.Location = new Point(262, 44);
            ToggleAutoPickup.Name = "ToggleAutoPickup";
            ToggleAutoPickup.Size = new Size(42, 24);
            ToggleAutoPickup.TabIndex = 3;
            // 
            // LabelRowHdr
            // 
            LabelRowHdr.AutoSize = true;
            LabelRowHdr.BackColor = Color.Transparent;
            LabelRowHdr.ForeColor = Color.FromArgb(31, 41, 55);
            LabelRowHdr.Location = new Point(16, 80);
            LabelRowHdr.Name = "LabelRowHdr";
            LabelRowHdr.Size = new Size(70, 15);
            LabelRowHdr.TabIndex = 4;
            LabelRowHdr.Text = "Enable HDR";
            // 
            // ToggleHdr
            // 
            ToggleHdr.Location = new Point(262, 76);
            ToggleHdr.Name = "ToggleHdr";
            ToggleHdr.Size = new Size(42, 24);
            ToggleHdr.TabIndex = 5;
            // 
            // LabelRowPowerSave
            // 
            LabelRowPowerSave.AutoSize = true;
            LabelRowPowerSave.BackColor = Color.Transparent;
            LabelRowPowerSave.ForeColor = Color.FromArgb(31, 41, 55);
            LabelRowPowerSave.Location = new Point(16, 112);
            LabelRowPowerSave.Name = "LabelRowPowerSave";
            LabelRowPowerSave.Size = new Size(75, 15);
            LabelRowPowerSave.TabIndex = 6;
            LabelRowPowerSave.Text = "Power Saving";
            // 
            // TogglePowerSave
            // 
            TogglePowerSave.Location = new Point(262, 108);
            TogglePowerSave.Name = "TogglePowerSave";
            TogglePowerSave.Size = new Size(42, 24);
            TogglePowerSave.TabIndex = 7;
            // 
            // LabelRowMobileUi
            // 
            LabelRowMobileUi.AutoSize = true;
            LabelRowMobileUi.BackColor = Color.Transparent;
            LabelRowMobileUi.ForeColor = Color.FromArgb(31, 41, 55);
            LabelRowMobileUi.Location = new Point(16, 144);
            LabelRowMobileUi.Name = "LabelRowMobileUi";
            LabelRowMobileUi.Size = new Size(65, 15);
            LabelRowMobileUi.TabIndex = 8;
            LabelRowMobileUi.Text = "Mobile UI";
            // 
            // ToggleMobileUI
            // 
            ToggleMobileUI.Location = new Point(262, 140);
            ToggleMobileUI.Name = "ToggleMobileUI";
            ToggleMobileUI.Size = new Size(42, 24);
            ToggleMobileUI.TabIndex = 9;
            // 
            // LabelRowAutoClose
            // 
            LabelRowAutoClose.AutoSize = true;
            LabelRowAutoClose.BackColor = Color.Transparent;
            LabelRowAutoClose.ForeColor = Color.FromArgb(31, 41, 55);
            LabelRowAutoClose.Location = new Point(16, 176);
            LabelRowAutoClose.Name = "LabelRowAutoClose";
            LabelRowAutoClose.Size = new Size(64, 15);
            LabelRowAutoClose.TabIndex = 10;
            LabelRowAutoClose.Text = "Auto Close";
            // 
            // ToggleAutoClose
            // 
            ToggleAutoClose.Location = new Point(262, 172);
            ToggleAutoClose.Name = "ToggleAutoClose";
            ToggleAutoClose.Size = new Size(42, 24);
            ToggleAutoClose.TabIndex = 11;
            // 
            // CBAutoStart (row label; keeps the original control name so existing translations apply)
            // 
            CBAutoStart.AutoSize = true;
            CBAutoStart.BackColor = Color.Transparent;
            CBAutoStart.ForeColor = Color.FromArgb(31, 41, 55);
            CBAutoStart.Location = new Point(16, 208);
            CBAutoStart.Name = "CBAutoStart";
            CBAutoStart.Size = new Size(161, 15);
            CBAutoStart.TabIndex = 12;
            CBAutoStart.Text = "Start Game Automatically";
            ToolTipMain.SetToolTip(CBAutoStart, "This will take effect on subsequent launch");
            // 
            // ToggleAutoStart
            // 
            ToggleAutoStart.Location = new Point(262, 204);
            ToggleAutoStart.Name = "ToggleAutoStart";
            ToggleAutoStart.Size = new Size(42, 24);
            ToggleAutoStart.TabIndex = 13;
            // 
            // BtnStartGame
            // 
            BtnStartGame.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            BtnStartGame.BackColor = Color.FromArgb(64, 122, 255);
            BtnStartGame.Cursor = Cursors.Hand;
            BtnStartGame.FlatAppearance.BorderSize = 0;
            BtnStartGame.FlatAppearance.MouseDownBackColor = Color.FromArgb(38, 90, 214);
            BtnStartGame.FlatAppearance.MouseOverBackColor = Color.FromArgb(46, 104, 240);
            BtnStartGame.FlatStyle = FlatStyle.Flat;
            BtnStartGame.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold, GraphicsUnit.Point, 0);
            BtnStartGame.ForeColor = Color.White;
            BtnStartGame.Location = new Point(14, 404);
            BtnStartGame.Name = "BtnStartGame";
            BtnStartGame.Size = new Size(320, 42);
            BtnStartGame.TabIndex = 4;
            BtnStartGame.Text = "Start Game";
            BtnStartGame.UseVisualStyleBackColor = false;
            BtnStartGame.Click += BtnStartGame_Click;
            // 
            // LabelHint
            // 
            LabelHint.AutoSize = false;
            LabelHint.BackColor = Color.Transparent;
            LabelHint.Font = new Font("Segoe UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point, 0);
            LabelHint.ForeColor = Color.FromArgb(120, 130, 145);
            LabelHint.Location = new Point(14, 452);
            LabelHint.Name = "LabelHint";
            LabelHint.Size = new Size(320, 16);
            LabelHint.TabIndex = 5;
            LabelHint.Text = "More options: Options → Settings";
            LabelHint.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // NotifyIconMain
            // 
            NotifyIconMain.BalloonTipIcon = ToolTipIcon.Info;
            NotifyIconMain.BalloonTipText = "Minimized to tray";
            NotifyIconMain.BalloonTipTitle = "AetherPilot";
            NotifyIconMain.ContextMenuStrip = ContextNotify;
            NotifyIconMain.Icon = (Icon)resources.GetObject("NotifyIconMain.Icon");
            NotifyIconMain.Text = "AetherPilot";
            NotifyIconMain.Visible = true;
            NotifyIconMain.DoubleClick += NotifyIconMain_DoubleClick;
            // 
            // ContextNotify
            // 
            ContextNotify.Items.AddRange(new ToolStripItem[] { StartGameMenuItem, ExitMenuItem });
            ContextNotify.Name = "ContextNotify";
            ContextNotify.Size = new Size(181, 70);
            // 
            // ExitMenuItem
            // 
            ExitMenuItem.Name = "ExitMenuItem";
            ExitMenuItem.Size = new Size(180, 22);
            ExitMenuItem.Text = "Exit";
            ExitMenuItem.Click += ExitMenuItem_Click;
            // 
            // StartGameMenuItem
            // 
            StartGameMenuItem.Name = "StartGameMenuItem";
            StartGameMenuItem.Size = new Size(180, 22);
            StartGameMenuItem.Text = "Start Game";
            StartGameMenuItem.Click += StartGameMenuItem_Click;
            // 
            // MainForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(243, 246, 251);
            ClientSize = new Size(348, 476);
            Controls.Add(LabelHint);
            Controls.Add(BtnStartGame);
            Controls.Add(CardToggles);
            Controls.Add(LabelSwitches);
            Controls.Add(CardFps);
            Controls.Add(OptionsMenuStrip);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Icon = (Icon)resources.GetObject("$this.Icon");
            MainMenuStrip = OptionsMenuStrip;
            MaximizeBox = false;
            Name = "MainForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "AetherPilot";
            FormClosing += MainForm_FormClosing;
            Load += MainForm_Load;
            Resize += MainForm_Resize;
            OptionsMenuStrip.ResumeLayout(false);
            OptionsMenuStrip.PerformLayout();
            CardFps.ResumeLayout(false);
            CardFps.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)InputFPS).EndInit();
            ((System.ComponentModel.ISupportInitialize)SliderFPS).EndInit();
            CardToggles.ResumeLayout(false);
            CardToggles.PerformLayout();
            ContextNotify.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();

            // thin dividers between the toggle rows
            for (var i = 0; i < 6; i++) {
                var separator = new Panel {
                    Name = "ToggleSeparator" + i,
                    BackColor = Color.FromArgb(236, 240, 246),
                    Location = new Point(16, 8 + (i + 1) * 32),
                    Size = new Size(288, 1)
                };
                CardToggles.Controls.Add(separator);
                separator.BringToFront();
            }
        }

        #endregion

        private MenuStrip OptionsMenuStrip;
        private ToolStripMenuItem optionsToolStripMenuItem;
        private ToolStripMenuItem SettingsMenuItem;
        private ToolStripMenuItem SetupMenuItem;
        private ToolStripMenuItem AboutMenuItem;
        private CardPanel CardFps;
        private Label LabelFpsTarget;
        private NumericUpDown InputFPS;
        private TrackBar SliderFPS;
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
        private Button BtnStartGame;
        private Label LabelHint;
        private ToolTip ToolTipMain;
        private NotifyIcon NotifyIconMain;
        private ContextMenuStrip ContextNotify;
        private ToolStripMenuItem ExitMenuItem;
        private ToolStripMenuItem StartGameMenuItem;
    }
}
