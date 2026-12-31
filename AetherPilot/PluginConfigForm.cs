using System.Globalization;
using AetherPilot.Controls;
using AetherPilot.Resources;
using AetherPilot.Service;
using AetherPilot.Utility;

namespace AetherPilot
{
    /// <summary>
    /// Monochrome plugin configuration editor generated from a plugin's config.ini
    /// (sections with Name / Type / Value / help). Supports search, "only enabled" filter,
    /// bool switches, integer steppers, number/text boxes, shortcut key capture and enum dropdowns,
    /// and writes edited values back while preserving comments and formatting.
    /// </summary>
    internal sealed class PluginConfigForm : Form
    {
        private sealed class Row
        {
            public required CardPanel Panel { get; init; }
            public required Label NameLabel { get; init; }
            public required Label HelpLabel { get; init; }
            public required Control Editor { get; init; }
            public required PluginConfigOption Option { get; init; }
        }

        private readonly string _path;
        private PluginConfigDocument _document;
        private readonly List<Row> _rows = new();
        private bool _dirty;
        private bool _building;
        private bool _layingRows;

        private readonly Label _searchLabel;
        private readonly MonochromeTextBox _searchBox;
        private readonly ToggleSwitch _onlyEnabled;
        private readonly Label _onlyEnabledLabel;
        private readonly Panel _listPanel;
        private readonly Label _emptyLabel;
        private readonly Label _hintLabel;
        private readonly Label _statusLabel;
        private readonly PillButton _saveButton;
        private readonly PillButton _reloadButton;
        private readonly PillButton _closeButton;

        public PluginConfigForm(string configPath)
        {
            _path = configPath;
            _document = PluginConfigDocument.Load(configPath);

            Text = string.Format(Strings.PluginEditorTitleFormat, Path.GetFileName(configPath));
            BackColor = Theme.WindowBack;
            ForeColor = Theme.TextPrimary;
            Font = UiFont(9.75F);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            ClientSize = new Size(S(560), S(640));
            MinimumSize = new Size(S(420), S(480));

            _searchLabel = new Label {
                AutoSize = true,
                BackColor = Color.Transparent,
                Text = Strings.PluginEditorSearchLabel,
                ForeColor = Theme.TextSecondary,
                Font = UiFont(9F)
            };

            _searchBox = new MonochromeTextBox {
                Font = UiFont(9.75F)
            };
            _searchBox.TextChanged += (_, _) => RebuildRows();

            _onlyEnabled = new ToggleSwitch();
            _onlyEnabled.CheckedChanged += (_, _) => RebuildRows();

            _onlyEnabledLabel = new Label {
                AutoSize = true,
                BackColor = Color.Transparent,
                Text = Strings.PluginEditorOnlyEnabled,
                ForeColor = Theme.TextPrimary,
                Font = UiFont(9F)
            };

            _listPanel = new Panel {
                BackColor = Theme.WindowBack,
                AutoScroll = true
            };
            _listPanel.ClientSizeChanged += (_, _) => LayoutRows();

            _emptyLabel = new Label {
                AutoSize = false,
                BackColor = Theme.WindowBack,
                ForeColor = Theme.TextSecondary,
                Font = UiFont(9.5F),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = Strings.PluginEditorEmpty,
                Visible = false
            };

            _hintLabel = new Label {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextSecondary,
                Font = UiFont(8.25F),
                AutoEllipsis = true,
                Text = string.Format(Strings.PluginEditorHintFormat, Path.GetFileName(configPath))
            };

            _statusLabel = new Label {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextSecondary,
                Font = UiFont(8.5F),
                AutoEllipsis = true
            };

            _saveButton = new PillButton {
                Kind = PillButtonKind.Dark,
                Font = UiFont(9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Text = Strings.PluginEditorSave
            };
            _saveButton.Click += (_, _) => SaveDocument();

            _reloadButton = new PillButton {
                Kind = PillButtonKind.Ghost,
                Font = UiFont(9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Text = Strings.PluginEditorReload
            };
            _reloadButton.Click += (_, _) => ReloadDocument();

            _closeButton = new PillButton {
                Kind = PillButtonKind.Ghost,
                Font = UiFont(9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Text = Strings.PluginEditorClose
            };
            _closeButton.Click += (_, _) => Close();

            Controls.AddRange(new Control[] {
                _listPanel, _searchLabel, _searchBox, _onlyEnabled, _onlyEnabledLabel,
                _emptyLabel, _hintLabel, _statusLabel, _saveButton, _reloadButton, _closeButton
            });
            _emptyLabel.BringToFront();

            Resize += (_, _) => LayoutChildren();
            FormClosing += PluginConfigForm_FormClosing;

            RebuildRows();
            UpdateStatus();
        }

        private string UiFamily => Localizer.GetUiFontFamily(CultureInfo.CurrentUICulture) ?? "Segoe UI";

        private Font UiFont(float size, FontStyle style = FontStyle.Regular)
            => new(UiFamily, size, style, GraphicsUnit.Point);

        private float LayoutScale => DeviceDpi > 0 ? DeviceDpi / 96f : 1f;

        private int S(float logicalPx) => (int)Math.Round(logicalPx * LayoutScale);

        // ---------------------------------------------------------------- layout

        private void LayoutChildren()
        {
            var w = ClientSize.Width;
            var h = ClientSize.Height;
            if (w <= 0 || h <= 0)
                return;

            _searchLabel.Location = new Point(S(16), S(21));
            var toggleX = w - S(16) - _onlyEnabled.Width;
            _onlyEnabled.Bounds = new Rectangle(toggleX, S(16), S(46), S(24));
            _onlyEnabledLabel.Location = new Point(toggleX - S(8) - _onlyEnabledLabel.Width, S(20));

            var boxLeft = _searchLabel.Right + S(8);
            var boxRight = _onlyEnabledLabel.Left - S(10);
            _searchBox.Bounds = new Rectangle(boxLeft, S(10), Math.Max(S(80), boxRight - boxLeft), S(36));

            var buttonY = h - S(54);
            var right = w - S(16);
            _closeButton.Bounds = new Rectangle(right - S(84), buttonY, S(84), S(40));
            right -= S(84) + S(8);
            _reloadButton.Bounds = new Rectangle(right - S(104), buttonY, S(104), S(40));
            right -= S(104) + S(8);
            _saveButton.Bounds = new Rectangle(right - S(96), buttonY, S(96), S(40));

            _statusLabel.Bounds = new Rectangle(S(16), buttonY - S(26), Math.Max(S(100), w - S(32)), S(22));
            _hintLabel.Bounds = new Rectangle(S(16), buttonY - S(48), Math.Max(S(100), w - S(32)), S(18));

            var listTop = S(56);
            var listBottom = buttonY - S(56);
            _listPanel.Bounds = new Rectangle(S(16), listTop, Math.Max(S(200), w - S(32)),
                Math.Max(S(100), listBottom - listTop));
            _emptyLabel.Bounds = _listPanel.Bounds;
            LayoutRows();
        }

        private void LayoutRows()
        {
            if (_layingRows || IsDisposed)
                return;
            _layingRows = true;
            try {
                var width = Math.Max(S(220), _listPanel.ClientSize.Width - S(4));
                var y = S(4);
                foreach (var row in _rows) {
                    var hasHelp = !string.IsNullOrWhiteSpace(row.Option.Help);
                    var height = hasHelp ? S(74) : S(54);
                    row.Panel.SetBounds(S(2), y, width, height);

                    var editor = row.Editor;
                    var editorLeft = Math.Max(S(110), row.Panel.Width - S(16) - editor.Width);
                    editor.Location = new Point(editorLeft, Math.Max(S(4), (height - editor.Height) / 2));

                    var textWidth = Math.Max(S(50), editorLeft - S(28));
                    row.NameLabel.SetBounds(S(16), hasHelp ? S(11) : S(16), textWidth, S(22));
                    row.HelpLabel.Visible = hasHelp;
                    if (hasHelp)
                        row.HelpLabel.SetBounds(S(16), S(35), textWidth, S(32));
                    y += height + S(8);
                }
                _listPanel.AutoScrollMinSize = new Size(0, y + S(6));
            }
            finally {
                _layingRows = false;
            }
        }

        // ---------------------------------------------------------------- rows

        private void RebuildRows()
        {
            if (_building || IsDisposed)
                return;
            _building = true;
            try {
                _listPanel.SuspendLayout();
                var old = _listPanel.Controls.Cast<Control>().ToArray();
                _listPanel.Controls.Clear();
                foreach (var control in old)
                    control.Dispose();
                _rows.Clear();
                _listPanel.AutoScrollPosition = Point.Empty;

                var query = _searchBox.Text.Trim();
                foreach (var option in _document.Options) {
                    if (_onlyEnabled.Checked && !option.IsEnabledOption)
                        continue;
                    if (query.Length > 0 && !Matches(option, query))
                        continue;
                    AddRow(option);
                }
                _emptyLabel.Visible = _rows.Count == 0;
                _listPanel.ResumeLayout(true);
            }
            finally {
                _building = false;
            }
            LayoutRows();
        }

        private static bool Matches(PluginConfigOption option, string query)
        {
            return option.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || option.Help.Contains(query, StringComparison.OrdinalIgnoreCase)
                || option.SectionName.Contains(query, StringComparison.OrdinalIgnoreCase);
        }

        private void AddRow(PluginConfigOption option)
        {
            var panel = new CardPanel {
                BackColor = Theme.CardBack,
                BorderColor = Theme.CardBorder
            };
            var nameLabel = new Label {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextPrimary,
                Font = UiFont(9.75F, FontStyle.Bold),
                AutoEllipsis = true,
                UseMnemonic = false,
                Text = option.DisplayName
            };
            var helpLabel = new Label {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextSecondary,
                Font = UiFont(8.25F),
                AutoEllipsis = true,
                UseMnemonic = false,
                Text = option.Help
            };
            var editor = CreateEditor(option);
            panel.Controls.Add(nameLabel);
            panel.Controls.Add(helpLabel);
            panel.Controls.Add(editor);
            _listPanel.Controls.Add(panel);
            _rows.Add(new Row {
                Panel = panel,
                NameLabel = nameLabel,
                HelpLabel = helpLabel,
                Editor = editor,
                Option = option
            });
        }

        private Control CreateEditor(PluginConfigOption option)
        {
            switch (option.Kind) {
                case PluginOptionKind.Boolean: {
                    var toggle = new ToggleSwitch {
                        Size = new Size(S(46), S(24)),
                        Checked = option.BooleanValue
                    };
                    toggle.CheckedChanged += (_, _) => {
                        if (_building) return;
                        ApplyValue(option, toggle.Checked ? "1" : "0");
                    };
                    return toggle;
                }
                case PluginOptionKind.Integer: {
                    var stepper = new NumberStepper {
                        Size = new Size(S(118), S(32)),
                        Minimum = -1000000,
                        Maximum = 1000000,
                        Increment = 1,
                        Font = UiFont(9.5F)
                    };
                    if (int.TryParse(option.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var integer))
                        stepper.Value = Math.Clamp(integer, -1000000, 1000000);
                    stepper.ValueChanged += (_, _) => {
                        if (_building) return;
                        ApplyValue(option, ((int)stepper.Value).ToString(CultureInfo.InvariantCulture));
                    };
                    return stepper;
                }
                case PluginOptionKind.Number: {
                    var box = new MonochromeTextBox {
                        Font = UiFont(9.75F),
                        Size = new Size(S(150), S(34)),
                        Text = option.Value
                    };
                    box.TextChanged += (_, _) => {
                        if (_building) return;
                        ApplyValue(option, box.Text);
                    };
                    return box;
                }
                case PluginOptionKind.Key: {
                    var button = new PillButton {
                        Kind = PillButtonKind.Ghost,
                        Font = UiFont(9.5F, FontStyle.Bold),
                        Size = new Size(S(176), S(34)),
                        Cursor = Cursors.Hand,
                        Text = KeyDisplay(option.Value)
                    };
                    button.KeyDown += (_, e) => {
                        if (_building) return;
                        if (e.KeyCode is Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey
                            or Keys.ControlKey or Keys.LControlKey or Keys.RControlKey
                            or Keys.Menu or Keys.LMenu or Keys.RMenu or Keys.LWin or Keys.RWin)
                            return;
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                        var next = e.KeyCode is Keys.Back or Keys.Delete
                            ? string.Empty
                            : ((int)e.KeyCode).ToString(CultureInfo.InvariantCulture);
                        ApplyValue(option, next);
                        button.Text = KeyDisplay(next);
                    };
                    return button;
                }
                case PluginOptionKind.Enumeration: {
                    var choices = option.Choices.ToList();
                    var selected = choices.FindIndex(choice => string.Equals(choice.Value, option.Value, StringComparison.OrdinalIgnoreCase));
                    if (selected < 0) {
                        choices.Add(new PluginOptionChoice(option.Value, option.Value));
                        selected = choices.Count - 1;
                    }
                    var combo = new ComboBox {
                        DropDownStyle = ComboBoxStyle.DropDownList,
                        FlatStyle = FlatStyle.Flat,
                        Font = UiFont(9.5F),
                        ForeColor = Theme.TextPrimary,
                        BackColor = Theme.CardBack,
                        Width = S(176)
                    };
                    foreach (var choice in choices)
                        combo.Items.Add(choice.Label);
                    combo.SelectedIndex = selected;
                    combo.SelectedIndexChanged += (_, _) => {
                        if (_building) return;
                        if (combo.SelectedIndex >= 0 && combo.SelectedIndex < choices.Count)
                            ApplyValue(option, choices[combo.SelectedIndex].Value);
                    };
                    return combo;
                }
                default: {
                    var box = new MonochromeTextBox {
                        Font = UiFont(9.75F),
                        Size = new Size(S(190), S(34)),
                        Text = option.Value
                    };
                    box.TextChanged += (_, _) => {
                        if (_building) return;
                        ApplyValue(option, box.Text);
                    };
                    return box;
                }
            }
        }

        private void ApplyValue(PluginConfigOption option, string value)
        {
            if (_document.SetValue(option, value)) {
                _dirty = true;
                UpdateStatus();
            }
        }

        private static string KeyDisplay(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return Strings.PluginEditorKeyEmpty;
            if (int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var code) && code > 0) {
                var name = ((Keys)code).ToString();
                return name.Length > 0 ? name : value;
            }
            return value;
        }

        // ---------------------------------------------------------------- actions & status

        private void UpdateStatus()
        {
            if (_dirty) {
                _statusLabel.Text = Strings.PluginEditorStatusDirty;
                return;
            }
            _statusLabel.Text = string.Format(Strings.PluginEditorStatusLoadedFormat,
                _document.Options.Count, Path.GetFileName(_path));
        }

        private void SaveDocument()
        {
            try {
                _document.Save(_path);
                _dirty = false;
                _statusLabel.Text = string.Format(Strings.PluginEditorStatusSavedFormat, Path.GetFileName(_path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                var message = string.Format(Strings.PluginEditorSaveFailedFormat, ex.Message);
                _statusLabel.Text = message;
                MessageBox.Show(this, message, Strings.Error, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ReloadDocument()
        {
            if (_dirty && MessageBox.Show(this, Strings.PluginEditorDiscardPrompt, Strings.AppName,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try {
                _document = PluginConfigDocument.Load(_path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                _statusLabel.Text = string.Format(Strings.PluginEditorLoadFailedFormat, ex.Message);
                return;
            }
            _dirty = false;
            RebuildRows();
            UpdateStatus();
        }

        private void PluginConfigForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (!_dirty)
                return;
            var result = MessageBox.Show(this, Strings.PluginEditorDiscardPrompt, Strings.AppName,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (result != DialogResult.Yes)
                e.Cancel = true;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LayoutChildren();
        }
    }
}
