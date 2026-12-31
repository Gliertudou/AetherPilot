using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace AetherPilot.Controls
{
    /// <summary>
    /// Monochrome owner-drawn border + slim scrollbar around a borderless multiline TextBox.
    /// Keeps native text editing (IME, selection, clipboard, keyboard) while replacing the stock square
    /// border and grey Win32 scrollbar with a rounded 1px outline and a thin black/grey thumb.
    /// </summary>
    internal sealed class MonochromeTextArea : Control
    {
        private const int PadLeft = 10;
        private const int PadRight = 20;
        private const int PadTop = 8;
        private const int PadBottom = 8;
        private const int TrackTop = 9;
        private const int ThumbWidth = 4;
        private const int ThumbMinHeight = 24;
        private const int WheelLines = 3;

        private const int EM_GETFIRSTVISIBLELINE = 0x00CE;
        private const int EM_LINESCROLL = 0x00B6;

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private readonly InnerTextBox _inner;
        private bool _hoverBorder;
        private bool _hoverScroll;
        private bool _dragging;
        private int _dragOffset;

        public MonochromeTextArea()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.CardBack;
            ForeColor = Theme.TextPrimary;
            Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 0);
            TabStop = false;
            Cursor = Cursors.IBeam;
            AccessibleRole = AccessibleRole.Text;

            _inner = new InnerTextBox(this) {
                BorderStyle = BorderStyle.None,
                Multiline = true,
                AcceptsReturn = true,
                ScrollBars = ScrollBars.None,
                WordWrap = false,
                AutoSize = false,
                BackColor = Theme.CardBack,
                ForeColor = Theme.TextPrimary,
                Font = Font,
                TabIndex = 0,
                TabStop = true
            };
            _inner.TextChanged += (_, _) => {
                OnTextChanged(EventArgs.Empty);
                Invalidate();
            };
            _inner.GotFocus += (_, _) => Invalidate();
            _inner.LostFocus += (_, _) => Invalidate();
            _inner.MouseEnter += (_, _) => UpdateHover(PointToClient(Cursor.Position));
            _inner.MouseLeave += (_, _) => UpdateHover(PointToClient(Cursor.Position));
            _inner.KeyUp += (_, _) => Invalidate();
            _inner.MouseDown += (_, _) => Invalidate();
            Controls.Add(_inner);
            LayoutInner();
        }

        [AllowNull]
        public override string Text
        {
            get => _inner.Text;
            set => _inner.Text = value ?? string.Empty;
        }

        private float DpiScale => DeviceDpi > 0 ? DeviceDpi / 96f : 1f;

        private int Px(float logical) => (int)Math.Round(logical * DpiScale);

        public string[] Lines => _inner.Lines;

        public void AppendText(string text) => _inner.AppendText(text);

        private void UpdateHover(Point p)
        {
            var overScroll = ScrollVisible && ScrollHitRect.Contains(p);
            var overBorder = ClientRectangle.Contains(p);
            if (overScroll == _hoverScroll && overBorder == _hoverBorder)
                return;
            _hoverScroll = overScroll;
            _hoverBorder = overBorder;
            Cursor = overScroll ? Cursors.Default : Cursors.IBeam;
            Invalidate();
        }

        protected override void OnCreateControl()
        {
            base.OnCreateControl();
            LayoutInner();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            LayoutInner();
        }

        private void LayoutInner()
        {
            if (_inner == null)
                return;
            var w = Math.Max(10, Width - Px(PadLeft) - Px(PadRight));
            var h = Math.Max(10, Height - Px(PadTop) - Px(PadBottom));
            _inner.SetBounds(Px(PadLeft), Px(PadTop), w, h);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            _inner.Enabled = Enabled;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnFontChanged(EventArgs e)
        {
            if (_inner != null)
                _inner.Font = Font;
            Invalidate();
            base.OnFontChanged(e);
        }

        protected override void OnForeColorChanged(EventArgs e)
        {
            if (_inner != null)
                _inner.ForeColor = ForeColor;
            base.OnForeColorChanged(e);
        }

        protected override void OnBackColorChanged(EventArgs e)
        {
            if (_inner != null)
                _inner.BackColor = BackColor;
            base.OnBackColorChanged(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            _inner.Focus();
            base.OnGotFocus(e);
        }

        public new void Focus() => _inner.Focus();

        // ---------------------------------------------------------------- scrolling

        private int TotalLines()
        {
            if (!_inner.IsHandleCreated)
                return 1;
            return Math.Max(1, _inner.Lines.Length);
        }

        private int VisibleLines()
        {
            var lineH = Math.Max(1, Font.Height + 1);
            return Math.Max(1, _inner.ClientSize.Height / lineH);
        }

        private int FirstVisibleLine()
        {
            if (!_inner.IsHandleCreated)
                return 0;
            return Math.Max(0, SendMessage(_inner.Handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero).ToInt32());
        }

        private bool ScrollVisible => TotalLines() > VisibleLines();
        internal bool CanScroll => ScrollVisible;

        private int MaxFirstLine()
            => Math.Max(0, TotalLines() - VisibleLines());

        private Rectangle TrackRect
        {
            get {
                var top = Px(TrackTop);
                return new Rectangle(Width - Px(ThumbWidth) - Px(7), top, Math.Max(2, Px(ThumbWidth)), Math.Max(1, Height - top * 2));
            }
        }

        private Rectangle ScrollHitRect
            => new Rectangle(Width - Px(20), 0, Px(20), Height);

        private Rectangle ThumbRect
        {
            get {
                if (!ScrollVisible)
                    return Rectangle.Empty;
                var track = TrackRect;
                var total = TotalLines();
                var visible = VisibleLines();
                var thumbH = Math.Max(Px(ThumbMinHeight), (int)Math.Round(track.Height * (visible / (double)total)));
                thumbH = Math.Min(track.Height, thumbH);
                var maxFirst = MaxFirstLine();
                var first = Math.Clamp(FirstVisibleLine(), 0, maxFirst);
                var usable = Math.Max(0, track.Height - thumbH);
                var y = track.Top + (maxFirst == 0 ? 0 : (int)Math.Round(usable * (first / (double)maxFirst)));
                return new Rectangle(track.Left, y, track.Width, thumbH);
            }
        }

        private void SetFirstVisibleLine(int target)
        {
            if (!_inner.IsHandleCreated)
                return;
            target = Math.Clamp(target, 0, MaxFirstLine());
            var current = FirstVisibleLine();
            if (target == current)
                return;
            SendMessage(_inner.Handle, EM_LINESCROLL, IntPtr.Zero, (IntPtr)(target - current));
            Invalidate();
        }

        private void ScrollByLines(int deltaLines)
        {
            if (!ScrollVisible)
                return;
            SetFirstVisibleLine(FirstVisibleLine() + deltaLines);
        }

        internal void HandleMouseWheel(int delta)
        {
            if (!ScrollVisible || delta == 0)
                return;
            var steps = delta / System.Windows.Forms.SystemInformation.MouseWheelScrollDelta;
            if (steps == 0)
                steps = Math.Sign(delta);
            ScrollByLines(-steps * WheelLines);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Enabled && ScrollVisible) {
                HandleMouseWheel(e.Delta);
                if (e is HandledMouseEventArgs handled)
                    handled.Handled = true;
            }
            base.OnMouseWheel(e);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hoverBorder = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverBorder = false;
            if (!_dragging && !ScrollHitRect.Contains(PointToClient(Cursor.Position))) {
                _hoverScroll = false;
                Cursor = Cursors.IBeam;
            }
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging) {
                DragThumbTo(e.Y);
                return;
            }
            if (e.X >= ScrollHitRect.Left) {
                _hoverScroll = ScrollVisible;
                Cursor = _hoverScroll ? Cursors.Default : Cursors.IBeam;
            }
            else {
                _hoverScroll = false;
                Cursor = Cursors.IBeam;
            }
            Invalidate(ScrollHitRect);
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) {
                if (ScrollVisible && ScrollHitRect.Contains(e.Location)) {
                    var thumb = ThumbRect;
                    if (thumb.Contains(e.Location)) {
                        _dragging = true;
                        _dragOffset = e.Y - thumb.Top;
                        Capture = true;
                        Invalidate();
                    }
                    else {
                        var page = VisibleLines();
                        SetFirstVisibleLine(FirstVisibleLine() + (e.Y < thumb.Top ? -page : page));
                    }
                    return;
                }
                _inner.Focus();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragging) {
                _dragging = false;
                Capture = false;
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        private void DragThumbTo(int y)
        {
            if (!ScrollVisible)
                return;
            var track = TrackRect;
            var total = TotalLines();
            var visible = VisibleLines();
            var maxFirst = MaxFirstLine();
            var thumbH = Math.Max(Px(ThumbMinHeight), (int)Math.Round(track.Height * (visible / (double)total)));
            thumbH = Math.Min(track.Height, thumbH);
            var usable = Math.Max(1, track.Height - thumbH);
            var thumbTop = Math.Clamp(y - _dragOffset - track.Top, 0, usable);
            var target = (int)Math.Round(maxFirst * (thumbTop / (double)usable));
            SetFirstVisibleLine(target);
        }

        // ---------------------------------------------------------------- painting

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var s = DpiScale;

            var focused = Enabled && _inner.Focused;
            var borderColor = !Enabled ? Color.FromArgb(232, 233, 235)
                : focused ? Color.FromArgb(24, 24, 27)
                : _hoverBorder ? Color.FromArgb(172, 174, 178)
                : Color.FromArgb(214, 216, 219);
            var borderWidth = (focused ? 1.5f : 1f) * s;

            var r = new RectangleF(borderWidth / 2f, borderWidth / 2f, Width - borderWidth, Height - borderWidth);
            using (var path = Theme.RoundedRect(r, 9f * s)) {
                using var fill = new SolidBrush(Enabled ? BackColor : Color.FromArgb(250, 250, 250));
                g.FillPath(fill, path);
                using var pen = new Pen(borderColor, borderWidth);
                g.DrawPath(pen, path);
            }

            var thumb = ThumbRect;
            if (thumb.IsEmpty)
                return;
            var track = TrackRect;
            var thumbColor = !Enabled ? Color.FromArgb(224, 226, 228)
                : _dragging ? Color.FromArgb(17, 17, 17)
                : _hoverScroll ? Color.FromArgb(128, 130, 134)
                : Color.FromArgb(196, 198, 201);
            using (var trackBrush = new SolidBrush(Enabled ? Color.FromArgb(243, 243, 244) : Color.FromArgb(248, 248, 248)))
                g.FillRectangle(trackBrush, track.Left + s, track.Top, Math.Max(0, track.Width - 2 * s), track.Height);
            using var thumbPath = Theme.RoundedRect(new RectangleF(thumb.X, thumb.Y, thumb.Width, thumb.Height), thumb.Width / 2f);
            using var thumbBrush = new SolidBrush(thumbColor);
            g.FillPath(thumbBrush, thumbPath);
        }

        private sealed class InnerTextBox : TextBox
        {
            private readonly MonochromeTextArea _owner;

            public InnerTextBox(MonochromeTextArea owner)
            {
                _owner = owner;
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                if (_owner.Enabled) {
                    _owner.HandleMouseWheel(e.Delta);
                    return;
                }
                base.OnMouseWheel(e);
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                // EM_SETSEL (caret / selection moves) changes the visible first line.
                if (m.Msg == 0x00B1)
                    _owner.Invalidate();
            }
        }
    }
}
