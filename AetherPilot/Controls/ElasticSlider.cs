using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace AetherPilot.Controls
{
    /// <summary>
    /// "橡皮筋" elastic slider — GDI+ port of reference 33-slider-elastic (effect.js drawSL02_RubberBand + mount physics),
    /// strictly monochrome (ink / white / neutral greys).
    ///  · Track spans 254 design units (base pill 286), thumb is a white pearl; the slot pill + two dots fade in as tension rises.
    ///  · Dragging past either end rubber-bands: thumb position follows 0.279·(1-e^(-5.8·|out|)), the track thins
    ///    (18.9 → 5.3), the thumb stretches horizontally (1 + 0.639·taut) and flattens vertically, while the fill turns
    ///    to the "over-range" grey, the badge floats up and turns into an outlined white marker and a dashed limit line
    ///    plus the limit label fade in.
    ///  · Release (or a keyboard / programmatic change): a 570 / 16.3 spring pulls the bobbin back with bounce; the
    ///    thumb & rubber band wobble with impulse·e^(-9t)·sin(36t), and the badge hops.
    ///  · Pointer capture, click-anywhere-to-jump, arrow keys (±1 step, Shift ±10), PageUp/Down, Home/End, wheel ignored.
    /// </summary>
    internal sealed class ElasticSlider : Control
    {
        private const float BaseW = 286f;
        private const float LimL = -BaseW / 2f + 16f;   // -127
        private const float LimR = BaseW / 2f - 16f;    //  127
        private const float Span = LimR - LimL;         //  254
        private const float MaxL = 71f;
        private const float MaxR = 74f;
        private const float OverLimit = 0.279f;

        private readonly System.Windows.Forms.Timer _animTimer = new();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private Font _badgeFont = new("Segoe UI", 9F, FontStyle.Bold);
        private Font _limitFont = new("Segoe UI", 8F, FontStyle.Regular);

        private int _min = 1;
        private int _max = 1000;

        private double _current;       // quantized target 0..1
        private double _stateValue;    // rendered bobbin position (may overshoot 0..1)
        private double _velocity;
        private bool _down;
        private double _age = 3;
        private int _impulse;
        private double _spring;
        private double _lastSec;
        private float _time;

        private float _k = 0.68f;

        public event EventHandler? ValueChanged;

        public ElasticSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.Slider;
            Size = new Size(352, 110);

            _animTimer.Interval = 15;
            _animTimer.Tick += OnTick;
            UpdateMetrics();
        }

        // ---------------------------------------------------------------- public API (data-binding friendly)

        public int Minimum
        {
            get => _min;
            set { _min = value; if (_max <= _min) _max = _min + 1; UpdateMetrics(); Invalidate(); }
        }

        public int Maximum
        {
            get => _max;
            set { _max = Math.Max(value, _min + 1); UpdateMetrics(); Invalidate(); }
        }

        public int Value
        {
            get => ValueFromNorm(_current);
            set => SetValueCore(value, animate: true, emit: true);
        }

        /// <summary>Target value changed from drag / keyboard / binding; returns true when the integer value moved.</summary>
        private bool SetValueCore(int value, bool animate, bool emit)
        {
            value = Math.Clamp(value, _min, _max);
            var before = Value;
            var next = (value - _min) / (double)(_max - _min);
            if (Math.Abs(next - _current) < 1e-12)
                return false;

            _current = next;
            if (animate && !_down) {
                Hit(value > before ? 1 : -1);
                EnsureTimer();
            }
            else if (!animate) {
                _stateValue = _current;
                _velocity = 0;
                if (!_down) { _age = 3; _spring = 0; _impulse = 0; }
            }
            Invalidate();
            if (emit)
                ValueChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        private int ValueFromNorm(double norm)
            => Math.Clamp(_min + (int)Math.Round(Math.Clamp(norm, 0, 1) * (_max - _min)), _min, _max);

        // ---------------------------------------------------------------- physics

        private double Now => _clock.Elapsed.TotalSeconds;

        private void EnsureTimer()
        {
            if (!_animTimer.Enabled) {
                _lastSec = Now;
                _animTimer.Start();
            }
        }

        private void Hit(int dir)
        {
            _age = 0;
            _impulse = dir < 0 ? -1 : dir > 0 ? 1 : 0;
            _spring = 0;
            _time = 0;
        }

        private static double Ht(double dt, double freq, double damp)
            => dt > 0 ? Math.Exp(-damp * dt) * Math.Sin(freq * dt) : 0;

        private void OnTick(object? sender, EventArgs e)
        {
            var now = Now;
            var dt = _lastSec > 0 ? Math.Clamp(now - _lastSec, 0.001, 0.052) : 1.0 / 60.0;
            _lastSec = now;
            _time += (float)dt;
            _age += dt;
            _spring = _impulse == 0 ? 0 : _impulse * Ht(_age, 36.0, 9.0);

            if (!_down) {
                var steps = (int)Math.Ceiling(dt * 240.0);
                var h = dt / steps;
                for (var i = 0; i < steps; i++) {
                    var distance = _current - _stateValue;
                    _velocity += (distance * 570.0 - _velocity * 16.3) * h;
                    _stateValue += _velocity * h;
                }
                if (Math.Abs(_current - _stateValue) < 25e-5 && Math.Abs(_velocity) < 6e-3) {
                    _stateValue = _current;
                    _velocity = 0;
                }
            }

            Invalidate();

            var settled = !_down &&
                          Math.Abs(_current - _stateValue) < 1e-4 &&
                          Math.Abs(_velocity) < 6e-3 &&
                          _age > 0.85;
            if (settled) {
                _animTimer.Stop();
                _age = 3;
                _spring = 0;
                _impulse = 0;
                Invalidate();
            }
        }

        // ---------------------------------------------------------------- pointer / keyboard

        private double RawAt(Point p)
            => 0.5 + (p.X - Width / 2f) / (_k * Span);

        private void ApplyPointer(Point p, bool first)
        {
            var raw = RawAt(p);
            var clamped = Math.Clamp(raw, 0.0, 1.0);
            var steps = _max - _min;
            var quantized = Math.Round(clamped * steps) / steps;
            var value = ValueFromNorm(quantized);
            var changed = value != Value;
            if (changed) {
                _current = quantized;
            }

            var outOf = raw - Math.Clamp(raw, 0.0, 1.0);
            _stateValue = Math.Abs(outOf) > 1e-9
                ? clamped + Math.Sign(outOf) * OverLimit * (1.0 - Math.Exp(-Math.Abs(outOf) * 5.8))
                : _current;

            if (changed)
                ValueChanged?.Invoke(this, EventArgs.Empty);

            EnsureTimer();
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left)
                return;
            Focus();
            _down = true;
            _velocity = 0;
            _impulse = 0;
            _spring = 0;
            Capture = true;
            ApplyPointer(e.Location, true);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_down && (e.Button & MouseButtons.Left) != 0)
                ApplyPointer(e.Location, false);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !_down)
                return;
            _down = false;
            Capture = false;
            ReleaseSpring();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && _down) {
                _down = false;
                ReleaseSpring();
            }
        }

        private void ReleaseSpring()
        {
            if (Math.Abs(_stateValue - _current) > 1e-9) {
                _velocity = 0;
                Hit(_stateValue < 0 ? 1 : -1);
            }
            else {
                _age = 0;
                _impulse = 0;
                _spring = 0;
            }
            EnsureTimer();
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            var key = keyData & Keys.KeyCode;
            if (key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown)
                return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            var span = _max - _min;
            var step = Math.Max(1, (int)Math.Round(span / 200.0)); // ≈ 5 FPS for 1..1000
            if (e.Shift) step *= 10;
            var jump = Math.Max(step, (int)Math.Round(span / 10.0)); // ≈ 100 FPS
            var v = Value;
            int next;
            switch (e.KeyCode) {
                case Keys.Left:
                case Keys.Down: next = v - step; break;
                case Keys.Right:
                case Keys.Up: next = v + step; break;
                case Keys.PageDown: next = v - jump; break;
                case Keys.PageUp: next = v + jump; break;
                case Keys.Home: next = _min; break;
                case Keys.End: next = _max; break;
                default: return;
            }
            e.Handled = true;
            SetValueCore(next, animate: true, emit: true);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateMetrics();
            Invalidate();
        }

        private void UpdateMetrics()
        {
            _k = MathF.Max(0.12f, (Width - 6f) / 508f);
            var dpi = DeviceDpi > 0 ? DeviceDpi : 96f;
            var oldB = _badgeFont;
            var oldL = _limitFont;
            _badgeFont = new Font("Segoe UI", MathF.Max(6f, 17.7f * _k * 72f / dpi), FontStyle.Bold, GraphicsUnit.Point);
            _limitFont = new Font("Segoe UI", MathF.Max(5.5f, 15.5f * _k * 72f / dpi), FontStyle.Regular, GraphicsUnit.Point);
            oldB.Dispose();
            oldL.Dispose();
        }

        // ---------------------------------------------------------------- helpers

        private static float Clamp(float x, float a = 0f, float b = 1f) => x < a ? a : x > b ? b : x;
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Smoothstep(float e0, float e1, float x)
        {
            var u = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
            return u * u * (3f - 2f * u);
        }

        private static void AddQuadBezier(GraphicsPath path, PointF p0, PointF c, PointF p1)
        {
            var c1 = new PointF(p0.X + (c.X - p0.X) * 2f / 3f, p0.Y + (c.Y - p0.Y) * 2f / 3f);
            var c2 = new PointF(p1.X + (c.X - p1.X) * 2f / 3f, p1.Y + (c.Y - p1.Y) * 2f / 3f);
            path.AddBezier(p0, c1, c2, p1);
        }

        // ---------------------------------------------------------------- painting

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var parentBack = ResolveParentBackColor();
            using (var back = new SolidBrush(parentBack))
                g.FillRectangle(back, ClientRectangle);

            if (Width < 40 || Height < 30)
                return;

            var k = _k;
            var ox = Width / 2f;
            var oy = Height - 48f * k - 4f;
            var tx = LimL + (float)_stateValue * Span;
            var leftPull = MathF.Min(tx - LimL, 0f);
            var rightPull = MathF.Max(tx - LimR, 0f);
            var bowY = (float)_spring * 17f;
            var popY = -(float)Math.Abs(_spring) * 16f;
            var leftOver = MathF.Max(0f, -leftPull);
            var rightOver = MathF.Max(0f, rightPull);
            var leftRatio = Clamp(leftOver / MaxL);
            var rightRatio = Clamp(rightOver / MaxR);
            var taut = MathF.Max(leftRatio, rightRatio);
            var stretchMag = MathF.Max(leftOver, rightOver);
            var trackH = 18.9f - 13.6f * taut;
            var leftX = MathF.Min(tx, -BaseW / 2f + leftPull);
            var rightX = MathF.Max(tx, BaseW / 2f + rightPull);
            var overLeft = leftOver > 4f;
            var overRight = rightOver > 4f;
            var over = tx < LimL - 0.5f || tx > LimR + 0.5f;

            var state = g.Save();
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(k, k);

            // ---- taut slot pill + dots behind the track
            if (taut > 1e-3f) {
                var slotRect = new RectangleF(-BaseW / 2f, -9.4f, BaseW, 18.8f);
                using (var slotPath = Theme.RoundedRect(slotRect, 9.4f)) {
                    using (var fill = new SolidBrush(Color.FromArgb((int)(255 * 0.10f * taut), 0, 0, 0)))
                        g.FillPath(fill, slotPath);
                    using var pen = new Pen(Color.FromArgb((int)(255 * 0.16f * taut), 0, 0, 0), 1.1f);
                    g.DrawPath(pen, slotPath);
                }
                using var dotBrush = new SolidBrush(Color.FromArgb((int)(255 * 0.33f * taut), 20, 22, 26));
                g.FillEllipse(dotBrush, -127f - 4.2f, -4.2f, 8.4f, 8.4f);
                g.FillEllipse(dotBrush, 127f - 4.2f, -4.2f, 8.4f, 8.4f);
            }

            // ---- base track (quadratic rubber band with soft neutral shadow)
            using (var trackPath = new GraphicsPath()) {
                AddQuadBezier(trackPath, new PointF(leftX, 0f), new PointF((leftX + rightX) / 2f, bowY), new PointF(rightX, 0f));
                using (var pen = new Pen(Color.FromArgb((int)(255 * 0.10f), 0, 0, 0), trackH + 5.5f) {
                           StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawPath(pen, trackPath);
                using (var pen = new Pen(Color.FromArgb(0xC2, 0xC4, 0xC9), trackH) {
                           StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawPath(pen, trackPath);
            }

            // ---- fill (ink gradient; grey gradient when over-range)
            var anchor0 = -BaseW / 2f;
            var fillX0 = MathF.Min(anchor0, tx);
            var fillX1 = MathF.Max(anchor0 + 8f, tx);
            using (var fillPath = new GraphicsPath()) {
                AddQuadBezier(fillPath, new PointF(fillX0, 0f), new PointF((fillX0 + fillX1) / 2f, bowY * 0.9f), new PointF(fillX1, 0f));
                var gradRect = new RectangleF(fillX0 - 1f, -trackH, MathF.Max(2f, fillX1 - fillX0 + 2f), trackH * 2f);
                using var brush = new LinearGradientBrush(gradRect,
                    over ? Color.FromArgb(0x4E, 0x51, 0x58) : Color.FromArgb(0x11, 0x12, 0x15),
                    over ? Color.FromArgb(0x24, 0x26, 0x2A) : Color.FromArgb(0x35, 0x38, 0x3F),
                    0f);
                using var pen = new Pen(brush, trackH) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawPath(pen, fillPath);
            }

            // ---- dashed limit line + square marker for the over-range side
            if (overLeft) {
                var a = Smoothstep(4f, 18f, leftOver);
                using var pen = new Pen(Color.FromArgb((int)(255 * 0.75f * a), 24, 26, 30), 1.6f) {
                    DashPattern = new[] { 4f, 4f }, DashCap = DashCap.Round
                };
                g.DrawLine(pen, LimL, -25f, LimL, 25f);
            }
            if (overRight) {
                var a = Smoothstep(4f, 18f, rightOver);
                using var pen = new Pen(Color.FromArgb((int)(255 * 0.75f * a), 24, 26, 30), 1.6f) {
                    DashPattern = new[] { 4f, 4f }, DashCap = DashCap.Round
                };
                g.DrawLine(pen, LimR, -25f, LimR, 25f);
            }

            // ---- thumb (white pearl, squashed / stretched by taut, wobbling on release)
            var thumbState = g.Save();
            g.TranslateTransform(tx, bowY * 0.48f);
            var sx = 1f + taut * 0.639f;
            var snap = (float)_spring;
            g.ScaleTransform(sx - 0.159f * snap, 1f / MathF.Pow(sx, 0.87f) + 0.16f * snap);
            DrawPearl(g, 22.8f + (_down ? 1f : 0f));

            // keyboard focus ring
            if (Focused && ShowFocusCues) {
                using var fpen = new Pen(Color.FromArgb(110, 0, 0, 0), 1.6f) { DashStyle = DashStyle.Dot };
                g.DrawEllipse(fpen, -26f, -26f, 52f, 52f);
            }
            g.Restore(thumbState);

            // ---- value badge (screen-space text, pill in design space)
            var badgeText = ValueFromNorm(Math.Clamp(_stateValue, 0.0, 1.0)).ToString();
            var textPx = TextRenderer.MeasureText(badgeText, _badgeFont, new Size(2000, 200),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            var badgeW = MathF.Max(46f, textPx.Width / k + 24f);
            var badgeSc = 1f + stretchMag * 8e-4f;
            var badgeCx = Clamp(tx, -192f, 192f);
            var badgeCy = -57f + popY;
            var badgeRect = new RectangleF(badgeCx - badgeW * badgeSc / 2f, badgeCy - 15f * badgeSc, badgeW * badgeSc, 30f * badgeSc);
            using (var badgePath = Theme.RoundedRect(badgeRect, 15f * badgeSc)) {
                if (over) {
                    using var fill = new SolidBrush(Color.White);
                    g.FillPath(fill, badgePath);
                    using var pen = new Pen(Color.FromArgb(0x18, 0x19, 0x1C), 1.5f);
                    g.DrawPath(pen, badgePath);
                }
                else {
                    using var fill = new SolidBrush(Color.FromArgb(0x18, 0x19, 0x1C));
                    g.FillPath(fill, badgePath);
                }
            }

            // ---- text pass in screen space
            g.ResetTransform();

            void DrawCentered(string text, Font font, float designCx, float designCy, Color color)
            {
                var size = TextRenderer.MeasureText(text, font, new Size(2000, 200), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                var x = (int)MathF.Round(ox + designCx * k - size.Width / 2f);
                var y = (int)MathF.Round(oy + designCy * k - size.Height / 2f);
                TextRenderer.DrawText(g, text, font, new Point(x, y), color,
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            DrawCentered(badgeText, _badgeFont, badgeCx, badgeCy,
                over ? Color.FromArgb(0x18, 0x19, 0x1C) : Color.White);

            if (overLeft) {
                var a = Smoothstep(4f, 18f, leftOver);
                DrawCentered(_min.ToString(), _limitFont, LimL, 39f, Theme.WithAlpha(Color.FromArgb(0x18, 0x19, 0x1C), 0.93f * a));
            }
            if (overRight) {
                var a = Smoothstep(4f, 18f, rightOver);
                DrawCentered(_max.ToString(), _limitFont, LimR, 39f, Theme.WithAlpha(Color.FromArgb(0x18, 0x19, 0x1C), 0.93f * a));
            }

            g.Restore(state);
        }

        private static void DrawPearl(Graphics g, float radius)
        {
            var scale = radius / 23f;
            var state = g.Save();
            g.ScaleTransform(scale, scale);

            // soft neutral drop shadow
            using (var s1 = new SolidBrush(Color.FromArgb(26, 0, 0, 0)))
                g.FillEllipse(s1, -24.2f, -20.2f, 48.4f, 48.4f);
            using (var s2 = new SolidBrush(Color.FromArgb(20, 0, 0, 0)))
                g.FillEllipse(s2, -25.4f, -23.2f, 50.8f, 50.8f);

            // outer rim (light grey bevel)
            var outerRect = new RectangleF(-23f, -23f, 46f, 46f);
            using (var outerBrush = new LinearGradientBrush(outerRect, Color.FromArgb(0xFA, 0xFA, 0xFB), Color.FromArgb(0xC9, 0xCC, 0xD2), 90f))
                g.FillEllipse(outerBrush, outerRect);
            using (var rimPen = new Pen(Color.FromArgb(36, 0, 0, 0), 0.5f))
                g.DrawEllipse(rimPen, outerRect);

            // inner glossy disc
            var innerRect = new RectangleF(-21.7f, -22.6f, 43.4f, 43.4f);
            using (var innerBrush = new LinearGradientBrush(innerRect, Color.White, Color.FromArgb(0xE6, 0xE8, 0xEC), 90f))
                g.FillEllipse(innerBrush, innerRect);

            // top-left highlight arc
            using (var arcPen = new Pen(Color.FromArgb(255, 255, 255, 255), 1.25f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(arcPen, -20.1f, -21f, 40.2f, 40.2f, -146f, 125f);

            // center ink dot
            using (var ink = new SolidBrush(Color.FromArgb(0x17, 0x18, 0x1C)))
                g.FillEllipse(ink, -3.6f, -0.75f - 3.6f, 7.2f, 7.2f);

            g.Restore(state);
        }

        private Color ResolveParentBackColor()
        {
            for (var parent = Parent; parent != null; parent = parent.Parent) {
                if (parent.BackColor.A == 255)
                    return parent.BackColor;
            }
            return SystemColors.Control;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                _animTimer.Stop();
                _animTimer.Dispose();
                _badgeFont.Dispose();
                _limitFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
