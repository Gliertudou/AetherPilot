using System.Drawing.Drawing2D;

namespace AetherPilot.Controls
{
    /// <summary>Strict monochrome palette (paper white · ink black · neutral greys) shared by every page of the app.</summary>
    internal static class Theme
    {
        public static readonly Color WindowBack = Color.FromArgb(245, 245, 244);

        public static readonly Color CardBack = Color.White;
        public static readonly Color CardBorder = Color.FromArgb(229, 229, 228);
        public static readonly Color Divider = Color.FromArgb(237, 237, 236);
        public static readonly Color TextPrimary = Color.FromArgb(23, 24, 27);
        public static readonly Color TextSecondary = Color.FromArgb(112, 114, 122);

        /// <summary>Primary "accent" is plain ink black (no hue anywhere in the UI).</summary>
        public static readonly Color Accent = Color.FromArgb(23, 24, 27);
        public static readonly Color AccentHover = Color.FromArgb(44, 46, 51);
        public static readonly Color AccentPressed = Color.FromArgb(0, 0, 0);
        public static readonly Color AccentSoft = Color.FromArgb(236, 236, 235);

        public static readonly Color Ink = Color.FromArgb(21, 22, 25);
        public static readonly Color InkHover = Color.FromArgb(37, 39, 44);
        public static readonly Color InkPressed = Color.FromArgb(11, 12, 14);

        public static readonly Color DockBack = Color.White;
        public static readonly Color DockBorder = Color.FromArgb(228, 228, 227);

        public static readonly Color TrackOff = Color.FromArgb(216, 218, 219);
        public static readonly Color TrackOffHover = Color.FromArgb(194, 196, 198);

        public static Color Blend(Color a, Color b, float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static Color WithAlpha(Color c, float alpha)
            => Color.FromArgb((int)Math.Round(Math.Clamp(alpha, 0f, 1f) * 255), c.R, c.G, c.B);

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
            => RoundedRect(new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height), radius);

        public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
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

        /// <summary>Soft neutral drop shadow approximation: several translucent rounded layers underneath a shape.</summary>
        public static void DrawSoftShadow(Graphics g, RectangleF bounds, float radius, int depth = 6)
        {
            for (var i = depth; i >= 1; i--) {
                var alpha = (int)(13f * (1f - i / (float)(depth + 1)));
                if (alpha <= 0)
                    continue;
                var r = RectangleF.Inflate(bounds, i * 0.9f, i * 0.9f);
                r.Offset(0, i * 0.55f);
                using var p = RoundedRect(r, radius + i * 0.6f);
                using var b = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0));
                g.FillPath(b, p);
            }
        }
    }
}
