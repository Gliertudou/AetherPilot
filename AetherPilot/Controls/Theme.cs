using System.Drawing.Drawing2D;

namespace AetherPilot.Controls
{
    /// <summary>Light-weight palette + helpers used by the lightly restyled UI (cards, pill switches, rounded accent button).</summary>
    internal static class Theme
    {
        public static readonly Color WindowBack = Color.FromArgb(243, 246, 251);
        public static readonly Color CardBack = Color.White;
        public static readonly Color CardBorder = Color.FromArgb(224, 231, 240);
        public static readonly Color Divider = Color.FromArgb(236, 240, 246);
        public static readonly Color TextPrimary = Color.FromArgb(31, 41, 55);
        public static readonly Color TextSecondary = Color.FromArgb(120, 130, 145);

        public static readonly Color Accent = Color.FromArgb(64, 122, 255);
        public static readonly Color AccentHover = Color.FromArgb(46, 104, 240);
        public static readonly Color AccentPressed = Color.FromArgb(38, 90, 214);

        public static readonly Color TrackOff = Color.FromArgb(203, 213, 225);
        public static readonly Color TrackOffHover = Color.FromArgb(148, 163, 184);

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            if (radius <= 0 || bounds.Width <= 0 || bounds.Height <= 0) {
                path.AddRectangle(bounds);
                return path;
            }

            var d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Clips a control (e.g. the start button) to a rounded rectangle and keeps the clip in sync with resizing.</summary>
        public static void ApplyRoundedRegion(Control control, int radius)
        {
            void Update()
            {
                var old = control.Region;
                control.Region = new Region(RoundedRect(new Rectangle(0, 0, control.Width, control.Height), radius));
                old?.Dispose();
            }

            Update();
            control.Resize += (_, _) => Update();
        }
    }
}
