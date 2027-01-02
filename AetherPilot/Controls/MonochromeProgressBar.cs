using System.Drawing.Drawing2D;

namespace AetherPilot.Controls
{
    /// <summary>Slim capsule progress bar in the app's strict monochrome style (ink fill on light grey track).</summary>
    internal sealed class MonochromeProgressBar : Control
    {
        private double _value;

        public double Value
        {
            get => _value;
            set {
                var clamped = Math.Clamp(value, 0.0, 100.0);
                if (Math.Abs(clamped - _value) < 0.01)
                    return;
                _value = clamped;
                Invalidate();
            }
        }

        public Color TrackColor { get; set; } = Color.FromArgb(232, 232, 231);
        public Color FillColor { get; set; } = Theme.Ink;

        public MonochromeProgressBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(ResolveParentBackColor());

            if (Width <= 1 || Height <= 1)
                return;

            var radius = Height / 2f;
            var bounds = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using var trackPath = Theme.RoundedRect(bounds, radius);
            using (var trackBrush = new SolidBrush(TrackColor))
                g.FillPath(trackBrush, trackPath);

            if (_value <= 0)
                return;

            var fillWidth = (float)(bounds.Width * _value / 100.0);
            // Keep at least a circle so tiny progress still looks like a rounded capsule.
            fillWidth = Math.Clamp(fillWidth, Height, bounds.Width);
            var fillRect = new RectangleF(bounds.X, bounds.Y, fillWidth, bounds.Height);
            using var fillPath = Theme.RoundedRect(fillRect, Math.Min(radius, fillRect.Width / 2f));
            using var fillBrush = new SolidBrush(FillColor);
            g.FillPath(fillBrush, fillPath);
        }

        private Color ResolveParentBackColor()
        {
            for (var parent = Parent; parent != null; parent = parent.Parent) {
                if (parent.BackColor.A == 255)
                    return parent.BackColor;
            }

            return Theme.CardBack;
        }
    }
}
