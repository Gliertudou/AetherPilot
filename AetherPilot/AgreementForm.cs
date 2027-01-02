using System.Globalization;
using AetherPilot.Controls;
using AetherPilot.Resources;
using AetherPilot.Utility;

namespace AetherPilot
{
    /// <summary>
    /// First-run terms of use dialog. The user must explicitly accept the disclaimer before the main window opens.
    /// </summary>
    public sealed class AgreementForm : Form
    {
        private readonly PillButton _btnAgree;
        private readonly PillButton _btnExit;

        public AgreementForm()
        {
            var baseFamily = Localizer.GetUiFontFamily(CultureInfo.CurrentUICulture) ?? "Segoe UI";
            Font = new Font(baseFamily, 9F, FontStyle.Regular, GraphicsUnit.Point, 0);

            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Theme.WindowBack;
            ClientSize = new Size(500, 440);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            Text = Strings.AgreementTitle;

            var root = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(22, 20, 22, 18),
                BackColor = Theme.WindowBack
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));

            var title = new Label {
                AutoSize = true,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextPrimary,
                Font = new Font(baseFamily, 14F, FontStyle.Bold, GraphicsUnit.Point, 0),
                Margin = new Padding(0, 0, 0, 4),
                Text = Strings.AgreementTitle
            };
            var subtitle = new Label {
                AutoSize = true,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextSecondary,
                Font = new Font(baseFamily, 9.5F, FontStyle.Regular, GraphicsUnit.Point, 0),
                Margin = new Padding(0, 0, 0, 12),
                Text = Strings.AgreementSubtitle
            };

            var card = new CardPanel {
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                Padding = new Padding(14, 12, 8, 12),
                CornerRadius = 12
            };
            var body = new TextBox {
                Dock = DockStyle.Fill,
                BackColor = Theme.CardBack,
                ForeColor = Theme.TextPrimary,
                BorderStyle = BorderStyle.None,
                Font = new Font(baseFamily, 9.5F, FontStyle.Regular, GraphicsUnit.Point, 0),
                Multiline = true,
                ReadOnly = true,
                TabStop = false,
                ShortcutsEnabled = false,
                ScrollBars = ScrollBars.Vertical,
                Text = Strings.AgreementBody.Replace("\r\n", "\n").Replace("\n", "\r\n")
            };
            card.Controls.Add(body);

            var buttons = new Panel {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 10, 0, 0),
                BackColor = Theme.WindowBack
            };
            _btnExit = new PillButton {
                Kind = PillButtonKind.Ghost,
                Size = new Size(104, 36),
                Text = Strings.AgreementExit,
                TabIndex = 0
            };
            _btnAgree = new PillButton {
                Kind = PillButtonKind.Primary,
                Size = new Size(148, 36),
                Text = Strings.AgreementAgree,
                TabIndex = 1
            };
            _btnExit.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
            _btnAgree.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
            buttons.Controls.Add(_btnExit);
            buttons.Controls.Add(_btnAgree);
            buttons.Resize += (_, _) => LayoutButtons();

            root.Controls.Add(title, 0, 0);
            root.Controls.Add(subtitle, 0, 1);
            root.Controls.Add(card, 0, 2);
            root.Controls.Add(buttons, 0, 3);
            Controls.Add(root);

            AcceptButton = _btnAgree;
            CancelButton = _btnExit;
            Shown += (_, _) => {
                LayoutButtons();
                _btnAgree.Focus();
            };
            FormClosing += (_, _) => {
                if (DialogResult == DialogResult.None)
                    DialogResult = DialogResult.Cancel;
            };
        }

        private void LayoutButtons()
        {
            var parent = _btnAgree.Parent;
            if (parent == null)
                return;
            const int gap = 10;
            var right = parent.ClientSize.Width;
            var top = Math.Max(0, (parent.ClientSize.Height - _btnAgree.Height) / 2);
            _btnAgree.Location = new Point(right - _btnAgree.Width, top);
            _btnExit.Location = new Point(_btnAgree.Left - gap - _btnExit.Width, top);
        }
    }
}
