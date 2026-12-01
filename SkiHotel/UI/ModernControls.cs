using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SkiHotel.UI
{
    public enum ButtonVariant
    {
        Primary,
        Secondary,
        Success,
        Danger,
        Ghost,
        Warning
    }

    public class RoundedPanel : Panel
    {
        private int _borderRadius = 12;
        private Color _fillColor = Theme.BgCard;
        private Color _borderColor = Theme.Border;
        private float _borderThickness = 1f;
        private Color _topAccentColor = Color.Empty;
        private int _topAccentHeight = 4;

        public int BorderRadius
        {
            get { return _borderRadius; }
            set { if (_borderRadius != value) { _borderRadius = value; Invalidate(); } }
        }

        public Color FillColor
        {
            get { return _fillColor; }
            set { if (_fillColor != value) { _fillColor = value; Invalidate(); } }
        }

        public Color BorderColor
        {
            get { return _borderColor; }
            set { if (_borderColor != value) { _borderColor = value; Invalidate(); } }
        }

        public float BorderThickness
        {
            get { return _borderThickness; }
            set { if (_borderThickness != value) { _borderThickness = value; Invalidate(); } }
        }

        public Color TopAccentColor
        {
            get { return _topAccentColor; }
            set { if (_topAccentColor != value) { _topAccentColor = value; Invalidate(); } }
        }

        public int TopAccentHeight
        {
            get { return _topAccentHeight; }
            set { if (_topAccentHeight != value) { _topAccentHeight = value; Invalidate(); } }
        }

        public RoundedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color parentBg = Theme.BgCanvas;
            if (Parent is RoundedPanel parentRp)
            {
                parentBg = parentRp.FillColor;
            }
            else if (Parent != null && Parent.BackColor != Color.Transparent)
            {
                parentBg = Parent.BackColor;
            }

            using (SolidBrush bg = new SolidBrush(parentBg))
            {
                e.Graphics.FillRectangle(bg, ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            if (rect.Width <= 0 || rect.Height <= 0) return;

            using (GraphicsPath path = Theme.CreateRoundedRectPath(rect, BorderRadius))
            {
                using (SolidBrush fill = new SolidBrush(FillColor))
                {
                    e.Graphics.FillPath(fill, path);
                }

                if (TopAccentColor != Color.Empty && TopAccentHeight > 0)
                {
                    Region prevClip = e.Graphics.Clip;
                    e.Graphics.SetClip(path);
                    using (SolidBrush accentBrush = new SolidBrush(TopAccentColor))
                    {
                        e.Graphics.FillRectangle(accentBrush, 0, 0, Width, TopAccentHeight);
                    }
                    e.Graphics.Clip = prevClip;
                }

                if (BorderThickness > 0 && BorderColor != Color.Empty)
                {
                    using (Pen pen = new Pen(BorderColor, BorderThickness))
                    {
                        e.Graphics.DrawPath(pen, path);
                    }
                }
            }
        }
    }

    public class ModernButton : Button
    {
        private bool _isHovered = false;
        private bool _isPressed = false;
        private ButtonVariant _variant = ButtonVariant.Primary;

        public int BorderRadius { get; set; } = 8;

        public ButtonVariant Variant
        {
            get { return _variant; }
            set
            {
                _variant = value;
                Invalidate();
            }
        }

        public ModernButton()
        {
            DoubleBuffered = true;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            Font = Theme.FontBodyBold(10f);
            Size = new Size(140, 38);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _isHovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _isHovered = false;
            _isPressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            _isPressed = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _isPressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        private void GetColors(out Color bg, out Color fg, out Color border)
        {
            if (!Enabled)
            {
                bg = Color.FromArgb(226, 232, 240);
                fg = Theme.TextMuted;
                border = Color.FromArgb(203, 213, 225);
                return;
            }

            switch (_variant)
            {
                case ButtonVariant.Primary:
                    bg = _isPressed ? Color.FromArgb(18, 78, 170) : (_isHovered ? Theme.PrimaryHover : Theme.Primary);
                    fg = Color.White;
                    border = bg;
                    break;
                case ButtonVariant.Success:
                    bg = _isPressed ? Color.FromArgb(15, 118, 52) : (_isHovered ? Theme.SuccessHover : Theme.Success);
                    fg = Color.White;
                    border = bg;
                    break;
                case ButtonVariant.Danger:
                    bg = _isPressed ? Color.FromArgb(153, 27, 27) : (_isHovered ? Theme.DangerHover : Theme.Danger);
                    fg = Color.White;
                    border = bg;
                    break;
                case ButtonVariant.Warning:
                    bg = _isPressed ? Color.FromArgb(180, 83, 9) : (_isHovered ? Color.FromArgb(196, 102, 5) : Theme.Warning);
                    fg = Color.White;
                    border = bg;
                    break;
                case ButtonVariant.Ghost:
                    bg = _isPressed ? Color.FromArgb(226, 232, 240) : (_isHovered ? Theme.BgHover : Color.Transparent);
                    fg = Theme.TextSecondary;
                    border = Color.Transparent;
                    break;
                case ButtonVariant.Secondary:
                default:
                    bg = _isPressed ? Color.FromArgb(226, 232, 240) : (_isHovered ? Theme.BgSubtle : Color.White);
                    fg = Theme.TextPrimary;
                    border = _isHovered ? Theme.BorderStrong : Theme.Border;
                    break;
            }
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color parentBg = Parent != null ? Parent.BackColor : Theme.BgCanvas;
            if (parentBg == Color.Transparent && Parent != null && Parent is RoundedPanel rp)
            {
                parentBg = rp.FillColor;
            }

            using (SolidBrush parentBrush = new SolidBrush(parentBg))
            {
                g.FillRectangle(parentBrush, ClientRectangle);
            }

            Color bg, fg, border;
            GetColors(out bg, out fg, out border);

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.CreateRoundedRectPath(rect, BorderRadius))
            {
                if (bg != Color.Transparent)
                {
                    using (SolidBrush bgBrush = new SolidBrush(bg))
                    {
                        g.FillPath(bgBrush, path);
                    }
                }

                if (border != Color.Transparent && border != bg)
                {
                    using (Pen pen = new Pen(border, 1f))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg, flags);
        }
    }

    public class SidebarNavButton : Control
    {
        private bool _isHovered = false;
        private bool _isActive = false;
        private int _badgeCount = 0;
        private string _iconText = "•";
        private string _labelText = "";

        public string IconText
        {
            get { return _iconText; }
            set
            {
                string next = value ?? "";
                if (_iconText != next)
                {
                    _iconText = next;
                    Invalidate();
                }
            }
        }

        public string LabelText
        {
            get { return _labelText; }
            set
            {
                string next = value ?? "";
                if (_labelText != next)
                {
                    _labelText = next;
                    Invalidate();
                }
            }
        }

        public bool IsActive
        {
            get { return _isActive; }
            set
            {
                if (_isActive != value)
                {
                    _isActive = value;
                    Invalidate();
                }
            }
        }

        public int BadgeCount
        {
            get { return _badgeCount; }
            set
            {
                if (_badgeCount != value)
                {
                    _badgeCount = value;
                    Invalidate();
                }
            }
        }

        public SidebarNavButton()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Size = new Size(226, 44);
            Font = Theme.FontBodyBold(10f);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _isHovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _isHovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush parentBrush = new SolidBrush(Theme.SidebarBg))
            {
                g.FillRectangle(parentBrush, ClientRectangle);
            }

            Rectangle cardRect = new Rectangle(0, 1, Width - 1, Height - 3);
            Color bg = Color.Transparent;
            if (!Enabled)
            {
                bg = Color.Transparent;
            }
            else if (_isActive)
            {
                bg = Theme.SidebarSurface;
            }
            else if (_isHovered)
            {
                bg = Theme.SidebarHover;
            }

            if (bg != Color.Transparent)
            {
                using (GraphicsPath path = Theme.CreateRoundedRectPath(cardRect, 9))
                using (SolidBrush b = new SolidBrush(bg))
                {
                    g.FillPath(b, path);
                }
            }

            if (_isActive && Enabled)
            {
                Rectangle bar = new Rectangle(2, 9, 4, Height - 18);
                using (GraphicsPath barPath = Theme.CreateRoundedRectPath(bar, 2))
                using (SolidBrush barBrush = new SolidBrush(Theme.Primary))
                {
                    g.FillPath(barBrush, barPath);
                }
            }

            Color textColor = !Enabled
                ? Color.FromArgb(90, 108, 130)
                : (_isActive ? Color.White : Theme.SidebarText);

            int textLeft = 18;
            if (!string.IsNullOrEmpty(_iconText))
            {
                Rectangle iconRect = new Rectangle(14, 0, 26, Height);
                TextRenderer.DrawText(g, _iconText, new Font("Segoe UI Emoji", 11f), iconRect, textColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                textLeft = 46;
            }

            int rightReserve = _badgeCount > 0 ? 44 : 12;
            Rectangle textRect = new Rectangle(textLeft, 0, Width - textLeft - rightReserve, Height);
            TextRenderer.DrawText(g, _labelText, Font, textRect, textColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            if (_badgeCount > 0 && Enabled)
            {
                string badgeStr = _badgeCount > 99 ? "99+" : _badgeCount.ToString();
                Rectangle badgeRect = new Rectangle(Width - 38, (Height - 20) / 2, 28, 20);
                using (GraphicsPath bp = Theme.CreateRoundedRectPath(badgeRect, 10))
                using (SolidBrush bb = new SolidBrush(Theme.Warning))
                {
                    g.FillPath(bb, bp);
                }
                TextRenderer.DrawText(g, badgeStr, Theme.FontSmallBold(8f), badgeRect, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    public class PillBadge : Control
    {
        private Color _pillBackColor = Theme.PrimarySoft;
        private Color _pillForeColor = Theme.Primary;
        private int _borderRadius = 11;

        public Color PillBackColor
        {
            get { return _pillBackColor; }
            set { if (_pillBackColor != value) { _pillBackColor = value; Invalidate(); } }
        }

        public Color PillForeColor
        {
            get { return _pillForeColor; }
            set { if (_pillForeColor != value) { _pillForeColor = value; Invalidate(); } }
        }

        public int BorderRadius
        {
            get { return _borderRadius; }
            set { if (_borderRadius != value) { _borderRadius = value; Invalidate(); } }
        }

        public PillBadge()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Theme.FontSmallBold(8.5f);
            Size = new Size(110, 24);
        }

        public override string Text
        {
            get { return base.Text; }
            set
            {
                base.Text = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color parentBg = Parent != null ? Parent.BackColor : Theme.BgCard;
            if (Parent is RoundedPanel rp) parentBg = rp.FillColor;
            using (SolidBrush pb = new SolidBrush(parentBg))
            {
                g.FillRectangle(pb, ClientRectangle);
            }

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.CreateRoundedRectPath(rect, BorderRadius))
            using (SolidBrush bg = new SolidBrush(PillBackColor))
            {
                g.FillPath(bg, path);
            }

            TextRenderer.DrawText(g, Text, Font, ClientRectangle, PillForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    public class ModernInputBox : RoundedPanel
    {
        public TextBox InnerTextBox { get; private set; }
        private Label _placeholderLabel;
        private string _placeholder = "";

        public string Placeholder
        {
            get { return _placeholder; }
            set
            {
                _placeholder = value ?? "";
                if (_placeholderLabel != null)
                {
                    _placeholderLabel.Text = _placeholder;
                    UpdatePlaceholderVisibility();
                }
            }
        }

        public override string Text
        {
            get { return InnerTextBox != null ? InnerTextBox.Text : ""; }
            set
            {
                if (InnerTextBox != null)
                {
                    InnerTextBox.Text = value ?? "";
                    UpdatePlaceholderVisibility();
                }
            }
        }

        public bool UseSystemPassword
        {
            get { return InnerTextBox != null && InnerTextBox.UseSystemPasswordChar; }
            set
            {
                if (InnerTextBox != null) InnerTextBox.UseSystemPasswordChar = value;
            }
        }

        public event EventHandler InputTextChanged;

        public ModernInputBox()
        {
            BorderRadius = 8;
            FillColor = Color.White;
            BorderColor = Theme.Border;
            Size = new Size(260, 38);
            Padding = new Padding(12, 8, 12, 8);
            Cursor = Cursors.IBeam;

            InnerTextBox = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = Theme.FontBody(10f),
                ForeColor = Theme.TextPrimary,
                BackColor = Color.White,
                Dock = DockStyle.Fill
            };

            _placeholderLabel = new Label
            {
                Text = "",
                Font = Theme.FontBody(9.5f),
                ForeColor = Theme.TextMuted,
                BackColor = Color.White,
                AutoSize = false,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.IBeam
            };
            _placeholderLabel.Click += (s, e) => InnerTextBox.Focus();

            InnerTextBox.GotFocus += (s, e) =>
            {
                BorderColor = Theme.BorderFocus;
                BorderThickness = 1.5f;
                Invalidate();
            };
            InnerTextBox.LostFocus += (s, e) =>
            {
                BorderColor = Theme.Border;
                BorderThickness = 1f;
                Invalidate();
            };
            InnerTextBox.TextChanged += (s, e) =>
            {
                UpdatePlaceholderVisibility();
                if (InputTextChanged != null) InputTextChanged(this, e);
            };

            Controls.Add(InnerTextBox);
            Controls.Add(_placeholderLabel);
            _placeholderLabel.BringToFront();

            this.Click += (s, e) => InnerTextBox.Focus();
        }

        private void UpdatePlaceholderVisibility()
        {
            if (_placeholderLabel == null || InnerTextBox == null) return;
            _placeholderLabel.Visible = string.IsNullOrEmpty(InnerTextBox.Text) && !string.IsNullOrEmpty(_placeholder);
        }
    }

    public class ModernProgressBar : Control
    {
        private int _value = 0;
        private int _maximum = 100;
        private Color _trackColor = Color.FromArgb(226, 232, 240);
        private Color _fillColor = Theme.Success;

        public int Value
        {
            get { return _value; }
            set { _value = Math.Max(0, Math.Min(_maximum, value)); Invalidate(); }
        }

        public int Maximum
        {
            get { return _maximum; }
            set { _maximum = Math.Max(1, value); Invalidate(); }
        }

        public Color TrackColor
        {
            get { return _trackColor; }
            set { if (_trackColor != value) { _trackColor = value; Invalidate(); } }
        }

        public Color FillColor
        {
            get { return _fillColor; }
            set { if (_fillColor != value) { _fillColor = value; Invalidate(); } }
        }

        public ModernProgressBar()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(200, 10);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color parentBg = Parent != null ? Parent.BackColor : Theme.BgCard;
            if (Parent is RoundedPanel rp) parentBg = rp.FillColor;
            using (SolidBrush pb = new SolidBrush(parentBg))
            {
                g.FillRectangle(pb, ClientRectangle);
            }

            Rectangle track = new Rectangle(0, 0, Width - 1, Height - 1);
            int radius = Math.Max(2, Height / 2);
            using (GraphicsPath tp = Theme.CreateRoundedRectPath(track, radius))
            using (SolidBrush tb = new SolidBrush(TrackColor))
            {
                g.FillPath(tb, tp);
            }

            float ratio = (float)_value / _maximum;
            int fillW = (int)(track.Width * ratio);
            if (fillW > 2)
            {
                Rectangle fill = new Rectangle(0, 0, fillW, Height - 1);
                using (GraphicsPath fp = Theme.CreateRoundedRectPath(fill, radius))
                using (SolidBrush fb = new SolidBrush(FillColor))
                {
                    g.FillPath(fb, fp);
                }
            }
        }
    }
}

