using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace AetherPilot.Controls
{
    /// <summary>
    /// "伸缩标签" bottom navigation, ported to WinForms/GDI+ from a Canvas 2D prototype.
    ///  · Five entries, each with its own line symbol; the bar spans ~80% of the control width.
    ///  · Tapping an entry expands an ink-black pill label from its icon while the other four slots
    ///    (and the concave notch of the dock) give way with a slightly delayed spring.
    ///  · The selected icon reacts first, the dock & neighbours follow; widths settle with a small
    ///    under-damped overshoot.
    ///  · A collapsing label rounds into a floating mint key before sinking back into the dock.
    ///  · Press is taken from the visible icon position; releasing outside the control cancels;
    ///    mouse, touch (promoted to mouse by Windows) and keyboard (←/→/Home/End/1-5/Enter/Space)
    ///    all work; re-pressing the active entry still gives press feedback.
    /// </summary>
    internal sealed class PillNavBar : Control
    {
        private const int ItemCount = 5;
        private const float DockHeight = 58f;
        private const float PillHeight = 46f;
        private const float PadX = 6f;
        private const float MaxLift = 9f;
        private const float PressedScale = 0.86f;

        private sealed class Spring
        {
            public float X;
            public float V;
            public float Target;

            /// <summary>Semi-implicit Euler step of a damped spring: x'' = -k(x - target) - c·v.</summary>
            public void Step(float dt, float stiffness, float damping)
            {
                var accel = -stiffness * (X - Target) - damping * V;
                V += accel * dt;
                X += V * dt;
            }

            public bool Settled(float eps = 0.01f) => Math.Abs(X - Target) < eps && Math.Abs(V) < eps * 8f;
        }

        private readonly string[] _labels = { "Home", "Switches", "Pickup", "Options", "More" };
        private readonly float[] _textWidths = new float[ItemCount];
        private readonly Spring[] _width = new Spring[ItemCount];
        private readonly Spring[] _select = new Spring[ItemCount];
        private readonly Spring[] _press = new Spring[ItemCount];
        private readonly Spring _dent = new();
        private readonly Spring _dentAmount = new();
        private readonly Spring _pulse = new();

        private Font _labelFont = new("Segoe UI", 10F, FontStyle.Bold);
        private readonly System.Windows.Forms.Timer _animTimer = new();
        private readonly Stopwatch _clock = new();

        private int _selectedIndex = -1;
        private int _pressedIndex = -1;
        private int _hoverIndex = -1;
        private bool _pressActive;
        private bool _keyboardMode;
        private bool _layoutReady;
        private double _lastSec;

        public event EventHandler? SelectedIndexChanged;

        public PillNavBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Theme.WindowBack;
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PageTabList;
            Size = new Size(420, 92);

            for (var i = 0; i < ItemCount; i++) {
                _width[i] = new Spring { X = 48f };
                _select[i] = new Spring();
                _press[i] = new Spring { X = 1f, Target = 1f };
            }

            _animTimer.Interval = 15;
            _animTimer.Tick += OnAnimationTick;
            MeasureLabels();
            ApplyTargets();
        }

        /// <summary>Currently selected entry (0..4). Setting it animates and raises <see cref="SelectedIndexChanged"/>.</summary>
        public int SelectedIndex
        {
            get => _selectedIndex;
            set => Select(value);
        }

        public void SetLabels(string[] labels)
        {
            if (labels == null || labels.Length != ItemCount)
                return;
            for (var i = 0; i < ItemCount; i++)
                _labels[i] = string.IsNullOrWhiteSpace(labels[i]) ? _labels[i] : labels[i];
            MeasureLabels();
            SnapToTargets();
            Invalidate();
        }

        /// <summary>Selects an entry; same entry gives a press pulse instead.</summary>
        public void Select(int index)
        {
            if (index < 0 || index >= ItemCount)
                return;
            if (index == _selectedIndex) {
                TriggerPulse();
                return;
            }

            _selectedIndex = index;
            ApplyTargets();
            StartAnimation();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        /// <summary>Selects without animation / event, used for the initial state.</summary>
        public void ResetSelection(int index)
        {
            if (index < 0 || index >= ItemCount)
                return;
            _selectedIndex = index;
            _pressedIndex = -1;
            ApplyTargets();
            SnapToTargets();
            Invalidate();
        }

        private void MeasureLabels()
        {
            for (var i = 0; i < ItemCount; i++) {
                var size = TextRenderer.MeasureText(_labels[i], _labelFont, new Size(1000, 100), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                _textWidths[i] = size.Width;
            }
        }

        private float DockWidth => Math.Min(Math.Max(200f, Width * 0.8f), Width - 16f);

        private RectangleF DockRectangle()
        {
            var w = DockWidth;
            var x = (Width - w) / 2f;
            var y = Height - DockHeight - 12f;
            return new RectangleF(x, y, w, DockHeight);
        }

        private void GetTargetWidths(out float selectedWidth, out float regularWidth)
        {
            var inner = DockWidth - PadX * 2f;
            var textIndex = _selectedIndex >= 0 ? _selectedIndex : 0;
            var pill = 46f + 8f + _textWidths[textIndex] + 18f;
            var maxPill = Math.Max(96f, inner - 4f * 42f);
            selectedWidth = Math.Clamp(pill, 88f, maxPill);
            regularWidth = (inner - selectedWidth) / (ItemCount - 1f);
        }

        private void ApplyTargets()
        {
            GetTargetWidths(out var selW, out var regW);
            for (var i = 0; i < ItemCount; i++) {
                _width[i].Target = i == _selectedIndex ? selW : regW;
                _select[i].Target = i == _selectedIndex ? 1f : 0f;
            }
            _dentAmount.Target = _selectedIndex >= 0 ? 1f : 0f;
            _dent.Target = _selectedIndex >= 0 ? ItemCenterX(_selectedIndex, out _) : DockRectangle().X + DockWidth / 2f;
        }

        private void SnapToTargets()
        {
            for (var i = 0; i < ItemCount; i++) {
                _width[i].X = _width[i].Target;
                _width[i].V = 0f;
                _select[i].X = _select[i].Target;
                _select[i].V = 0f;
                _press[i].X = 1f;
                _press[i].V = 0f;
                _press[i].Target = 1f;
            }
            _dentAmount.X = _dentAmount.Target;
            _dentAmount.V = 0f;
            _dent.X = _dent.Target;
            _dent.V = 0f;
            _pulse.X = 0f;
            _pulse.V = 0f;
            _layoutReady = true;
            _animTimer.Stop();
        }

        private float ItemCenterX(int index, out float width)
        {
            var dock = DockRectangle();
            var inner = dock.Width - PadX * 2f;
            var sum = 0f;
            for (var i = 0; i < ItemCount; i++)
                sum += Math.Max(30f, _width[i].X);
            var factor = sum > 0f ? inner / sum : 1f;
            var x = dock.X + PadX;
            for (var i = 0; i < index; i++)
                x += Math.Max(30f, _width[i].X) * factor;
            width = Math.Max(30f, _width[index].X) * factor;
            return x + width / 2f;
        }

        private (RectangleF Dock, float[] Lefts, float[] Widths) ComputeLayout()
        {
            var dock = DockRectangle();
            var lefts = new float[ItemCount];
            var widths = new float[ItemCount];
            if (!_layoutReady) {
                var slot = (dock.Width - PadX * 2f) / ItemCount;
                for (var i = 0; i < ItemCount; i++) {
                    lefts[i] = dock.X + PadX + i * slot;
                    widths[i] = slot;
                }
                return (dock, lefts, widths);
            }

            var inner = dock.Width - PadX * 2f;
            var sum = 0f;
            for (var i = 0; i < ItemCount; i++)
                sum += Math.Max(30f, _width[i].X);
            var factor = sum > 0f ? inner / sum : 1f;
            var x = dock.X + PadX;
            for (var i = 0; i < ItemCount; i++) {
                var w = Math.Max(30f, _width[i].X) * factor;
                lefts[i] = x;
                widths[i] = w;
                x += w;
            }
            return (dock, lefts, widths);
        }

        // ---------------------------------------------------------------- animation

        private void StartAnimation()
        {
            if (!_animTimer.Enabled) {
                _clock.Restart();
                _lastSec = 0;
                _animTimer.Start();
            }
        }

        private void OnAnimationTick(object? sender, EventArgs e)
        {
            var now = _clock.Elapsed.TotalSeconds;
            var dt = (float)Math.Clamp(now - _lastSec, 0.001, 0.05);
            _lastSec = now;

            var steps = Math.Max(1, (int)Math.Ceiling(dt / (1f / 240f)));
            var h = dt / steps;
            for (var s = 0; s < steps; s++)
                StepPhysics(h);

            Invalidate();
            if (AllSettled())
                _animTimer.Stop();
        }

        private void StepPhysics(float h)
        {
            for (var i = 0; i < ItemCount; i++) {
                // expanding label springs faster than the neighbours that shrink out of its way,
                // so the icon reacts first and the neighbours / dock give way a touch later
                var expanding = _width[i].Target > _width[i].X;
                _width[i].Step(h, expanding ? 520f : 330f, expanding ? 29f : 30f);
                _select[i].Step(h, 380f, 24f);

                if (i == _pressedIndex && _pressActive) {
                    _press[i].X = PressedScale;
                    _press[i].V = 0f;
                }
                else {
                    _press[i].Step(h, 560f, 26f);
                }
            }

            if (_pressedIndex < 0) {
                // lifted off the bar: release the remaining press springs so they bounce back
            }

            _dent.Step(h, 185f, 21f);
            _dentAmount.Step(h, 300f, 24f);
            _pulse.Step(h, 260f, 13f);
        }

        private bool AllSettled()
        {
            for (var i = 0; i < ItemCount; i++) {
                if (!_width[i].Settled(0.05f) || !_select[i].Settled(0.002f))
                    return false;
                if (i != _pressedIndex && !_press[i].Settled(0.003f))
                    return false;
            }
            if (_pressedIndex >= 0 && _pressActive)
                return _dent.Settled(0.05f) && _dentAmount.Settled(0.002f) && _pulse.Settled(0.002f);
            return _dent.Settled(0.05f) && _dentAmount.Settled(0.002f) && _pulse.Settled(0.002f);
        }

        private void TriggerPulse()
        {
            _pulse.V += 7.0f;
            _press[_selectedIndex].X = PressedScale;
            _press[_selectedIndex].V = 0f;
            StartAnimation();
            Invalidate();
        }

        // ---------------------------------------------------------------- input

        private int HitTest(Point p)
        {
            var layout = ComputeLayout();
            var dock = layout.Dock;
            var lefts = layout.Lefts;
            var widths = layout.Widths;
            var top = dock.Y - MaxLift - 4f;
            var bottom = dock.Bottom + 4f;
            if (p.Y < top || p.Y > bottom)
                return -1;

            for (var i = 0; i < ItemCount; i++) {
                if (p.X >= lefts[i] && p.X <= lefts[i] + widths[i])
                    return i;
            }

            // small tolerance around the nearest visible icon
            var best = -1;
            var bestDist = 26f;
            for (var i = 0; i < ItemCount; i++) {
                var c = lefts[i] + widths[i] / 2f;
                var d = Math.Abs(p.X - c);
                if (d < bestDist) {
                    bestDist = d;
                    best = i;
                }
            }
            return best;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;

            Focus();
            _keyboardMode = false;
            var index = HitTest(e.Location);
            if (index < 0)
                return;

            _pressedIndex = index;
            _pressActive = true;
            _press[index].X = PressedScale;
            _press[index].V = 0f;
            if (index == _selectedIndex)
                _pulse.V += 4.5f; // re-pressing the active entry still gives feedback
            Capture = true;
            StartAnimation();
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var hover = HitTest(e.Location);
            var changed = hover != _hoverIndex;
            _hoverIndex = hover;

            if (_pressedIndex >= 0) {
                var active = ClientRectangle.Contains(e.Location) && HitTest(e.Location) == _pressedIndex;
                if (active != _pressActive) {
                    _pressActive = active;
                    if (active) {
                        _press[_pressedIndex].X = PressedScale;
                        _press[_pressedIndex].V = 0f;
                    }
                    else {
                        _press[_pressedIndex].Target = 1f;
                    }
                }
                changed = true;
            }
            else {
                Cursor = hover >= 0 ? Cursors.Hand : Cursors.Default;
            }

            if (changed)
                Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || _pressedIndex < 0)
                return;

            var index = _pressedIndex;
            var inside = ClientRectangle.Contains(e.Location) && HitTest(e.Location) == index;
            _pressedIndex = -1;
            _pressActive = false;
            Capture = false;
            _press[index].Target = 1f;
            _press[index].V = 0f;

            if (inside) {
                if (index != _selectedIndex)
                    Select(index);
                else
                    _pulse.V += 4.5f; // second tap on the active entry: label nudges
            }

            _hoverIndex = HitTest(e.Location);
            StartAnimation();
            Invalidate();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && _pressedIndex >= 0) {
                // e.g. released outside the control / Alt+Tab: cancel
                _press[_pressedIndex].Target = 1f;
                _press[_pressedIndex].V = 0f;
                _pressedIndex = -1;
                _pressActive = false;
                StartAnimation();
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverIndex = -1;
            if (_pressedIndex >= 0 && _pressActive) {
                _pressActive = false;
                _press[_pressedIndex].Target = 1f;
                StartAnimation();
            }
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            var key = keyData & Keys.KeyCode;
            if (key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.Enter or Keys.Space)
                return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_selectedIndex < 0)
                return;

            _keyboardMode = true;
            var handled = true;
            switch (e.KeyCode) {
                case Keys.Left:
                case Keys.Up:
                    Select(Math.Max(0, _selectedIndex - 1));
                    break;
                case Keys.Right:
                case Keys.Down:
                    Select(Math.Min(ItemCount - 1, _selectedIndex + 1));
                    break;
                case Keys.Home:
                    Select(0);
                    break;
                case Keys.End:
                    Select(ItemCount - 1);
                    break;
                case Keys.Enter:
                case Keys.Space:
                    TriggerPulse();
                    break;
                case Keys.D1:
                case Keys.NumPad1:
                    Select(0);
                    break;
                case Keys.D2:
                case Keys.NumPad2:
                    Select(1);
                    break;
                case Keys.D3:
                case Keys.NumPad3:
                    Select(2);
                    break;
                case Keys.D4:
                case Keys.NumPad4:
                    Select(3);
                    break;
                case Keys.D5:
                case Keys.NumPad5:
                    Select(4);
                    break;
                default:
                    handled = false;
                    break;
            }

            if (handled) {
                e.Handled = true;
                Invalidate();
            }
        }

        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            Invalidate();
        }

        protected override void OnLeave(EventArgs e)
        {
            base.OnLeave(e);
            _keyboardMode = false;
            Invalidate();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            var old = _labelFont;
            _labelFont = new Font(Font.FontFamily, 10F, FontStyle.Bold);
            old?.Dispose();
            MeasureLabels();
            if (_selectedIndex >= 0) {
                ApplyTargets();
                SnapToTargets();
            }
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_selectedIndex >= 0 && _layoutReady) {
                ApplyTargets();
                SnapToTargets();
            }
            Invalidate();
        }

        // ---------------------------------------------------------------- painting

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(BackColor);

            if (Width < 60 || Height < 40)
                return;

            var dock = DockRectangle();
            var radius = DockHeight / 2f;

            // concave cradle under the active pill, springing after the icon
            var dentCenter = _dent.X;
            float selectedW = 0f;
            if (_selectedIndex >= 0)
                selectedW = _width[_selectedIndex].X;
            else
                selectedW = DockWidth / 6f;
            var dentHalf = Math.Clamp(selectedW / 2f + 7f, 22f, dock.Width / 2f - radius - 4f);
            var dentDepth = 9f * Math.Clamp(_dentAmount.X, 0f, 1.25f);
            var minCenter = dock.X + radius + dentHalf + 2f;
            var maxCenter = dock.Right - radius - dentHalf - 2f;
            if (minCenter <= maxCenter)
                dentCenter = Math.Clamp(dentCenter, minCenter, maxCenter);
            else
                dentCenter = dock.X + dock.Width / 2f;

            Theme.DrawSoftShadow(g, dock, radius, 6);
            using (var dockPath = BuildDockPath(dock, radius, dentCenter, dentHalf, dentDepth))
            using (var fill = new SolidBrush(Theme.DockBack)) {
                g.FillPath(fill, dockPath);
                using var border = new Pen(Theme.DockBorder, 1f);
                g.DrawPath(border, dockPath);
            }

            var layout = ComputeLayout();
            var lefts = layout.Lefts;
            var widths = layout.Widths;
            var dockCenterY = dock.Y + dock.Height / 2f;

            // 1) resting ink symbols on the dock
            for (var i = 0; i < ItemCount; i++) {
                var p = Math.Clamp(_select[i].X, 0f, 1f);
                var alpha = 1f - Math.Clamp(p * 2.4f, 0f, 1f);
                if (alpha <= 0.01f)
                    continue;

                var active = i == _hoverIndex || i == _pressedIndex;
                var baseColor = active ? Theme.Ink : Theme.TextSecondary;
                var color = Theme.WithAlpha(baseColor, alpha * (active ? 1f : 0.92f));
                var scale = _press[i].X;
                if (i == _selectedIndex)
                    scale *= 1f + _pulse.X * 0.07f;
                var size = 24f * scale;
                var center = new PointF(lefts[i] + widths[i] / 2f, dockCenterY);
                DrawGlyph(g, i, center, size, color, 2f, Theme.DockBack);
            }

            // 2) floating pills / mint keys (drawn on top of the dock)
            for (var i = 0; i < ItemCount; i++) {
                var p = _select[i].X;
                if (p <= 0.02f)
                    continue;

                var clamped = Math.Clamp(p, 0f, 1.3f);
                var lift = Math.Clamp(clamped, 0f, 1.25f);
                var colorT = Math.Clamp((clamped - 0.35f) / 0.45f, 0f, 1f);
                var pillColor = Theme.Blend(Theme.Accent, Theme.Ink, colorT);
                var glyphColor = Theme.Blend(Theme.Ink, Theme.Accent, colorT);
                var alpha = Math.Clamp(p * 3.5f, 0f, 1f);

                var w = widths[i];
                var h = PillHeight + _pulse.X * 1.4f * (i == _selectedIndex ? 1f : 0f);
                var cx = lefts[i] + w / 2f;
                var cy = dockCenterY - MaxLift * lift;
                var rect = new RectangleF(cx - (w - 1f) / 2f, cy - h / 2f, Math.Max(38f, w - 1f), h);
                var pillRadius = h / 2f;

                if (colorT > 0.05f)
                    DrawPillShadow(g, rect, pillRadius, colorT * alpha);

                using (var path = Theme.RoundedRect(rect, pillRadius)) {
                    using (var brush = new SolidBrush(Theme.WithAlpha(pillColor, alpha)))
                        g.FillPath(brush, path);

                    if (colorT > 0.2f) {
                        using var rim = new Pen(Color.FromArgb((int)(18 * colorT * alpha), 255, 255, 255), 1f);
                        g.DrawPath(rim, path);
                    }

                    // symbol inside the pill, pressed / pulsed with the icon
                    var scale = _press[i].X;
                    if (i == _selectedIndex)
                        scale *= 1f + _pulse.X * 0.09f;
                    var glyphCenter = new PointF(rect.X + PillHeight / 2f, rect.Y + h / 2f);
                    DrawGlyph(g, i, glyphCenter, 24f * scale, Theme.WithAlpha(glyphColor, alpha), 2f, pillColor);

                    // label: expands out to the right of the icon once there is room
                    var textAlpha = Math.Clamp((p - 0.52f) / 0.42f, 0f, 1f);
                    if (textAlpha > 0.02f) {
                        var textColor = Theme.Blend(pillColor, Color.FromArgb(246, 252, 248), textAlpha);
                        textColor = Theme.WithAlpha(textColor, alpha);
                        g.SetClip(path);
                        var textRect = new Rectangle((int)(rect.X + PillHeight - 2f), (int)rect.Y, (int)(rect.Width - PillHeight + 2f - 10f), (int)h);
                        TextRenderer.DrawText(g, _labels[i], _labelFont, textRect, textColor,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                            TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                        g.ResetClip();
                    }
                }
            }

            // 3) keyboard focus cue around the active entry
            if (Focused && ShowFocusCues && _keyboardMode && _selectedIndex >= 0) {
                var focusRect = new RectangleF(lefts[_selectedIndex] - 1f, dock.Y - MaxLift + 2f, widths[_selectedIndex] + 2f, DockHeight + 7f);
                using var focusPath = Theme.RoundedRect(focusRect, focusRect.Height / 2f);
                using var focusPen = new Pen(Theme.WithAlpha(Theme.Ink, 0.55f), 1.4f) { DashStyle = DashStyle.Dash };
                g.DrawPath(focusPen, focusPath);
            }
        }

        private static void DrawPillShadow(Graphics g, RectangleF rect, float radius, float strength)
        {
            strength = Math.Clamp(strength, 0f, 1f);
            for (var i = 5; i >= 1; i--) {
                var alpha = (int)(14f * strength * (1f - i / 6f));
                if (alpha <= 0)
                    continue;
                var r = RectangleF.Inflate(rect, i * 0.8f, i * 0.8f);
                r.Offset(0, i * 0.65f);
                using var p = Theme.RoundedRect(r, radius + i * 0.5f);
                using var b = new SolidBrush(Color.FromArgb(alpha, 10, 18, 14));
                g.FillPath(b, p);
            }
        }

        private static GraphicsPath BuildDockPath(RectangleF r, float radius, float dentCenter, float dentHalf, float dentDepth)
        {
            var path = new GraphicsPath();
            var d = radius * 2f;
            var straightLeft = r.X + radius;
            var straightRight = r.Right - radius;

            path.AddArc(r.X, r.Y, d, d, 180, 90);

            if (dentDepth > 0.05f) {
                var start = Math.Clamp(dentCenter - dentHalf, straightLeft + 1f, straightRight - 2f);
                var end = Math.Clamp(dentCenter + dentHalf, start + 1f, straightRight - 1f);
                path.AddLine(straightLeft, r.Y, start, r.Y);
                var pull = Math.Max(4f, dentHalf * 0.45f);
                path.AddBezier(
                    new PointF(start, r.Y),
                    new PointF(start + pull, r.Y + dentDepth * 1.35f),
                    new PointF(end - pull, r.Y + dentDepth * 1.35f),
                    new PointF(end, r.Y));
                path.AddLine(end, r.Y, straightRight, r.Y);
            }
            else {
                path.AddLine(straightLeft, r.Y, straightRight, r.Y);
            }

            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // ---------------------------------------------------------------- symbols

        /// <summary>Draws one of the five line symbols in a 24x24 design box centred on <paramref name="center"/>.</summary>
        private static void DrawGlyph(Graphics g, int index, PointF center, float size, Color color, float stroke, Color backdrop)
        {
            if (color.A <= 2 || size <= 1f)
                return;

            var f = size / 24f;
            var state = g.Save();
            g.TranslateTransform(center.X - 12f * f, center.Y - 12f * f);
            g.ScaleTransform(f, f);

            // keep the visual stroke width constant (2 px) regardless of the scale
            var penWidth = stroke / f;
            using var pen = new Pen(color, penWidth) {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };

            switch (index) {
                case 0: // home — house
                    g.DrawLines(pen, new[] { new PointF(3.6f, 11.4f), new PointF(12f, 4.6f), new PointF(20.4f, 11.4f) });
                    g.DrawLines(pen, new[] {
                        new PointF(5.8f, 9.9f), new PointF(5.8f, 19.4f), new PointF(18.2f, 19.4f), new PointF(18.2f, 9.9f)
                    });
                    g.DrawLines(pen, new[] {
                        new PointF(10f, 19.4f), new PointF(10f, 14f), new PointF(14f, 14f), new PointF(14f, 19.4f)
                    });
                    break;

                case 1: // switches — two rails with knobs
                    g.DrawLine(pen, 4f, 8f, 20f, 8f);
                    g.DrawLine(pen, 4f, 16f, 20f, 16f);
                    DrawKnob(g, new PointF(9f, 8f), 2.7f, pen, color, backdrop);
                    DrawKnob(g, new PointF(15f, 16f), 2.7f, pen, color, backdrop);
                    break;

                case 2: // pickup — four-point sparkle with a companion dot
                    using (var sparkle = new GraphicsPath()) {
                        sparkle.AddBezier(12f, 3.2f, 13.5f, 10.4f, 13.5f, 10.4f, 20.8f, 12f);
                        sparkle.AddBezier(20.8f, 12f, 13.5f, 13.6f, 13.5f, 13.6f, 12f, 20.8f);
                        sparkle.AddBezier(12f, 20.8f, 10.5f, 13.6f, 10.5f, 13.6f, 3.2f, 12f);
                        sparkle.AddBezier(3.2f, 12f, 10.5f, 10.4f, 10.5f, 10.4f, 12f, 3.2f);
                        g.DrawPath(pen, sparkle);
                    }
                    using (var dot = new SolidBrush(color))
                        g.FillEllipse(dot, 18.1f, 4.1f, 2.1f, 2.1f);
                    break;

                case 3: // options — isometric cube
                    g.DrawLines(pen, new[] {
                        new PointF(12f, 3.2f), new PointF(20f, 7.6f), new PointF(20f, 16.4f),
                        new PointF(12f, 20.8f), new PointF(4f, 16.4f), new PointF(4f, 7.6f), new PointF(12f, 3.2f)
                    });
                    g.DrawLines(pen, new[] { new PointF(4f, 7.6f), new PointF(12f, 12f), new PointF(20f, 7.6f) });
                    g.DrawLine(pen, 12f, 12f, 12f, 20.8f);
                    break;

                default: // more — person
                    g.DrawEllipse(pen, 12f - 3.5f, 8.3f - 3.5f, 7f, 7f);
                    using (var shoulders = new GraphicsPath()) {
                        shoulders.AddBezier(4.8f, 20.2f, 4.8f, 15.3f, 8.2f, 13.7f, 12f, 13.7f);
                        shoulders.AddBezier(12f, 13.7f, 15.8f, 13.7f, 19.2f, 15.3f, 19.2f, 20.2f);
                        g.DrawPath(pen, shoulders);
                    }
                    break;
            }

            g.Restore(state);
        }

        private static void DrawKnob(Graphics g, PointF center, float radius, Pen pen, Color color, Color backdrop)
        {
            using (var fill = new SolidBrush(backdrop))
                g.FillEllipse(fill, center.X - radius, center.Y - radius, radius * 2f, radius * 2f);
            g.DrawEllipse(pen, center.X - radius, center.Y - radius, radius * 2f, radius * 2f);
            using var dot = new SolidBrush(color);
            g.FillEllipse(dot, center.X - 1f, center.Y - 1f, 2f, 2f);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                _animTimer.Dispose();
                _labelFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
