using System.Drawing.Drawing2D;

namespace AetherPilot.Controls
{
    /// <summary>A rounded white card with a thin border, used to group controls on the main window.</summary>
    internal sealed class CardPanel : Panel
    {
        private int _cornerRadius = 12;

        public int CornerRadius
        {
            get => _cornerRadius;
            set {
                _cornerRadius = Math.Max(0, value);
                UpdateRegion();
                Invalidate();
            }
        }

        public Color BorderColor { get; set; } = Theme.CardBorder;

        public CardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBack;
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            UpdateRegion();
        }

        private void UpdateRegion()
        {
            var old = Region;
            Region = new Region(Theme.RoundedRect(new Rectangle(0, 0, Width, Height), CornerRadius));
            old?.Dispose();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = Theme.RoundedRect(bounds, CornerRadius);
            using var fill = new SolidBrush(BackColor);
            g.FillPath(fill, path);
            using var pen = new Pen(BorderColor, 1f);
            g.DrawPath(pen, path);
        }
    }
}
