using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace AetherPilot.Controls
{
    /// <summary>
    /// Owner-drawn monochrome big number field for the target FPS card. Replaces the stock NumericUpDown whose
    /// hidden spin-button column left a grey rectangle next to the number. Typing replaces the value, Enter or
    /// losing focus commits, Esc cancels, Arrow Up/Down step ±1, PageUp/PageDown ±10, Home/End jump to limits.
    /// </summary>
    internal sealed class BigNumberInput : Control
    {
        private decimal _value;
        private decimal _minimum;
        private decimal _maximum = 100;
        private decimal _increment = 1;
        private bool _editing;
        private string _editText = "";
        private bool _hover;

        public event EventHandler? ValueChanged;
        public event EventHandler? PreviewChanged;

        public BigNumberInput()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            TabStop = true;
            Cursor = Cursors.IBeam;
            AccessibleRole = AccessibleRole.SpinButton;
            Font = new Font("Segoe UI", 24F, FontStyle.Bold, GraphicsUnit.Point, 0);
            Size = new Size(142, 48);
        }

        public bool IsEditing => _editing;

        /// <summary>Value currently represented by the editable text (clamped), or null when the text is empty/invalid.</summary>
        public decimal? PreviewValue
        {
            get {
                if (!_editing)
                    return _value;
                if (decimal.TryParse(_editText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                    return Math.Clamp(parsed, _minimum, _maximum);
                return null;
            }
        }

        [DefaultValue(typeof(decimal), "0")]
        public decimal Value
        {
            get => _value;
            set => SetValueCore(value, raiseEvent: true);
        }

        [DefaultValue(typeof(decimal), "0")]
        public decimal Minimum
        {
            get => _minimum;
            set
            {
                _minimum = value;
                if (_maximum < _minimum)
                    _maximum = _minimum;
                SetValueCore(_value, raiseEvent: true);
            }
        }

        [DefaultValue(typeof(decimal), "100")]
        public decimal Maximum
        {
            get => _maximum;
            set
            {
                _maximum = value < _minimum ? _minimum : value;
                SetValueCore(_value, raiseEvent: true);
            }
        }

        [DefaultValue(typeof(decimal), "1")]
        public decimal Increment
        {
            get => _increment;
            set => _increment = value <= 0 ? 1 : value;
        }

        private void SetValueCore(decimal value, bool raiseEvent)
        {
            value = Math.Round(value, 0, MidpointRounding.AwayFromZero);
            if (value < _minimum) value = _minimum;
            if (value > _maximum) value = _maximum;
            if (value == _value) {
                Invalidate();
                return;
            }
            _value = value;
            Invalidate();
            if (raiseEvent)
                ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        private void Step(int direction)
        {
            if (!Enabled)
                return;
            CommitEdit();
            SetValueCore(_value + direction * _increment, raiseEvent: true);
        }

        private void BeginEdit()
        {
            _editing = true;
            _editText = "";
            Invalidate();
        }

        private void CommitEdit()
        {
            if (!_editing)
                return;
            _editing = false;
            var text = _editText;
            _editText = "";
            if (decimal.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                SetValueCore(parsed, raiseEvent: true);
            else
                Invalidate();
            PreviewChanged?.Invoke(this, EventArgs.Empty);
        }

        private void CancelEdit()
        {
            _editing = false;
            _editText = "";
            Invalidate();
            PreviewChanged?.Invoke(this, EventArgs.Empty);
        }

        // ---------------------------------------------------------------- mouse

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled) {
                Focus();
                CommitEdit();
                BeginEdit();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Enabled && e.Delta != 0)
                Step(e.Delta > 0 ? 1 : -1);
            base.OnMouseWheel(e);
        }

        // ---------------------------------------------------------------- keyboard

        protected override bool IsInputKey(Keys keyData)
            => (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End
               || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode) {
                case Keys.Up:
                    Step(1);
                    e.Handled = e.SuppressKeyPress = true;
                    break;
                case Keys.Down:
                    Step(-1);
                    e.Handled = e.SuppressKeyPress = true;
                    break;
                case Keys.PageUp:
                    Step(10);
                    e.Handled = e.SuppressKeyPress = true;
                    break;
                case Keys.PageDown:
                    Step(-10);
                    e.Handled = e.SuppressKeyPress = true;
                    break;
                case Keys.Home:
                    CommitEdit();
                    SetValueCore(_minimum, true);
                    e.Handled = e.SuppressKeyPress = true;
                    break;
                case Keys.End:
                    CommitEdit();
                    SetValueCore(_maximum, true);
                    e.Handled = e.SuppressKeyPress = true;
                    break;
                case Keys.Enter:
                    if (_editing) CommitEdit();
                    e.Handled = e.SuppressKeyPress = true;
                    break;
                case Keys.Escape:
                    if (_editing) {
                        CancelEdit();
                        e.Handled = e.SuppressKeyPress = true;
                    }
                    break;
                case Keys.Back:
                    if (!_editing) {
                        _editing = true;
                        _editText = _value.ToString("0", CultureInfo.InvariantCulture);
                    }
                    if (_editText.Length > 0)
                        _editText = _editText[..^1];
                    Invalidate();
                    PreviewChanged?.Invoke(this, EventArgs.Empty);
                    e.Handled = e.SuppressKeyPress = true;
                    break;
            }
            base.OnKeyDown(e);
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (char.IsDigit(e.KeyChar)) {
                if (!_editing)
                    BeginEdit();
                if (_editText.Length < 4)
                    _editText += e.KeyChar;
                Invalidate();
                PreviewChanged?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyChar == '\b') {
                e.Handled = true; // handled in OnKeyDown
            }
            base.OnKeyPress(e);
        }

        // ---------------------------------------------------------------- focus / state

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            CommitEdit();
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled) {
                _editing = false;
                _editText = "";
            }
            Invalidate();
            base.OnEnabledChanged(e);
        }

        // ---------------------------------------------------------------- painting

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var s = Math.Max(1f, DeviceDpi / 96f);

            // Subtle monochrome pill behind the number while hovered/focused so the field reads as editable.
            var active = Enabled && (Focused || _editing);
            if (active || _hover) {
                var bounds = new RectangleF(0.5f * s, 0.5f * s, Width - 1f * s, Height - 1f * s);
                var radius = 10f * s;
                using var path = Theme.RoundedRect(bounds, radius);
                using var fill = new SolidBrush(active ? Color.FromArgb(247, 247, 247) : Color.FromArgb(250, 250, 250));
                g.FillPath(fill, path);
                using var border = new Pen(active ? Color.FromArgb(206, 208, 210) : Color.FromArgb(233, 233, 233), 1f * s);
                g.DrawPath(border, path);
            }

            var text = _editing ? _editText : _value.ToString("0", CultureInfo.InvariantCulture);
            var textColor = !Enabled ? Color.FromArgb(176, 178, 182) : Theme.TextPrimary;
            var padLeft = (int)Math.Round(8f * s);
            var textRect = new Rectangle(padLeft, 0, Math.Max(0, Width - padLeft - 4), Height);
            TextRenderer.DrawText(g, text, Font, textRect, textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            if (_editing && Focused) {
                var measured = TextRenderer.MeasureText(g, text, Font, new Size(int.MaxValue, int.MaxValue),
                    TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                var caretX = padLeft + measured.Width + (int)Math.Round(s);
                using var caret = new Pen(Theme.Ink, 1.6f * s);
                g.DrawLine(caret, caretX, Height / 2f - 15f * s, caretX, Height / 2f + 15f * s);
            }
        }
    }
}
