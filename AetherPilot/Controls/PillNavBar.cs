using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace AetherPilot.Controls
{
    /// <summary>
    /// "伸缩标签" bottom navigation — WinForms/GDI+ port of the reference Canvas 2D source (37-nav-label / effect.js, style 01).
    /// Strict monochrome: white dock, charcoal-to-black pill label with white symbol + name, dark grey resting symbols.
    ///  · Four entries with reference geometric line glyphs (house, bookmark, compass, person).
    ///  · The selected slot widens while the other three shrink; total width is constant.
    ///  · The pill is a clip window: the label is revealed out of the pill right of the icon as the pill grows.
    ///  · Travel uses the reference smoothstep timing (0.194 s + 0.032 s per slot) and lands with a damped
    ///    ring wave (sin(13h)·e^(-5.6h)) that wobbles the icon and breathes the pill; tapping again gives a 59 ms
    ///    pulse plus the reference focus halo.
    ///  · Press selects the icon under the visible pointer (hit test uses the live slot widths); releasing farther
    ///    than 148 design units or outside the control cancels and travels back to the committed entry.
    ///  · Mouse, touch (promoted to mouse) and keyboard (←/→/↑/↓ wrap, Home/End, 1–4, Enter/Space, Esc) all work.
    /// </summary>
    internal sealed class PillNavBar : Control
    {
        private const int ItemCount = 4;

        // reference design units (stage 1440×1080, dock 1166×228 at the centre)
        private const float DockW = 1166f;
        private const float DockH = 228f;
        private const float DockR = 116f;
        private const float InnerW = 1122f;      // 1166 - 2 * 22
        private const float PillH = 170f;
        private const float PillR = 85f;
        private const float PulseT = 60f / 128f; // ≈ 0.46875 s ring pulse

        private static readonly Color IconRest = Color.FromArgb(0x34, 0x38, 0x43);
        private static readonly Color PillTop = Color.FromArgb(0x31, 0x34, 0x3A);
        private static readonly Color PillBottom = Color.FromArgb(0x0D, 0x0F, 0x12);
        private static readonly Color TextWhite = Color.White;

        private sealed class Motion
        {
            public int Index;
            public float StartV;
            public float GoalV;
            public float[] StartWidths = Array.Empty<float>();
            public float[] StartWeights = Array.Empty<float>();
            public float Elapsed;
            public float Length;
            public bool Repeat;
            public int Dir;
        }

        private readonly string[] _labels = { "Home", "Pickup", "Options", "More" };
        // entry → reference glyph id: 0 house, 3 bookmark, 1 compass, 4 person
        private static readonly int[] GlyphIds = { 0, 3, 1, 4 };
        private readonly float[] _textWidthDesign = new float[ItemCount];
        private readonly float[] _pillBase = new float[ItemCount];     // pill width at rest for each entry
        private readonly float[] _slotSelected = new float[ItemCount]; // slot width when that entry is selected

        private readonly float[] _weights = new float[ItemCount];
        private readonly float[] _widths = new float[ItemCount];

        private readonly System.Windows.Forms.Timer _animTimer = new();
        private readonly Stopwatch _clock = new();
        private Font _labelFont = new("Segoe UI", 12F, FontStyle.Bold);

        private float _scale = 0.29f;
        private int _current;
        private int _preview;
        private int _tap;
        private Motion? _motion;
        private float _v;
        private float _h = 3f;
        private float _ring;
        private float _hit;
        private float _flow;
        private int _dir;
        private double _lastSec;
        private float _time; // design seconds for glyph idle details
        private bool _layoutReady;

        private int _gestureSlot = -1;
        private Point _gestureDown;
        private bool _keyboardMode;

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

            _animTimer.Interval = 15;
            _animTimer.Tick += OnAnimationTick;
            UpdateMetrics();
        }

        /// <summary>Currently committed entry (0..3). Setting it travels there and raises <see cref="SelectedIndexChanged"/>.</summary>
        public int SelectedIndex
        {
            get => _current;
            set => Select(value);
        }

        public void SetLabels(string[] labels)
        {
            if (labels == null || labels.Length != ItemCount)
                return;
            for (var i = 0; i < ItemCount; i++)
                if (!string.IsNullOrWhiteSpace(labels[i]))
                    _labels[i] = labels[i];
            UpdateMetrics();
            Rest(_current < 0 ? 0 : _current);
            Invalidate();
        }

        /// <summary>Programmatic / keyboard selection: travels to the entry (fast pulse when already there).</summary>
        public void Select(int index)
        {
            if (index < 0 || index >= ItemCount)
                return;
            var before = _current;
            _current = index;
            Travel(index, repeat: true);
            if (index != before)
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Selects without animation / event, used for the initial state.</summary>
        public void ResetSelection(int index)
        {
            if (index < 0 || index >= ItemCount)
                return;
            _current = index;
            Rest(index);
            Invalidate();
        }

        // ---------------------------------------------------------------- layout / metrics

        private void UpdateMetrics()
        {
            // The nav spans ~81% of the window width, but never grows taller than its strip: once the window is
            // wider than the default 420px client, the dock is capped by the control height and stays centred.
            var scaleByWidth = (Width * 0.81f) / DockW;
            var scaleByHeight = Math.Max(0.18f, (Height - 10f) / DockH);
            _scale = Math.Min(scaleByWidth, scaleByHeight);
            if (_scale <= 0.001f)
                _scale = 0.29f;

            var dpi = DeviceDpi > 0 ? DeviceDpi : 96f;
            var pt = Math.Max(6f, 59f * _scale * 72f / dpi);
            var old = _labelFont;
            _labelFont = new Font(Font.FontFamily, pt, FontStyle.Bold);
            old?.Dispose();

            for (var i = 0; i < ItemCount; i++) {
                var px = TextRenderer.MeasureText(_labels[i], _labelFont, new Size(4000, 400),
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
                _textWidthDesign[i] = px / _scale;
                // 69: label starts 69 units right of the icon; min 351 mirrors the reference 2-character label
                var basePill = Math.Max(351f, 69f + _textWidthDesign[i] + 22f);
                _pillBase[i] = Math.Min(basePill, InnerW - (ItemCount - 1f) * 132f - 27f);
                _slotSelected[i] = _pillBase[i] + 27f;
            }
            _layoutReady = true;
        }

        private float[] LayoutFor(int selected)
        {
            var widths = new float[ItemCount];
            var regular = (InnerW - _slotSelected[selected]) / (ItemCount - 1f);
            for (var i = 0; i < ItemCount; i++)
                widths[i] = i == selected ? _slotSelected[i] : regular;
            return widths;
        }

        private static float[] OneHot(int index)
        {
            var w = new float[ItemCount];
            w[index] = 1f;
            return w;
        }

        private void Rest(int index)
        {
            _motion = null;
            _preview = index;
            _v = index;
            Array.Copy(OneHot(index), _weights, ItemCount);
            Array.Copy(LayoutFor(index), _widths, ItemCount);
            _tap = index;
            _h = 3f;
            _ring = 0f;
            _hit = 0f;
            _flow = 0f;
            _dir = 0;
            _animTimer.Stop();
        }

        /// <summary>Starts travelling toward <paramref name="index"/> from the current visible pose (interruptible).</summary>
        private void Travel(int index, bool repeat)
        {
            if (!_layoutReady) {
                UpdateMetrics();
                Rest(index);
                return;
            }

            _preview = index;
            _tap = index;
            var fromV = _v;
            var same = repeat && Math.Abs(index - fromV) < 0.001f;
            _motion = new Motion {
                Index = index,
                StartV = fromV,
                GoalV = index,
                StartWidths = (float[])_widths.Clone(),
                StartWeights = (float[])_weights.Clone(),
                Elapsed = 0f,
                Length = same ? 0.059f : 0.194f + 0.032f * Math.Abs(index - fromV),
                Repeat = same,
                Dir = Math.Sign(index - fromV)
            };
            _dir = _motion.Dir;
            StartAnimation();
            Invalidate();
        }

        private void StartAnimation()
        {
            if (!_animTimer.Enabled) {
                _clock.Restart();
                _lastSec = 0;
                _animTimer.Start();
            }
        }

        // ---------------------------------------------------------------- animation

        private void OnAnimationTick(object? sender, EventArgs e)
        {
            var now = _clock.Elapsed.TotalSeconds;
            var dt = (float)Math.Clamp(now - _lastSec, 0.0005, 0.064);
            _lastSec = now;
            _time += dt;

            var m = _motion;
            if (m == null) {
                _animTimer.Stop();
                return;
            }

            m.Elapsed += dt;
            var a = Sat(m.Elapsed / m.Length);
            var u = Ease(a);
            _h = (m.Elapsed - m.Length) / PulseT;
            _flow = m.Repeat ? 0f : MathF.Sin(MathF.PI * a);

            var targetWidths = LayoutFor(m.Index);
            for (var j = 0; j < ItemCount; j++) {
                _weights[j] = Mix(m.StartWeights[j], m.Index == j ? 1f : 0f, u);
                _widths[j] = Mix(m.StartWidths[j], targetWidths[j], u);
            }
            _v = Mix(m.StartV, m.GoalV, u);
            _dir = m.Dir;
            _tap = m.Index;
            _ring = Wave(_h, 13f, 5.6f);
            _hit = Bump(_h, 0f, 0.119f, 0.111f);

            Invalidate();

            if (_h > 1.45f) {
                Rest(m.Index);
                Invalidate();
            }
        }

        private static float Sat(float t) => Math.Clamp(t, 0f, 1f);
        private static float Mix(float a, float b, float t) => a + (b - a) * t;
        private static float Intv(float a, float b, float t) => Sat((t - a) / (b - a));
        private static float Sm(float a, float b, float t) { var u = Intv(a, b, t); return u * u * (3f - 2f * u); }
        private static float Ease(float t) => Sm(0f, 1f, t);
        private static float Out(float t) { var u = 1f - Sat(t); return 1f - u * u * u; }
        private static float Wave(float t, float w, float d) => t < 0f ? 0f : MathF.Sin(w * t) * MathF.Exp(-d * t);
        private static float Bump(float t, float mid, float lo, float hi) => MathF.Exp(-MathF.Pow((t - mid) / (t < mid ? lo : hi), 2f));

        // ---------------------------------------------------------------- hit testing / input

        private int HitTestSlot(Point p)
        {
            if (!_layoutReady)
                return Math.Clamp(_current, 0, ItemCount - 1);
            var xDesign = (p.X - Width / 2f) / _scale;
            var left = -InnerW / 2f;
            for (var j = 0; j < ItemCount; j++) {
                left += _widths[j];
                if (xDesign < left)
                    return j;
            }
            return ItemCount - 1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || _gestureSlot >= 0)
                return;

            Focus();
            _keyboardMode = false;
            var slot = HitTestSlot(e.Location);
            _gestureSlot = slot;
            _gestureDown = e.Location;
            Capture = true;

            // like the reference: the icon under the pointer answers immediately, even while another slide is running
            Travel(slot, repeat: true);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            // reference style 01 is not draggable: no selection changes while moving, only cancel-on-release
            if (_gestureSlot < 0)
                Cursor = Cursors.Hand;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || _gestureSlot < 0)
                return;

            var slot = _gestureSlot;
            _gestureSlot = -1;
            Capture = false;

            var dx = e.X - _gestureDown.X;
            var dy = e.Y - _gestureDown.Y;
            var maxTravel = 148f * _scale; // 148 design units, matching the reference gesture tolerance
            var inside = ClientRectangle.Contains(e.Location) && MathF.Sqrt(dx * dx + dy * dy) <= maxTravel;
            if (!inside) {
                CancelGesture();
                return;
            }

            Commit(slot);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && _gestureSlot >= 0) {
                _gestureSlot = -1;
                CancelGesture();
            }
        }

        private void CancelGesture()
        {
            // travel back to the committed entry from the current pose; no event
            Travel(_current, repeat: true);
        }

        private void Commit(int slot)
        {
            var before = _current;
            _current = slot;
            if (_preview != slot)
                Travel(slot, repeat: true);
            // else: the press already started the travel (or the 59 ms pulse when re-tapping the active entry)
            if (slot != before)
                SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            var key = keyData & Keys.KeyCode;
            if (key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.Enter or Keys.Space or Keys.Escape)
                return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            _keyboardMode = true;
            var handled = true;
            switch (e.KeyCode) {
                case Keys.Left:
                case Keys.Down:
                    Select(Mod(_current - 1, ItemCount));
                    break;
                case Keys.Right:
                case Keys.Up:
                    Select(Mod(_current + 1, ItemCount));
                    break;
                case Keys.Home:
                    Select(0);
                    break;
                case Keys.End:
                    Select(ItemCount - 1);
                    break;
                case Keys.Enter:
                case Keys.Space:
                    Select(_current); // 59 ms press pulse on the active entry
                    break;
                case Keys.Escape:
                    if (_gestureSlot >= 0) {
                        _gestureSlot = -1;
                        Capture = false;
                    }
                    Travel(_current, repeat: true);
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
                default:
                    handled = false;
                    break;
            }

            if (handled) {
                e.Handled = true;
                Invalidate();
            }
        }

        private static int Mod(int n, int m) => (n % m + m) % m;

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

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width > 0 && Height > 0) {
                UpdateMetrics();
                if (_motion == null)
                    Rest(_current);
            }
            Invalidate();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (_layoutReady) {
                UpdateMetrics();
                if (_motion == null)
                    Rest(_current);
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

            if (Width < 80 || Height < 40 || !_layoutReady)
                return;

            var s = _scale;
            var ox = Width / 2f;
            var oy = Height / 2f - 1f;

            // slots from animated widths (design units, relative to the dock centre)
            var lefts = new float[ItemCount];
            var widths = new float[ItemCount];
            var x = -InnerW / 2f;
            for (var j = 0; j < ItemCount; j++) {
                lefts[j] = x;
                widths[j] = _widths[j];
                x += _widths[j];
            }

            // 1) dock shadow (screen space, neutral grey)
            var dockScreen = new RectangleF(ox - DockW / 2f * s, oy - DockH / 2f * s, DockW * s, DockH * s);
            Theme.DrawSoftShadow(g, dockScreen, DockR * s, 6);

            // design-space drawing
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(s, s);

            DrawDock(g);

            // 2) black pill (painted underneath the dark glyph pass, like the reference)
            var to = Math.Clamp(_tap, 0, ItemCount - 1);
            var slotWeight = _weights[to];
            var pillW = _pillBase[to] + 37f * _flow + 27f * _ring;
            var pillCx = lefts[to] + widths[to] / 2f + 11f * _dir * _ring;
            var pillRect = new RectangleF(pillCx - pillW / 2f, -PillH / 2f, pillW, PillH);
            FillPill(g, pillRect);

            // 3) resting dark symbols (all entries)
            for (var j = 0; j < ItemCount; j++) {
                var wobble = _tap == j ? _ring : 0f;
                var px = lefts[j] + widths[j] / 2f - 82f * _weights[j];
                var py = -7f * wobble;
                var size = 96f + 4f * _weights[j] + 6f * wobble;
                DrawGlyph(g, GlyphIds[j % GlyphIds.Length], px, py, size, IconRest, _weights[j], _hit, wobble, _time);
            }

            // 4) clipped pass: pill gradient again + white symbols (label is drawn below in a screen-space clip)
            using (var pillPath = Theme.RoundedRect(pillRect, PillR)) {
                var saved = g.Save();
                g.SetClip(pillPath, CombineMode.Intersect);
                FillPill(g, pillRect);
                for (var j = 0; j < ItemCount; j++) {
                    var wobble = _tap == j ? _ring : 0f;
                    var px = lefts[j] + widths[j] / 2f - 82f * _weights[j];
                    var py = -7f * wobble;
                    var size = 96f + 4f * _weights[j] + 6f * wobble;
                    DrawGlyph(g, GlyphIds[j % GlyphIds.Length], px, py, size, TextWhite, _weights[j], _hit, wobble, _time);
                }
                g.Restore(saved);
            }

            // 5) tap focus halo around the pressed icon (reference focus())
            DrawFocusHalo(g, lefts, widths, to);

            // 6) label text: clipped to the pill in screen space so it is revealed out of the icon's side
            g.ResetTransform();
            var pillScreen = new RectangleF(ox + pillRect.X * s, oy + pillRect.Y * s, pillRect.Width * s, pillRect.Height * s);
            using (var pillClip = Theme.RoundedRect(pillScreen, pillScreen.Height / 2f)) {
                var savedClip = g.Save();
                g.SetClip(pillClip, CombineMode.Intersect);
                var labelAlpha = Sm(0.765f, 0.979f, slotWeight);
                if (labelAlpha > 0.02f) {
                    var tx = lefts[to] + widths[to] / 2f - 82f * _weights[to] + 69f;
                    var sx = ox + tx * s;
                    var fontPx = 59f * s;
                    var rectH = fontPx * 1.7f;
                    var rectW = Math.Max(10f, ox + (pillRect.Right - 14f) * s - sx);
                    // fade in by blending the text colour from the pill body toward white
                    var fadeCol = Theme.Blend(PillBottom, TextWhite, labelAlpha);
                    TextRenderer.DrawText(g, _labels[to], _labelFont,
                        new Rectangle((int)MathF.Round(sx), (int)MathF.Round(oy + 1f * s - rectH / 2f), (int)MathF.Ceiling(rectW), (int)MathF.Ceiling(rectH)),
                        fadeCol,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                        TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                }
                g.Restore(savedClip);
            }

            // 7) keyboard focus cue
            if (Focused && ShowFocusCues && _keyboardMode) {
                var slot = Math.Clamp(_current, 0, ItemCount - 1);
                var cue = new RectangleF(ox + (lefts[slot] - 4f) * s, oy + (-DockH / 2f - 6f) * s, (widths[slot] + 8f) * s, (DockH + 12f) * s);
                using var cuePath = Theme.RoundedRect(cue, cue.Height / 2f);
                using var cuePen = new Pen(Color.FromArgb(130, 0, 0, 0), 1.4f) { DashStyle = DashStyle.Dash };
                g.DrawPath(cuePen, cuePath);
            }
        }

        private static void DrawDock(Graphics g)
        {
            var rect = new RectangleF(-DockW / 2f, -DockH / 2f, DockW, DockH);
            using var dockPath = Theme.RoundedRect(rect, DockR);
            using (var fill = new LinearGradientBrush(rect, Color.White, Color.FromArgb(0xF6, 0xF7, 0xF8), 90f))
                g.FillPath(fill, dockPath);
            using (var borderBrush = new LinearGradientBrush(rect, Color.FromArgb(237, 255, 255, 255), Color.FromArgb(17, 0, 0, 0), 90f))
            using (var borderPen = new Pen(borderBrush, 2.7f))
                g.DrawPath(borderPen, dockPath);
        }

        private static void FillPill(Graphics g, RectangleF rect)
        {
            using var path = Theme.RoundedRect(rect, PillR);
            using var fill = new LinearGradientBrush(
                new RectangleF(rect.X - 1f, rect.Y, rect.Width + 2f, rect.Height), PillTop, PillBottom, 0f);
            g.FillPath(fill, path);
        }

        private void DrawFocusHalo(Graphics g, float[] lefts, float[] widths, int tap)
        {
            var h = _h;
            if (h < -0.19f || h > 0.517f)
                return;
            var fade = Sm(-0.19f, -0.02f, h) * (1f - Sm(0.02f, 0.49f, h)) * 0.51f;
            if (fade <= 0.002f)
                return;
            var u = Out(Intv(-0.032f, 0.57f, h));
            var cx = lefts[tap] + widths[tap] / 2f - 82f;
            var r = (0.63f + u * 0.81f) * 73f;
            using (var fill = new SolidBrush(Color.FromArgb((int)Math.Round(Math.Clamp(0.078f * (1f - u) * fade, 0f, 1f) * 255), 255, 255, 255)))
                g.FillEllipse(fill, cx - r, -r, r * 2f, r * 2f);
            var rimAlpha = Math.Clamp(0.44f * (1f - u) * fade, 0f, 1f);
            if (rimAlpha > 0.002f) {
                using var pen = new Pen(Color.FromArgb((int)Math.Round(rimAlpha * 255), 255, 255, 255), Math.Max(0.6f, 4.5f - 2f * u));
                g.DrawEllipse(pen, cx - r, -r, r * 2f, r * 2f);
            }
        }

        // ---------------------------------------------------------------- reference glyphs (100-unit box)

        private static void DrawGlyph(Graphics g, int index, float cx, float cy, float size, Color color, float k, float hit, float wobble, float time)
        {
            if (size <= 1f || color.A == 0)
                return;

            var state = g.Save();
            g.TranslateTransform(cx, cy);
            g.ScaleTransform(size / 100f, size / 100f);

            var thick = 7.7f + 1.5f * k;
            using var pen = new Pen(color, thick) {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };

            switch (index) {
                case 0: { // home — house, roof lifts when selected / pressed
                    var rise = 6f * k + 6f * hit;
                    var pts = new[] {
                        new PointF(-37, -8), new PointF(0, -39 - rise), new PointF(37, -8), new PointF(37, 35),
                        new PointF(10, 35), new PointF(10, 8), new PointF(-10, 8), new PointF(-10, 35), new PointF(-37, 35)
                    };
                    using var path = RrPath(pts, i => i == 1 ? 9f : i == 3 || i == 8 ? 13f : 5f);
                    g.DrawPath(pen, path);
                    if (k > 0.04f) {
                        using var bar = new Pen(Theme.WithAlpha(color, k), thick * 0.78f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                        g.DrawLine(bar, -3f, 34f, 3f, 34f);
                    }
                    break;
                }
                case 1: { // discover — compass
                    g.DrawEllipse(pen, -39f, -39f, 78f, 78f);
                    var angle = (-0.89f + 0.37f * k + 0.42f * hit) * 180f / MathF.PI;
                    var inner = g.Save();
                    g.RotateTransform(angle);
                    var needle = new[] { new PointF(0, -28), new PointF(13, 0), new PointF(0, 28), new PointF(-13, 0) };
                    using (var path = RrPath(needle, _ => 3.7f))
                    using (var brush = new SolidBrush(color))
                        g.FillPath(brush, path);
                    using (var centerBrush = new SolidBrush(color))
                        g.FillEllipse(centerBrush, -4.7f, -4.7f, 9.4f, 9.4f);
                    g.Restore(inner);
                    break;
                }
                case 2: { // messages — bubble with three dots
                    using var path = new GraphicsPath();
                    path.StartFigure();
                    path.AddLine(-18f, -35f, 18f, -35f);
                    AddQuad(path, new PointF(18, -35), new PointF(40, -35), new PointF(40, -13));
                    path.AddLine(40f, -13f, 40f, 7f);
                    AddQuad(path, new PointF(40, 7), new PointF(40, 29), new PointF(18, 29));
                    path.AddLine(18f, 29f, 0f, 29f);
                    path.AddLine(0f, 29f, -21f, 42f);
                    AddQuad(path, new PointF(-21, 42), new PointF(-26, 44), new PointF(-25, 37));
                    path.AddLine(-25f, 37f, -24f, 28f);
                    AddQuad(path, new PointF(-24, 28), new PointF(-40, 25), new PointF(-40, 7));
                    path.AddLine(-40f, 7f, -40f, -14f);
                    AddQuad(path, new PointF(-40, -14), new PointF(-40, -35), new PointF(-18, -35));
                    path.CloseFigure();
                    g.DrawPath(pen, path);
                    using var dotBrush = new SolidBrush(color);
                    for (var j = 0; j < 3; j++) {
                        var dx = (j - 1) * 18f;
                        var dy = -2f - 6.1f * hit * MathF.Cos(j * 1.31f) - 1.3f * k * MathF.Sin(time * 8f + j * 2.31f);
                        var dr = 4.6f + 0.71f * k;
                        g.FillEllipse(dotBrush, dx - dr, dy - dr, dr * 2f, dr * 2f);
                    }
                    break;
                }
                case 3: { // saves — bookmark, fold lifts when selected / pressed
                    var fold = 16f - 6f * k + 6f * hit;
                    var pts = new[] {
                        new PointF(-31, -38), new PointF(31, -38), new PointF(31, 40), new PointF(0, fold), new PointF(-31, 40)
                    };
                    using var path = RrPath(pts, i => i == 3 ? 4f : 11f);
                    g.DrawPath(pen, path);
                    if (k > 0.01f) {
                        using var mark = new Pen(Theme.WithAlpha(color, k), thick * 0.75f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                        g.DrawLine(mark, -13f * k, -17f, 13f * k, -17f);
                    }
                    break;
                }
                case 4:
                default: { // more — person, head dips when pressed
                    var hy = -18f + 5f * hit;
                    g.DrawEllipse(pen, -19f, hy - 19f, 38f, 38f);
                    using var body = new GraphicsPath();
                    body.StartFigure();
                    body.AddLine(-35f, 36f, -35f, 36f);
                    body.AddBezier(-35f, 36f, -35f, 19f, -21f, 10f, 0f, 10f);
                    body.AddBezier(0f, 10f, 22f, 10f, 35f, 19f, 35f, 36f);
                    AddQuad(body, new PointF(35, 36), new PointF(35, 39), new PointF(31, 39));
                    body.AddLine(31f, 39f, -31f, 39f);
                    AddQuad(body, new PointF(-31, 39), new PointF(-35, 39), new PointF(-35, 36));
                    body.CloseFigure();
                    g.DrawPath(pen, body);
                    break;
                }
            }

            g.Restore(state);
        }

        private static void AddQuad(GraphicsPath path, PointF p0, PointF q, PointF p1)
        {
            var c1 = new PointF(p0.X + (q.X - p0.X) * 2f / 3f, p0.Y + (q.Y - p0.Y) * 2f / 3f);
            var c2 = new PointF(p1.X + (q.X - p1.X) * 2f / 3f, p1.Y + (q.Y - p1.Y) * 2f / 3f);
            path.AddBezier(p0, c1, c2, p1);
        }

        /// <summary>Rounded polygon built from quadratic corners, like the reference rrpath().</summary>
        private static GraphicsPath RrPath(PointF[] points, Func<int, float> radiusAt)
        {
            var n = points.Length;
            var mids = new (PointF Start, PointF Ctrl, PointF End)[n];
            for (var i = 0; i < n; i++) {
                var prev = points[(i + n - 1) % n];
                var p = points[i];
                var next = points[(i + 1) % n];
                var d1 = MathF.Max(0.01f, MathF.Sqrt((prev.X - p.X) * (prev.X - p.X) + (prev.Y - p.Y) * (prev.Y - p.Y)));
                var d2 = MathF.Max(0.01f, MathF.Sqrt((next.X - p.X) * (next.X - p.X) + (next.Y - p.Y) * (next.Y - p.Y)));
                var l = MathF.Min(radiusAt(i), MathF.Min(d1 * 0.47f, d2 * 0.47f));
                var a = new PointF(p.X + (prev.X - p.X) / d1 * l, p.Y + (prev.Y - p.Y) / d1 * l);
                var b = new PointF(p.X + (next.X - p.X) / d2 * l, p.Y + (next.Y - p.Y) / d2 * l);
                mids[i] = (a, p, b);
            }

            var path = new GraphicsPath();
            path.StartFigure();
            var cur = mids[0].Start;
            for (var i = 0; i < n; i++) {
                if (i > 0)
                    path.AddLine(cur, mids[i].Start);
                AddQuad(path, mids[i].Start, mids[i].Ctrl, mids[i].End);
                cur = mids[i].End;
            }
            path.CloseFigure();
            return path;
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
