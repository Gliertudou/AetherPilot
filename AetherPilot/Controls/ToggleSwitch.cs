using System.Drawing.Drawing2D;

namespace AetherPilot.Controls
{
    /// <summary>
    /// Pill shaped on/off switch (owner-drawn <see cref="CheckBox"/>). Behaves exactly like a check box:
    /// <see cref="CheckBox.Checked"/>, CheckedChanged, keyboard (space) and WinForms data binding all work unchanged.
    /// On = ink track with a mint knob; off = pale sage track with a white knob.
    /// </summary>
    internal sealed class ToggleSwitch : CheckBox
    {
        private const int TrackHeight = 22;
        private const int KnobInset = 3;

        private bool _hover;

        public Color AccentColor { get; set; } = Theme.Accent;
        public Color TrackOffColor { get; set; } = Theme.TrackOff;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            BackColor = Color.Transparent;
            ForeColor = Theme.TextPrimary;
            Text = string.Empty;
            Size = new Size(46, 24);
            Cursor = Cursors.Hand;
        }

        protected override void OnCheckedChanged(EventArgs e)
        {
            base.OnCheckedChanged(e);
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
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

        protected override void OnPaint(PaintEventArgs pevent)
        {
            var g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            // the control paints itself and sits on a card: wipe with the parent's background first
            using (var back = new SolidBrush(ResolveParentBackColor()))
                g.FillRectangle(back, ClientRectangle);

            var trackHeight = Math.Min(TrackHeight, Height);
            var track = new Rectangle(0, (Height - trackHeight) / 2, Width - 1, trackHeight);
            if (track.Height < 4 || track.Width < 8)
                return;

            Color trackColor;
            if (Checked)
                trackColor = _hover ? Theme.InkHover : Theme.Ink;
            else
                trackColor = _hover ? Theme.TrackOffHover : TrackOffColor;
            if (!Enabled)
                trackColor = ControlPaint.Light(trackColor, 0.55f);

            using (var trackPath = Theme.RoundedRect(track, track.Height / 2))
            using (var trackBrush = new SolidBrush(trackColor)) {
                g.FillPath(trackBrush, trackPath);
            }

            var knobSize = track.Height - KnobInset * 2;
            var knobX = Checked ? track.Right - KnobInset - knobSize : track.X + KnobInset;
            var knobY = track.Y + KnobInset;
            var knob = new Rectangle(knobX, knobY, knobSize, knobSize);

            var knobColor = Checked ? (Enabled ? AccentColor : ControlPaint.Light(AccentColor, 0.4f)) : Color.White;
            using (var knobBrush = new SolidBrush(knobColor))
                g.FillEllipse(knobBrush, knob);
            using (var knobPen = new Pen(Color.FromArgb(Checked ? 10 : 26, 0, 0, 0), 1f))
                g.DrawEllipse(knobPen, knob);

            if (Focused && ShowFocusCues) {
                var focusRect = Rectangle.Inflate(track, 1, 1);
                ControlPaint.DrawFocusRectangle(g, focusRect);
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
    }
}
