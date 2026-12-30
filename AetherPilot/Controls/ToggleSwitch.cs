using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace AetherPilot.Controls
{
    /// <summary>
    /// Apple-style capsule switch (owner-drawn <see cref="CheckBox"/>), GDI+ port of the reference
    /// "26-switch-apple / 极简苹果开关" (effect.js + viewer.js), strictly in black / white / neutral greys.
    ///  · Track: 560×280 design units (2:1 capsule); thumb 236 tall (≈84 % of track), 22 padding.
    ///  · Press: the whole switch scales down 1.8 % while the thumb stretches (easeOutCubic → +52 units)
    ///    away from its anchor edge; a soft ripple grows around the thumb centre.
    ///  · Release: a damped spring (stiffness 380, damping 25) carries the thumb, using the reference's
    ///    linear-superposition event stream so rapid taps keep both position and velocity continuous.
    ///  · After landing: decaying stretch (e^-15t·42) + whole-switch settle bounce (e^-13t·sin 28t) + an
    ///    expanding ripple ring; the track colour cross-fades grey → ink with smoothstep(0.05, 0.85).
    ///  · Programmatic / data-binding changes snap instantly; mouse hold-ramp (110 ms), click, and
    ///    keyboard Space (85 ms press ramp) all run through the same spring.
    /// </summary>
    internal sealed class ToggleSwitch : CheckBox
    {
        private sealed class SpringEvent
        {
            public double Press;
            public double Snap;
            public int To;
        }

        // reference geometry (design units)
        private const float TrackW = 560f;
        private const float TrackH = 280f;
        private const float TrackR = 140f;
        private const float ThumbH = 236f;
        private const float PadX = 22f;
        private const float Stiffness = 380f;
        private const float Damping = 25f;

        private static readonly Color OffTop = Color.FromArgb(206, 208, 212);
        private static readonly Color OffMid = Color.FromArgb(222, 224, 228);
        private static readonly Color OffBot = Color.FromArgb(231, 233, 236);
        private static readonly Color OffTopHover = Color.FromArgb(198, 200, 204);
        private static readonly Color OffMidHover = Color.FromArgb(214, 216, 220);
        private static readonly Color OffBotHover = Color.FromArgb(224, 226, 230);
        private static readonly Color OnTop = Color.FromArgb(13, 14, 17);
        private static readonly Color OnMid = Color.FromArgb(28, 30, 34);
        private static readonly Color OnBot = Color.FromArgb(48, 51, 57);

        private readonly List<SpringEvent> _events = new();
        private readonly System.Windows.Forms.Timer _animTimer = new();
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private float _rawBase;          // settled position: 0 = off, 1 = on
        private bool _suppress;          // true while this control flips Checked itself
        private bool _hover;

        private bool _pressActive;       // finger / key currently holding the switch
        private double _pressStart;
        private float _pressDur = 0.11f;
        private int _pressTo;
        private double _queuedSnap = -1; // keyboard press commits after 85 ms

        public Color AccentColor { get; set; } = Theme.Accent;
        public Color TrackOffColor { get; set; } = Theme.TrackOff;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AutoSize = false;
            BackColor = Color.Transparent;
            ForeColor = Theme.TextPrimary;
            Text = string.Empty;
            Size = new Size(46, 24);
            Cursor = Cursors.Hand;

            _animTimer.Interval = 15;
            _animTimer.Tick += OnAnimationTick;
        }

        private double Now => _clock.Elapsed.TotalSeconds;

        private void EnsureTimer()
        {
            if (!_animTimer.Enabled)
                _animTimer.Start();
        }

        // ---------------------------------------------------------------- state / spring

        private static float SpringEval(double dt, float stiffness = Stiffness, float damping = Damping)
        {
            if (dt <= 0)
                return 0f;
            var w0 = MathF.Sqrt(stiffness);
            var zeta = damping / (2f * MathF.Sqrt(stiffness));
            if (zeta < 1f) {
                var wd = w0 * MathF.Sqrt(1f - zeta * zeta);
                var env = MathF.Exp(-zeta * w0 * (float)dt);
                return 1f - env * (MathF.Cos(wd * (float)dt) + (zeta * w0 / wd) * MathF.Sin(wd * (float)dt));
            }
            var envO = MathF.Exp(-w0 * (float)dt);
            return 1f - envO * (1f + w0 * (float)dt);
        }

        private float EvalRaw(double t)
        {
            var pos = _rawBase;
            for (var i = 0; i < _events.Count; i++) {
                var ev = _events[i];
                if (t >= ev.Snap)
                    pos += (ev.To == 1 ? 1f : -1f) * SpringEval(t - ev.Snap);
            }
            return pos;
        }

        private void CommitFlip(int to, double pressStart, double snap)
        {
            _events.Add(new SpringEvent { Press = pressStart, Snap = snap, To = to });
            PruneEvents(snap);
            SetCheckedInternal(to == 1);
            EnsureTimer();
            Invalidate();
        }

        private void PruneEvents(double t)
        {
            // paired cleanup of fully settled (to:1, to:0) events, like the reference viewer
            while (_events.Count >= 4 && _events[0].To == 1 && _events[1].To == 0 && t - _events[1].Snap > 3.2) {
                _events.RemoveAt(0);
                _events.RemoveAt(0);
            }
            while (_events.Count > 12) {
                _events.RemoveAt(0);
                _events.RemoveAt(0);
            }
        }

        private void SetCheckedInternal(bool value)
        {
            _suppress = true;
            try {
                Checked = value;
            }
            finally {
                _suppress = false;
            }
        }

        private void SnapToChecked()
        {
            _pressActive = false;
            _queuedSnap = -1;
            _events.Clear();
            _rawBase = Checked ? 1f : 0f;
            _animTimer.Stop();
        }

        private void OnAnimationTick(object? sender, EventArgs e)
        {
            var t = Now;
            if (_pressActive && _queuedSnap >= 0 && t >= _queuedSnap) {
                var to = _pressTo;
                var start = _pressStart;
                _pressActive = false;
                _queuedSnap = -1;
                CommitFlip(to, start, t);
            }

            Invalidate();

            if (!_pressActive && _queuedSnap < 0) {
                var settled = _events.Count == 0 || t - _events[^1].Snap > 2.2;
                if (settled) {
                    if (_events.Count > 0) {
                        _rawBase = Checked ? 1f : 0f;
                        _events.Clear();
                    }
                    _animTimer.Stop();
                    Invalidate();
                }
            }
        }

        // ---------------------------------------------------------------- CheckBox plumbing

        protected override void OnCheckedChanged(EventArgs e)
        {
            base.OnCheckedChanged(e);
            if (_suppress)
                return;
            // programmatic / data-binding change: jump to the new pose without animation
            SnapToChecked();
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled)
                SnapToChecked();
            base.OnEnabledChanged(e);
            Invalidate();
        }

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

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (!Enabled || e.Button != MouseButtons.Left) {
                base.OnMouseDown(e);
                return;
            }

            Focus();
            _queuedSnap = -1;
            _pressActive = true;
            _pressStart = Now;
            _pressDur = 0.11f;
            _pressTo = Checked ? 0 : 1; // preview flips on release, like the reference pendingEvent
            Capture = true;
            EnsureTimer();
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !_pressActive) {
                base.OnMouseUp(e);
                return;
            }

            var to = _pressTo;
            var start = _pressStart;
            var inside = ClientRectangle.Contains(e.Location);
            _pressActive = false;
            _queuedSnap = -1;
            Capture = false;

            if (inside) {
                CommitFlip(to, start, Now);
            }
            else {
                EnsureTimer(); // let any decaying ripple finish, no state change
                Invalidate();
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && _pressActive) {
                _pressActive = false;
                _queuedSnap = -1;
                Invalidate();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space && Enabled) {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (!_pressActive) {
                    var t = Now;
                    _pressActive = true;
                    _pressStart = t;
                    _pressDur = 0.085f; // reference queueFlip: 85 ms press before snap
                    _pressTo = Checked ? 0 : 1;
                    _queuedSnap = t + 0.085;
                    EnsureTimer();
                    Invalidate();
                }
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space) {
                e.Handled = true;
                return;
            }
            base.OnKeyUp(e);
        }

        // ---------------------------------------------------------------- painting

        private static float Clamp(float x, float a = 0f, float b = 1f) => x < a ? a : x > b ? b : x;
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Smoothstep(float a, float b, float x)
        {
            var u = Clamp((x - a) / MathF.Max(1e-9f, b - a));
            return u * u * (3f - 2f * u);
        }
        private static float EaseOutCubic(float x) { var u = Clamp(x); var v = 1f - u; return 1f - v * v * v; }
        private static float EaseOutQuart(float x) { var u = Clamp(x); var v = 1f - u; return 1f - v * v * v * v; }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            var g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            var parentBack = ResolveParentBackColor();
            using (var back = new SolidBrush(parentBack))
                g.FillRectangle(back, ClientRectangle);

            if (Width < 12 || Height < 8)
                return;

            var s = MathF.Min((Width - 2f) / TrackW, (Height - 2f) / TrackH);
            if (s <= 0.0001f)
                return;

            var t = Now;
            var rawOn = EvalRaw(t);
            var hitDt = -1f;
            var hasHit = false;
            for (var i = 0; i < _events.Count; i++) {
                if (t >= _events[i].Snap) {
                    hasHit = true;
                    hitDt = (float)(t - _events[i].Snap);
                }
            }

            var pressP = _pressActive ? Clamp((float)((t - _pressStart) / MathF.Max(0.03f, _pressDur))) : 0f;
            var onT = Smoothstep(0.05f, 0.85f, Clamp(rawOn));
            var pressStretch = _pressActive
                ? EaseOutCubic(pressP) * 52f
                : (hasHit ? MathF.Max(0f, MathF.Exp(-hitDt * 15f) * 42f) : 0f);
            var pressScale = _pressActive
                ? 1f - 0.018f * EaseOutCubic(pressP)
                : (hasHit ? 1f + 0.016f * MathF.Exp(-hitDt * 13f) * MathF.Sin(hitDt * 28f) : 1f);

            var thumbW = ThumbH + pressStretch;
            var thumbX = -TrackW / 2f + PadX + rawOn * ((TrackW - PadX * 2f) - thumbW);
            var trackRect = new RectangleF(-TrackW / 2f, -TrackH / 2f, TrackW, TrackH);

            var state = g.Save();
            g.TranslateTransform(Width / 2f, Height / 2f);
            g.ScaleTransform(s * pressScale, s * pressScale);

            // ---- track drop shadow (neutral; deepens as the switch turns on)
            SoftShadow(g, trackRect, TrackR, 48f, 0f, 24f, Lerp(0.14f, 0.26f, onT));

            // ---- track gradient: cool light grey → ink black
            var offTop = _hover ? OffTopHover : OffTop;
            var offMid = _hover ? OffMidHover : OffMid;
            var offBot = _hover ? OffBotHover : OffBot;
            var top = Theme.Blend(offTop, OnTop, onT);
            var mid = Theme.Blend(offMid, OnMid, onT);
            var bot = Theme.Blend(offBot, OnBot, onT);
            using (var trackPath = Theme.RoundedRect(trackRect, TrackR)) {
                using (var fill = VerticalBrush(trackRect, new[] { top, mid, bot }, new[] { 0f, 0.55f, 1f }))
                    g.FillPath(fill, trackPath);

                // inner rim shading (clipped to the capsule, like the reference)
                var clip = g.Save();
                g.SetClip(trackPath, CombineMode.Intersect);
                var rimOuter = RectangleF.Inflate(trackRect, 4f, 4f);
                using (var rimPath = Theme.RoundedRect(rimOuter, TrackR + 4f))
                using (var rimPen = new Pen(Color.FromArgb(41, 0, 0, 0), 14f))
                    g.DrawPath(rimPen, rimPath);
                g.Restore(clip);
            }

            // ---- outer white hairline
            var highlightRect = new RectangleF(-TrackW / 2f + 1f, -TrackH / 2f + 1f, TrackW - 2f, TrackH - 2f);
            using (var hlPath = Theme.RoundedRect(highlightRect, TrackR - 1f))
            using (var hlPen = new Pen(Color.FromArgb(173, 255, 255, 255), 2f))
                g.DrawPath(hlPen, hlPath);

            // ---- state glyphs inside the track: white bar when ON, grey ring when OFF
            if (onT > 0.01f) {
                var barRect = new RectangleF(-TrackW / 2f + 128f, -32f, 10f, 64f);
                using var barPath = Theme.RoundedRect(barRect, 5f);
                using var barBrush = new SolidBrush(Color.FromArgb((int)MathF.Round(0.55f * onT * 255f), 255, 255, 255));
                g.FillPath(barBrush, barPath);
            }
            if (onT < 0.99f) {
                using var ringPen = new Pen(Color.FromArgb((int)MathF.Round(0.34f * (1f - onT) * 255f), 0x7A, 0x7D, 0x84), 9f);
                g.DrawEllipse(ringPen, TrackW / 2f - 134f - 27f, -27f, 54f, 54f);
            }

            // ---- thumb: soft shadow + glossy white capsule
            var thumbRect = new RectangleF(thumbX, -ThumbH / 2f, thumbW, ThumbH);
            var shadowOffX = Lerp(4f, -4f, Clamp(rawOn));
            SoftShadow(g, thumbRect, ThumbH / 2f, 32f, shadowOffX, 14f, 0.24f);

            using (var thumbPath = Theme.RoundedRect(thumbRect, ThumbH / 2f))
            using (var kn = VerticalBrush(thumbRect,
                       new[] { Color.FromArgb(255, 255, 255, 255), Color.FromArgb(247, 248, 250), Color.FromArgb(233, 235, 239) },
                       new[] { 0f, 0.72f, 1f }))
                g.FillPath(kn, thumbPath);

            var rimRect = new RectangleF(thumbX + 3f, -ThumbH / 2f + 3f, thumbW - 6f, ThumbH - 6f);
            var rimGradRect = new RectangleF(0f, -ThumbH / 2f, 10f, ThumbH);
            using (var rimPath = Theme.RoundedRect(rimRect, (ThumbH - 6f) / 2f))
            using (var rimBrush = VerticalBrush(rimGradRect,
                       new[] { Color.FromArgb(250, 255, 255, 255), Color.FromArgb(31, 255, 255, 255), Color.FromArgb(15, 0, 0, 0) },
                       new[] { 0f, 0.35f, 1f }))
            using (var rimPen = new Pen(rimBrush, 3f))
                g.DrawPath(rimPen, rimPath);

            // ---- ripple around the thumb centre
            var rippleCx = thumbX + thumbW * 0.5f;
            var ink = Color.FromArgb(20, 22, 26);
            if (_pressActive) {
                var r = Lerp(50f, 24f, EaseOutCubic(pressP));
                var alpha = Smoothstep(0f, 0.25f, pressP) * 0.50f;
                using (var pen = new Pen(Theme.WithAlpha(ink, 0.72f * alpha), 3.2f))
                    g.DrawEllipse(pen, rippleCx - r, -r, r * 2f, r * 2f);
                using (var fill = new SolidBrush(Theme.WithAlpha(ink, alpha * 0.22f * 0.5f)))
                    g.FillEllipse(fill, rippleCx - r, -r, r * 2f, r * 2f);
            }
            else if (hasHit && hitDt < 0.30f) {
                var u = hitDt / 0.30f;
                var r = Lerp(24f, 92f, EaseOutQuart(u));
                var alpha = (1f - u) * (1f - u) * 0.40f;
                using var pen = new Pen(Theme.WithAlpha(ink, 0.72f * alpha), Lerp(3.8f, 1f, u));
                g.DrawEllipse(pen, rippleCx - r, -r, r * 2f, r * 2f);
            }

            g.Restore(state);

            // ---- disabled veil & keyboard focus cue (screen space)
            if (!Enabled) {
                var pxRect = TrackScreenRect(s, pressScale);
                using var veilPath = Theme.RoundedRect(pxRect, pxRect.Height / 2f);
                using var veil = new SolidBrush(Color.FromArgb(150, parentBack));
                g.FillPath(veil, veilPath);
            }

            if (Focused && ShowFocusCues) {
                var focusRect = new Rectangle(1, 1, Width - 3, Height - 3);
                ControlPaint.DrawFocusRectangle(g, focusRect);
            }
        }

        private RectangleF TrackScreenRect(float s, float pressScale)
        {
            var w = TrackW * s * pressScale;
            var h = TrackH * s * pressScale;
            return new RectangleF((Width - w) / 2f, (Height - h) / 2f, w, h);
        }

        private static LinearGradientBrush VerticalBrush(RectangleF rect, Color[] colors, float[] positions)
        {
            var brush = new LinearGradientBrush(new RectangleF(rect.X, rect.Y, rect.Width, MathF.Max(1f, rect.Height)),
                colors[0], colors[^1], 90f);
            if (colors.Length > 2)
                brush.InterpolationColors = new ColorBlend { Colors = colors, Positions = positions };
            return brush;
        }

        private static void SoftShadow(Graphics g, RectangleF rect, float radius, float blur, float offX, float offY, float alpha)
        {
            const int depth = 6;
            for (var i = depth; i >= 1; i--) {
                var u = i / (float)depth;
                var inflate = blur * u * 0.55f;
                var r = RectangleF.Inflate(rect, inflate, inflate);
                r.Offset(offX, offY * (0.5f + 0.5f * u));
                var a = (int)MathF.Round(255f * Math.Clamp(alpha * 0.24f * (1f - 0.6f * u), 0f, 1f));
                if (a <= 0)
                    continue;
                using var p = Theme.RoundedRect(r, radius + inflate);
                using var b = new SolidBrush(Color.FromArgb(a, 0, 0, 0));
                g.FillPath(b, p);
            }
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
            }
            base.Dispose(disposing);
        }
    }
}
