using System.Diagnostics.CodeAnalysis;
using System.Drawing.Drawing2D;

namespace AetherPilot.Controls
{
    /// <summary>Single-line monochrome input: rounded 1px outline around a borderless native TextBox.</summary>
    internal sealed class MonochromeTextBox : Control
    {
        private const int PadLeft = 10;
        private const int PadRight = 10;
        private readonly TextBox _inner;

        public MonochromeTextBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBack;
            ForeColor = Theme.TextPrimary;
            Font = new Font("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point, 0);
            TabStop = false;
            Cursor = Cursors.IBeam;
            AccessibleRole = AccessibleRole.Text;

            _inner = new TextBox {
                BorderStyle = BorderStyle.None,
                Multiline = false,
                AutoSize = false,
                BackColor = Theme.CardBack,
                ForeColor = Theme.TextPrimary,
                Font = Font,
                TabIndex = 0,
                TabStop = true
            };
            _inner.TextChanged += (_, _) => OnTextChanged(EventArgs.Empty);
            _inner.GotFocus += (_, _) => Invalidate();
            _inner.LostFocus += (_, _) => Invalidate();
            _inner.MouseEnter += (_, _) => UpdateCursor();
            Controls.Add(_inner);
            LayoutInner();
        }

        [AllowNull]
        public override string Text
        {
            get => _inner.Text;
            set => _inner.Text = value ?? string.Empty;
        }

        public int MaxLength
        {
            get => _inner.MaxLength;
            set => _inner.MaxLength = Math.Max(0, value);
        }

        private float DpiScale => DeviceDpi > 0 ? DeviceDpi / 96f : 1f;

        private int Px(float logical) => (int)Math.Round(logical * DpiScale);

        private void UpdateCursor()
            => Cursor = _inner.Focused ? Cursors.IBeam : Cursors.Default;

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (_inner != null) {
                _inner.Font = Font;
                LayoutInner();
            }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            LayoutInner();
        }

        protected override void OnBackColorChanged(EventArgs e)
        {
            if (_inner != null)
                _inner.BackColor = BackColor;
            base.OnBackColorChanged(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            if (_inner != null) {
                _inner.Enabled = Enabled;
                _inner.BackColor = Enabled ? BackColor : Color.FromArgb(250, 250, 250);
                _inner.ForeColor = Enabled ? Theme.TextPrimary : Theme.TextSecondary;
            }
            Invalidate();
        }

        private void LayoutInner()
        {
            if (_inner == null)
                return;
            var w = Math.Max(10, Width - Px(PadLeft) - Px(PadRight));
            var h = Math.Max(10, Height - Px(6));
            _inner.SetBounds(Px(PadLeft), Math.Max(2, (Height - h) / 2), w, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(BackColor);

            var focused = _inner.Focused;
            var bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            var radius = Px(10);
            using (var path = Theme.RoundedRect(bounds, radius)) {
                using var fill = new SolidBrush(Enabled ? BackColor : Color.FromArgb(250, 250, 250));
                g.FillPath(fill, path);
            }

            var borderColor = focused
                ? Theme.TextPrimary
                : Enabled ? Theme.CardBorder : Theme.Divider;
            using var borderPath = Theme.RoundedRect(bounds, radius);
            using var pen = new Pen(borderColor, focused ? 1.35f : 1f);
            g.DrawPath(pen, borderPath);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            _inner.Focus();
        }
    }
}
