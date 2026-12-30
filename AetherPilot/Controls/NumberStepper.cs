using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace AetherPilot.Controls
{
    /// <summary>
    /// Owner-drawn monochrome numeric stepper (replaces the stock grey WinForms NumericUpDown):
    /// a rounded white field with a slim divided column holding two hand-drawn chevron buttons.
    /// Supports typing digits, Arrow Up/Down (±1), PageUp/Down (±10), Home/End, press-and-hold repeat
    /// and data binding through <see cref="ValueChanged"/>.
    /// </summary>
    internal sealed class NumberStepper : Control
    {
        private const int StepperWidth = 26;   // logical px at 96 DPI

        private readonly System.Windows.Forms.Timer _repeatTimer = new();
        private decimal _value;
        private decimal _minimum;
        private decimal _maximum = 100;
        private decimal _increment = 1;

        private bool _hover;
        private int _hoverButton;              // 0 none · 1 up · 2 down
        private int _pressedButton;
        private int _repeatDir;
        private bool _editing;
        private string _editText = "";

        public event EventHandler? ValueChanged;

        public NumberStepper()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.SpinButton;
            Font = new Font("Segoe UI", 9.75F, FontStyle.Regular, GraphicsUnit.Point, 0);
            Size = new Size(86, 32);

            _repeatTimer.Interval = 380;
            _repeatTimer.Tick += RepeatTimer_Tick;
        }

        // ---------------------------------------------------------------- properties

        [DefaultValue(typeof(decimal), "0")]
        public decimal Value
        {
            get => _value;
            set => SetValueCore(value, raiseEvent: true, invalidate: true);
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
                SetValueCore(_value, raiseEvent: true, invalidate: true);
            }
        }

        [DefaultValue(typeof(decimal), "100")]
        public decimal Maximum
        {
            get => _maximum;
            set
            {
                _maximum = value < _minimum ? _minimum : value;
                SetValueCore(_value, raiseEvent: true, invalidate: true);
            }
        }

        [DefaultValue(typeof(decimal), "1")]
        public decimal Increment
        {
            get => _increment;
            set => _increment = value <= 0 ? 1 : value;
        }

        // ---------------------------------------------------------------- value plumbing

        private void SetValueCore(decimal value, bool raiseEvent, bool invalidate)
        {
            value = Math.Round(value, 0, MidpointRounding.AwayFromZero);
            if (value < _minimum) value = _minimum;
            if (value > _maximum) value = _maximum;
            if (value == _value) {
                if (invalidate) Invalidate();
                return;
            }

            _value = value;
            if (invalidate) Invalidate();
            if (raiseEvent)
                ValueChanged?.Invoke(this, EventArgs.Empty);
        }

        private void Step(int direction)
        {
            if (!Enabled)
                return;
            CommitEdit();
            SetValueCore(_value + direction * _increment, raiseEvent: true, invalidate: true);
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
                SetValueCore(parsed, raiseEvent: true, invalidate: true);
            else
                Invalidate();
        }

        private void CancelEdit()
        {
            _editing = false;
            _editText = "";
            Invalidate();
        }

        // ---------------------------------------------------------------- geometry

        private float DpiScale => Math.Max(1f, DeviceDpi / 96f);

        private float SplitX => Width - StepperWidth * DpiScale;

        private RectangleF UpButtonRect()
        {
            var s = DpiScale;
            return new RectangleF(SplitX + 2.5f * s, 3f * s, StepperWidth * s - 6f * s, Height / 2f - 4.5f * s);
        }

        private RectangleF DownButtonRect()
        {
            var s = DpiScale;
            return new RectangleF(SplitX + 2.5f * s, Height / 2f + 1.5f * s, StepperWidth * s - 6f * s, Height / 2f - 4.5f * s);
        }

        private int HitButton(Point p)
        {
            if (!Enabled || p.X < SplitX)
                return 0;
            return p.Y < Height / 2f ? 1 : 2;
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
            _hoverButton = 0;
            StopRepeat();
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var hit = HitButton(e.Location);
            Cursor = e.X >= SplitX || _hoverButton != 0 ? Cursors.Hand : Cursors.IBeam;
            if (hit != _hoverButton) {
                _hoverButton = hit;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) {
                Focus();
                var hit = HitButton(e.Location);
                if (hit != 0) {
                    _pressedButton = hit;
                    Step(hit == 1 ? 1 : -1);
                    StartRepeat(hit == 1 ? 1 : -1);
                    Invalidate();
                }
                else {
                    CommitEdit();
                    BeginEdit();
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) {
                StopRepeat();
                _pressedButton = 0;
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        private void StartRepeat(int direction)
        {
            _repeatDir = direction;
            _repeatTimer.Interval = 380;
            _repeatTimer.Stop();
            _repeatTimer.Start();
        }

        private void StopRepeat()
        {
            _repeatDir = 0;
            _repeatTimer.Stop();
            _pressedButton = 0;
        }

        private void RepeatTimer_Tick(object? sender, EventArgs e)
        {
            if (_repeatDir == 0) {
                _repeatTimer.Stop();
                return;
            }
            if (_repeatTimer.Interval != 70)
                _repeatTimer.Interval = 70;
            Step(_repeatDir);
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
                    SetValueCore(_minimum, true, true);
                    e.Handled = e.SuppressKeyPress = true;
                    break;
                case Keys.End:
                    CommitEdit();
                    SetValueCore(_maximum, true, true);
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
                if (_editText.Length < 5)
                    _editText += e.KeyChar;
                Invalidate();
                e.Handled = true;
            }
            else if (e.KeyChar == '\b') {
                // handled in OnKeyDown
                e.Handled = true;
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
            StopRepeat();
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled) {
                _editing = false;
                _editText = "";
                StopRepeat();
                _hoverButton = 0;
            }
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                _repeatTimer.Stop();
                _repeatTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---------------------------------------------------------------- painting

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var s = DpiScale;

            var focused = Focused || _editing;
            var bounds = new RectangleF(1f * s, 0.75f * s, Width - 2f * s, Height - 1.5f * s);
            var radius = Math.Min(9f * s, bounds.Height / 2f);

            var backColor = Enabled ? Theme.CardBack : Color.FromArgb(243, 243, 242);
            var borderColor = !Enabled
                ? Color.FromArgb(232, 232, 231)
                : focused
                    ? Theme.Ink
                    : _hover ? Color.FromArgb(198, 200, 202) : Color.FromArgb(222, 223, 225);

            using (var path = Theme.RoundedRect(bounds, radius))
            using (var fill = new SolidBrush(backColor)) {
                g.FillPath(fill, path);
            }

            // soft focus halo
            if (focused && Enabled) {
                using var haloPath = Theme.RoundedRect(RectangleF.Inflate(bounds, 2f * s, 2f * s), radius + 2f * s);
                using var haloPen = new Pen(Color.FromArgb(28, 0, 0, 0), 2.2f * s);
                g.DrawPath(haloPen, haloPath);
            }

            using (var path = Theme.RoundedRect(bounds, radius))
            using (var border = new Pen(borderColor, (focused ? 1.4f : 1f) * s)) {
                g.DrawPath(border, path);
            }

            // divider between the text field and the stepper column
            var splitX = SplitX;
            using (var divider = new Pen(Theme.Divider, 1f * s)) {
                g.DrawLine(divider, splitX, 6f * s, splitX, Height - 6f * s);
            }

            // stepper buttons
            DrawChevronButton(g, UpButtonRect(), up: true, _pressedButton == 1, _hoverButton == 1 && _pressedButton != 1, Enabled);
            DrawChevronButton(g, DownButtonRect(), up: false, _pressedButton == 2, _hoverButton == 2 && _pressedButton != 2, Enabled);

            // value / edit text
            var text = _editing ? _editText : _value.ToString("0", CultureInfo.InvariantCulture);
            var textColor = !Enabled
                ? Color.FromArgb(176, 178, 182)
                : focused ? Theme.Ink : Theme.TextPrimary;
            var textLeft = (int)Math.Round(11f * s);
            var textWidth = (int)Math.Max(0, splitX - textLeft - 4f * s);
            var textRect = new Rectangle(textLeft, 0, textWidth, Height);
            TextRenderer.DrawText(g, text, Font, textRect, textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            if (_editing && Focused) {
                var measured = TextRenderer.MeasureText(g, text, Font, new Size(int.MaxValue, int.MaxValue),
                    TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                var caretX = textLeft + measured.Width + (int)Math.Round(s);
                using var caret = new Pen(Theme.Ink, 1.2f * s);
                g.DrawLine(caret, caretX, Height / 2f - 7.5f * s, caretX, Height / 2f + 7.5f * s);
            }
        }

        private static void DrawChevronButton(Graphics g, RectangleF rect, bool up, bool pressed, bool hover, bool enabled)
        {
            var s = Math.Max(1f, g.DpiX / 96f);
            if (pressed) {
                using var p = Theme.RoundedRect(rect, 5f * s);
                using var b = new SolidBrush(Theme.Ink);
                g.FillPath(b, p);
            }
            else if (hover) {
                using var p = Theme.RoundedRect(rect, 5f * s);
                using var b = new SolidBrush(Color.FromArgb(240, 240, 239));
                g.FillPath(b, p);
            }

            var color = !enabled
                ? Color.FromArgb(196, 198, 201)
                : pressed ? Color.White : hover ? Theme.Ink : Color.FromArgb(70, 73, 80);

            var cx = rect.X + rect.Width / 2f;
            var cy = rect.Y + rect.Height / 2f;
            var hw = 3.1f * s;
            var hh = 1.7f * s;
            var pts = up
                ? new[] { new PointF(cx - hw, cy + hh), new PointF(cx, cy - hh), new PointF(cx + hw, cy + hh) }
                : new[] { new PointF(cx - hw, cy - hh), new PointF(cx, cy + hh), new PointF(cx + hw, cy - hh) };

            using var pen = new Pen(color, 1.55f * s) {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            g.DrawLines(pen, pts);
        }
    }
}
