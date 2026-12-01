using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;

namespace SkiHotel.UI
{
    public static class Theme
    {
        public static readonly Color BgCanvas = Color.FromArgb(243, 246, 250);
        public static readonly Color BgCard = Color.White;
        public static readonly Color BgSubtle = Color.FromArgb(248, 250, 252);
        public static readonly Color BgHover = Color.FromArgb(238, 244, 252);

        public static readonly Color SidebarBg = Color.FromArgb(15, 30, 51);
        public static readonly Color SidebarSurface = Color.FromArgb(24, 44, 72);
        public static readonly Color SidebarHover = Color.FromArgb(30, 56, 90);
        public static readonly Color SidebarActive = Color.FromArgb(29, 111, 232);
        public static readonly Color SidebarText = Color.FromArgb(226, 232, 240);
        public static readonly Color SidebarTextMuted = Color.FromArgb(148, 163, 184);

        public static readonly Color Border = Color.FromArgb(220, 228, 238);
        public static readonly Color BorderStrong = Color.FromArgb(196, 208, 224);
        public static readonly Color BorderFocus = Color.FromArgb(29, 111, 232);

        public static readonly Color Primary = Color.FromArgb(29, 111, 232);
        public static readonly Color PrimaryHover = Color.FromArgb(21, 92, 197);
        public static readonly Color PrimarySoft = Color.FromArgb(232, 242, 254);

        public static readonly Color Success = Color.FromArgb(22, 163, 74);
        public static readonly Color SuccessHover = Color.FromArgb(18, 138, 62);
        public static readonly Color SuccessSoft = Color.FromArgb(220, 252, 231);

        public static readonly Color Warning = Color.FromArgb(217, 119, 6);
        public static readonly Color WarningSoft = Color.FromArgb(254, 243, 199);

        public static readonly Color Danger = Color.FromArgb(220, 38, 38);
        public static readonly Color DangerHover = Color.FromArgb(185, 28, 28);
        public static readonly Color DangerSoft = Color.FromArgb(254, 226, 226);

        public static readonly Color TextPrimary = Color.FromArgb(15, 23, 42);
        public static readonly Color TextSecondary = Color.FromArgb(71, 85, 105);
        public static readonly Color TextMuted = Color.FromArgb(148, 163, 184);

        public static Font FontDisplay(float size = 22f) => new Font("Segoe UI", size, FontStyle.Bold);
        public static Font FontH1(float size = 17f) => new Font("Segoe UI", size, FontStyle.Bold);
        public static Font FontH2(float size = 12.5f) => new Font("Segoe UI", size, FontStyle.Bold);
        public static Font FontH3(float size = 10.5f) => new Font("Segoe UI", size, FontStyle.Bold);
        public static Font FontBody(float size = 10f) => new Font("Segoe UI", size, FontStyle.Regular);
        public static Font FontBodyBold(float size = 10f) => new Font("Segoe UI", size, FontStyle.Bold);
        public static Font FontSmall(float size = 9f) => new Font("Segoe UI", size, FontStyle.Regular);
        public static Font FontSmallBold(float size = 9f) => new Font("Segoe UI", size, FontStyle.Bold);

        public static GraphicsPath CreateRoundedRectPath(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }

            int d = radius * 2;
            if (d > rect.Width) d = rect.Width;
            if (d > rect.Height) d = rect.Height;

            Rectangle arc = new Rectangle(rect.Location, new Size(d, d));
            path.AddArc(arc, 180, 90);
            arc.X = rect.Right - d;
            path.AddArc(arc, 270, 90);
            arc.Y = rect.Bottom - d;
            path.AddArc(arc, 0, 90);
            arc.X = rect.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void EnableDoubleBuffer(Control control)
        {
            if (control == null) return;
            typeof(Control).InvokeMember(
                "DoubleBuffered",
                BindingFlags.SetProperty | BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                control,
                new object[] { true }
            );
        }
    }
}

