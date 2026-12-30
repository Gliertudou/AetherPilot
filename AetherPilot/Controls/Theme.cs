using System.Drawing.Drawing2D;

namespace AetherPilot.Controls
{
    /// <summary>Palette ("ink + mint + paper") and drawing helpers shared by every page of the app.</summary>
    internal static class Theme
    {
        public static readonly Color WindowBack = Color.FromArgb(242, 245, 240);

        public static readonly Color CardBack = Color.White;
        public static readonly Color CardBorder = Color.FromArgb(227, 233, 226);
        public static readonly Color Divider = Color.FromArgb(237, 241, 235);
        public static readonly Color TextPrimary = Color.FromArgb(16, 21, 18);
        public static readonly Color TextSecondary = Color.FromArgb(110, 122, 113);

        /// <summary>Mint accent (floating key / primary buttons / active highlights).</summary>
        public static readonly Color Accent = Color.FromArgb(140, 232, 184);
        public static readonly Color AccentHover = Color.FromArgb(121, 223, 171);
        public static readonly Color AccentPressed = Color.FromArgb(98, 209, 152);
        public static readonly Color AccentSoft = Color.FromArgb(228, 247, 237);

        /// <summary>Ink black (expanded pill labels / dock ink / toggles).</summary>
        public static readonly Color Ink = Color.FromArgb(15, 20, 17);
        public static readonly Color InkHover = Color.FromArgb(30, 39, 34);
        public static readonly Color InkPressed = Color.FromArgb(6, 9, 7);

        public static readonly Color DockBack = Color.FromArgb(228, 235, 228);
        public static readonly Color DockBorder = Color.FromArgb(211, 221, 211);

        public static readonly Color TrackOff = Color.FromArgb(215, 223, 216);
        public static readonly Color TrackOffHover = Color.FromArgb(190, 202, 191);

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

        /// <summary>Soft drop shadow approximation: several translucent rounded layers underneath a shape.</summary>
        public static void DrawSoftShadow(Graphics g, RectangleF bounds, float radius, int depth = 6)
        {
            for (var i = depth; i >= 1; i--) {
                var alpha = (int)(10f * (1f - i / (float)(depth + 1)));
                if (alpha <= 0)
                    continue;
                var r = RectangleF.Inflate(bounds, i * 0.9f, i * 0.9f);
                r.Offset(0, i * 0.55f);
                using var p = RoundedRect(r, radius + i * 0.6f);
                using var b = new SolidBrush(Color.FromArgb(alpha, 15, 25, 20));
                g.FillPath(b, p);
            }
        }
    }
}
