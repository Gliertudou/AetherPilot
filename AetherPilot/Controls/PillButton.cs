using System.Drawing.Drawing2D;

namespace AetherPilot.Controls
{
    internal enum PillButtonKind
    {
        /// <summary>Black capsule with white text — the primary call to action.</summary>
        Primary,
        /// <summary>Charcoal black capsule with white text (secondary strong action).</summary>
        Dark,
        /// <summary>White capsule with thin grey border and ink text.</summary>
        Ghost
    }

    /// <summary>Capsule shaped owner-drawn button in the strict black &amp; white style.</summary>
    internal sealed class PillButton : Button
    {
        private bool _hover;
        private bool _pressed;

        private PillButtonKind _kind = PillButtonKind.Primary;

        public PillButtonKind Kind
        {
            get => _kind;
            set
            {
                if (_kind == value)
                    return;
                _kind = value;
                Invalidate();
            }
        }

        public PillButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.Transparent;
            ForeColor = Color.White;
            Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
            Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point, 0);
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
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left) {
                _pressed = true;
                Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            var g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(ResolveParentBackColor());

            Color fill, textColor, border = Color.Empty;
            switch (Kind) {
                case PillButtonKind.Dark:
                    fill = _pressed ? Theme.InkPressed : _hover ? Theme.InkHover : Color.FromArgb(37, 39, 44);
                    textColor = Color.White;
                    break;
                case PillButtonKind.Ghost:
                    fill = _pressed ? Color.FromArgb(232, 232, 231) : _hover ? Color.FromArgb(248, 248, 247) : Theme.CardBack;
                    textColor = Theme.TextPrimary;
                    border = Theme.CardBorder;
                    break;
                default:
                    fill = _pressed ? Theme.InkPressed : _hover ? Theme.InkHover : Theme.Ink;
                    textColor = Color.White;
                    break;
            }

            var bounds = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            if (!Enabled) {
                fill = Theme.Blend(fill, Theme.WindowBack, 0.6f);
                textColor = Theme.Blend(textColor, Theme.WindowBack, 0.6f);
            }

            using var path = Theme.RoundedRect(bounds, bounds.Height / 2f);
            using var brush = new SolidBrush(fill);
            g.FillPath(brush, path);
            if (border != Color.Empty) {
                using var pen = new Pen(Enabled ? border : Theme.Blend(border, Theme.WindowBack, 0.5f), 1f);
                g.DrawPath(pen, path);
            }

            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                        TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            var textRect = new Rectangle(10, 0, Width - 20, Height);
            TextRenderer.DrawText(g, Text, Font, textRect, textColor, flags);

            if (Focused && ShowFocusCues) {
                var focus = Rectangle.Inflate(Rectangle.Round(bounds), -4, -4);
                using var focusPath = Theme.RoundedRect(focus, focus.Height / 2f);
                using var focusPen = new Pen(Theme.WithAlpha(textColor, 0.55f), 1f) { DashStyle = DashStyle.Dot };
                g.DrawPath(focusPen, focusPath);
            }
        }

        private Color ResolveParentBackColor()
        {
            for (var parent = Parent; parent != null; parent = parent.Parent) {
                if (parent.BackColor.A == 255)
                    return parent.BackColor;
            }

            return Theme.WindowBack;
        }
    }
}
