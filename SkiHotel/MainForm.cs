using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using SkiHotel.Forms;
using SkiHotel.Models;
using SkiHotel.Services;
using SkiHotel.UI;

namespace SkiHotel
{
    public partial class MainForm : Form
    {
        private Panel sidebarPanel;
        private Panel topBarPanel;
        private Panel workspacePanel;
        private Panel dashboardPanel;
        private Form activeChildForm = null;

        private Label lblPageTitle;
        private Label lblPageSubtitle;
        private ModernButton btnLanguage;
        private ContextMenuStrip langMenu;
        private ModernButton btnRefresh;
        private ModernButton btnTopExit;

        private Label lblBrandTitle;
        private Label lblBrandSubtitle;
        private SidebarNavButton navDashboard;
        private SidebarNavButton navNewOrder;
        private SidebarNavButton navClients;
        private SidebarNavButton navEquipment;
        private SidebarNavButton navStatistics;
        private SidebarNavButton navBotChat;

        private RoundedPanel userCard;
        private Label lblAvatar;
        private Label lblUserName;
        private PillBadge badgeUserRole;
        private ModernButton btnSwitchUser;

        private Label lblDashWelcome;
        private Label lblDashHint;
        private Label lblKpiOccupiedVal;
        private Label lblKpiOccupiedSub;
        private ModernProgressBar pbOccupancy;
        private Label lblKpiIncomingVal;
        private Label lblKpiIncomingSub;
        private Label lblKpiRatingVal;
        private Label lblKpiRatingSub;
        private Label lblKpiBotVal;
        private Label lblKpiBotSub;

        private Label lblKpiOccupiedTitle;
        private Label lblKpiIncomingTitle;
        private Label lblKpiRatingTitle;
        private Label lblKpiBotTitle;

        private Label lblQuickActionsTitle;
        private ModernButton btnQuickOrder;
        private ModernButton btnQuickClients;
        private ModernButton btnQuickChat;
        private ModernButton btnQuickEquip;

        private Label lblRecentTitle;
        private FlowLayoutPanel recentOrdersFlow;
        private Label lblSecurityFooter;

        private string currentUsername = "";
        private string currentRole = "";
        private string activeSection = "Dashboard";

        public MainForm()
        {
            InitializeComponent();
            Database.InitializeDatabase();
            Theme.EnableDoubleBuffer(this);
            SetupShellAndMenu();
            LocalizationManager.LanguageChanged += ApplyLanguage;
        }

        private void SetupShellAndMenu()
        {
            this.Text = "SKI HOTEL — Enterprise Terminal";
            this.StartPosition = FormStartPosition.CenterScreen;
            this.WindowState = FormWindowState.Maximized;
            this.MinimumSize = new Size(1120, 720);
            this.BackColor = Theme.BgCanvas;

            sidebarPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 256,
                BackColor = Theme.SidebarBg,
                Padding = new Padding(14, 18, 14, 16)
            };
            Theme.EnableDoubleBuffer(sidebarPanel);
            this.Controls.Add(sidebarPanel);

            BuildSidebarContents();

            Panel rightContainer = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgCanvas
            };
            this.Controls.Add(rightContainer);
            rightContainer.BringToFront();

            topBarPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Theme.BgCard
            };
            topBarPanel.Paint += (s, e) =>
            {
                using (Pen p = new Pen(Theme.Border, 1f))
                {
                    e.Graphics.DrawLine(p, 0, topBarPanel.Height - 1, topBarPanel.Width, topBarPanel.Height - 1);
                }
            };
            rightContainer.Controls.Add(topBarPanel);

            BuildTopBarContents();

            workspacePanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgCanvas
            };
            Theme.EnableDoubleBuffer(workspacePanel);
            rightContainer.Controls.Add(workspacePanel);
            workspacePanel.BringToFront();

            BuildDashboardView();

            SetButtonsAccess(false);
            ApplyLanguage();
        }

        private void BuildSidebarContents()
        {
            Panel brandPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 72,
                BackColor = Theme.SidebarBg
            };

            Label lblLogoBadge = new Label
            {
                Size = new Size(42, 42),
                Location = new Point(4, 8),
                BackColor = Theme.Primary,
                ForeColor = Color.White,
                Font = new Font("Segoe UI Emoji", 16f, FontStyle.Bold),
                Text = "🏔",
                TextAlign = ContentAlignment.MiddleCenter
            };
            GraphicsPath logoPath = Theme.CreateRoundedRectPath(new Rectangle(0, 0, 42, 42), 10);
            lblLogoBadge.Region = new Region(logoPath);

            lblBrandTitle = new Label
            {
                Text = "SKI HOTEL",
                Font = new Font("Segoe UI", 14.5f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(56, 6),
                AutoSize = true
            };

            lblBrandSubtitle = new Label
            {
                Text = "Resort Terminal",
                Font = Theme.FontSmall(8.5f),
                ForeColor = Theme.SidebarTextMuted,
                Location = new Point(57, 32),
                AutoSize = true
            };

            brandPanel.Controls.Add(lblLogoBadge);
            brandPanel.Controls.Add(lblBrandTitle);
            brandPanel.Controls.Add(lblBrandSubtitle);

            Panel navStack = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.SidebarBg,
                Padding = new Padding(0, 12, 0, 12)
            };

            navDashboard = CreateNavItem("🏠", "Dashboard", 0);
            navNewOrder = CreateNavItem("➕", "New Order", 50);
            navClients = CreateNavItem("👥", "Clients & Bookings", 100);
            navEquipment = CreateNavItem("🎿", "Equipment", 150);
            navStatistics = CreateNavItem("⭐", "Reviews & Stats", 200);
            navBotChat = CreateNavItem("💬", "Telegram Chat", 250);

            navDashboard.Click += (s, e) => ReturnToDashboard();
            navNewOrder.Click += (s, e) => OpenSection("Order", new OrderForm());
            navClients.Click += (s, e) => OpenSection("Clients", new ClientsForm());
            navEquipment.Click += (s, e) => OpenSection("Equipment", new EquipmentForm());
            navStatistics.Click += (s, e) => OpenSection("Reviews", new ReviewsForm());
            navBotChat.Click += (s, e) => OpenSection("BotChat", new BotChatForm());

            navStack.Controls.Add(navDashboard);
            navStack.Controls.Add(navNewOrder);
            navStack.Controls.Add(navClients);
            navStack.Controls.Add(navEquipment);
            navStack.Controls.Add(navStatistics);
            navStack.Controls.Add(navBotChat);

            userCard = new RoundedPanel
            {
                Dock = DockStyle.Bottom,
                Height = 122,
                FillColor = Theme.SidebarSurface,
                BorderColor = Color.FromArgb(42, 68, 102),
                BorderRadius = 12,
                Padding = new Padding(12)
            };

            lblAvatar = new Label
            {
                Size = new Size(40, 40),
                Location = new Point(12, 14),
                BackColor = Theme.Primary,
                ForeColor = Color.White,
                Font = Theme.FontH2(13f),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "?"
            };
            GraphicsPath avatarPath = new GraphicsPath();
            avatarPath.AddEllipse(0, 0, lblAvatar.Width, lblAvatar.Height);
            lblAvatar.Region = new Region(avatarPath);

            lblUserName = new Label
            {
                Location = new Point(62, 12),
                Size = new Size(150, 22),
                Font = Theme.FontBodyBold(10f),
                ForeColor = Color.White,
                Text = "Locked",
                AutoEllipsis = true
            };

            badgeUserRole = new PillBadge
            {
                Location = new Point(62, 36),
                Size = new Size(76, 20),
                PillBackColor = Color.FromArgb(37, 99, 235),
                PillForeColor = Color.White,
                Text = "Guest",
                Font = Theme.FontSmallBold(7.5f)
            };

            btnSwitchUser = new ModernButton
            {
                Text = "Switch User",
                Location = new Point(12, 72),
                Size = new Size(202, 34),
                Variant = ButtonVariant.Secondary,
                Font = Theme.FontSmallBold(9f),
                BorderRadius = 8
            };
            btnSwitchUser.Click += (s, e) =>
            {
                ReturnToDashboard();
                SetButtonsAccess(false);
                ShowLoginDialog();
            };

            userCard.Controls.Add(lblAvatar);
            userCard.Controls.Add(lblUserName);
            userCard.Controls.Add(badgeUserRole);
            userCard.Controls.Add(btnSwitchUser);

            sidebarPanel.Controls.Add(navStack);
            sidebarPanel.Controls.Add(brandPanel);
            sidebarPanel.Controls.Add(userCard);
            navStack.BringToFront();
        }

        private SidebarNavButton CreateNavItem(string icon, string text, int topY)
        {
            return new SidebarNavButton
            {
                IconText = icon,
                LabelText = text,
                Location = new Point(0, topY),
                Size = new Size(228, 44)
            };
        }

        private void BuildTopBarContents()
        {
            lblPageTitle = new Label
            {
                Text = "Dashboard",
                Font = Theme.FontH1(15.5f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(26, 12),
                AutoSize = true
            };

            lblPageSubtitle = new Label
            {
                Text = "Ski resort management overview",
                Font = Theme.FontSmall(9f),
                ForeColor = Theme.TextSecondary,
                Location = new Point(27, 40),
                AutoSize = true
            };

            topBarPanel.Controls.Add(lblPageTitle);
            topBarPanel.Controls.Add(lblPageSubtitle);

            Panel rightControls = new Panel
            {
                Size = new Size(390, 68),
                Dock = DockStyle.Right,
                BackColor = Color.Transparent
            };

            langMenu = new ContextMenuStrip();
            var ukItem = langMenu.Items.Add("🇺🇦 Українська мова");
            var enItem = langMenu.Items.Add("🇬🇧 English language");
            ukItem.Click += (s, e) => LocalizationManager.AppLanguage = "uk";
            enItem.Click += (s, e) => LocalizationManager.AppLanguage = "en";

            btnLanguage = new ModernButton
            {
                Text = "🌐 EN ▾",
                Location = new Point(10, 15),
                Size = new Size(125, 38),
                Variant = ButtonVariant.Secondary
            };
            btnLanguage.Click += (s, e) => langMenu.Show(btnLanguage, new Point(0, btnLanguage.Height + 4));

            btnRefresh = new ModernButton
            {
                Text = "🔄 Refresh",
                Location = new Point(145, 15),
                Size = new Size(120, 38),
                Variant = ButtonVariant.Secondary
            };
            btnRefresh.Click += (s, e) => RefreshActiveView();

            btnTopExit = new ModernButton
            {
                Text = "✕ Exit",
                Location = new Point(275, 15),
                Size = new Size(95, 38),
                Variant = ButtonVariant.Danger
            };
            btnTopExit.Click += (s, e) => Application.Exit();

            rightControls.Controls.Add(btnLanguage);
            rightControls.Controls.Add(btnRefresh);
            rightControls.Controls.Add(btnTopExit);
            topBarPanel.Controls.Add(rightControls);
        }

        private void BuildDashboardView()
        {
            dashboardPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgCanvas,
                AutoScroll = true,
                Padding = new Padding(26, 22, 26, 22)
            };
            Theme.EnableDoubleBuffer(dashboardPanel);
            workspacePanel.Controls.Add(dashboardPanel);

            RoundedPanel welcomeBanner = new RoundedPanel
            {
                Location = new Point(26, 22),
                Size = new Size(1040, 92),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                FillColor = Theme.SidebarBg,
                BorderColor = Theme.SidebarBg,
                BorderRadius = 14
            };

            lblDashWelcome = new Label
            {
                Text = "Welcome to SkiHotel Terminal",
                Font = Theme.FontH1(17f),
                ForeColor = Color.White,
                Location = new Point(24, 18),
                AutoSize = true
            };

            lblDashHint = new Label
            {
                Text = "Monitor resort capacity, confirm incoming requests, and chat with guests in real time.",
                Font = Theme.FontBody(10f),
                ForeColor = Theme.SidebarTextMuted,
                Location = new Point(25, 52),
                AutoSize = true
            };

            welcomeBanner.Controls.Add(lblDashWelcome);
            welcomeBanner.Controls.Add(lblDashHint);
            dashboardPanel.Controls.Add(welcomeBanner);

            TableLayoutPanel kpiGrid = new TableLayoutPanel
            {
                Location = new Point(26, 130),
                Size = new Size(1040, 136),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Theme.BgCanvas,
                Margin = new Padding(0)
            };
            for (int i = 0; i < 4; i++)
            {
                kpiGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            }
            kpiGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            RoundedPanel cardOcc = CreateKpiCard(Theme.Primary, out lblKpiOccupiedTitle, out lblKpiOccupiedVal, out lblKpiOccupiedSub);
            pbOccupancy = new ModernProgressBar
            {
                Location = new Point(18, 108),
                Size = new Size(cardOcc.Width - 36, 8),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Maximum = 20,
                Value = 0,
                FillColor = Theme.Primary
            };
            cardOcc.Controls.Add(pbOccupancy);

            RoundedPanel cardInc = CreateKpiCard(Theme.Warning, out lblKpiIncomingTitle, out lblKpiIncomingVal, out lblKpiIncomingSub);

            RoundedPanel cardRat = CreateKpiCard(Theme.Success, out lblKpiRatingTitle, out lblKpiRatingVal, out lblKpiRatingSub);

            RoundedPanel cardBot = CreateKpiCard(Color.FromArgb(14, 165, 233), out lblKpiBotTitle, out lblKpiBotVal, out lblKpiBotSub);

            kpiGrid.Controls.Add(cardOcc, 0, 0);
            kpiGrid.Controls.Add(cardInc, 1, 0);
            kpiGrid.Controls.Add(cardRat, 2, 0);
            kpiGrid.Controls.Add(cardBot, 3, 0);
            dashboardPanel.Controls.Add(kpiGrid);

            lblQuickActionsTitle = new Label
            {
                Text = "Quick Actions",
                Font = Theme.FontH2(12f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(26, 282),
                AutoSize = true
            };
            dashboardPanel.Controls.Add(lblQuickActionsTitle);

            TableLayoutPanel actionsGrid = new TableLayoutPanel
            {
                Location = new Point(26, 312),
                Size = new Size(1040, 52),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Theme.BgCanvas
            };
            for (int i = 0; i < 4; i++) actionsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

            btnQuickOrder = CreateQuickActionBtn("➕ New Order", ButtonVariant.Primary);
            btnQuickClients = CreateQuickActionBtn("👥 Manage Bookings", ButtonVariant.Secondary);
            btnQuickEquip = CreateQuickActionBtn("🎿 Inventory", ButtonVariant.Secondary);
            btnQuickChat = CreateQuickActionBtn("💬 Telegram Chat", ButtonVariant.Secondary);

            btnQuickOrder.Click += (s, e) => OpenSection("Order", new OrderForm());
            btnQuickClients.Click += (s, e) => OpenSection("Clients", new ClientsForm());
            btnQuickEquip.Click += (s, e) => OpenSection("Equipment", new EquipmentForm());
            btnQuickChat.Click += (s, e) => OpenSection("BotChat", new BotChatForm());

            actionsGrid.Controls.Add(btnQuickOrder, 0, 0);
            actionsGrid.Controls.Add(btnQuickClients, 1, 0);
            actionsGrid.Controls.Add(btnQuickEquip, 2, 0);
            actionsGrid.Controls.Add(btnQuickChat, 3, 0);
            dashboardPanel.Controls.Add(actionsGrid);

            lblRecentTitle = new Label
            {
                Text = "Recent Bookings & Incoming Requests",
                Font = Theme.FontH2(12f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(26, 382),
                AutoSize = true
            };
            dashboardPanel.Controls.Add(lblRecentTitle);

            RoundedPanel recentCard = new RoundedPanel
            {
                Location = new Point(26, 412),
                Size = new Size(1040, 210),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 12,
                Padding = new Padding(14)
            };

            recentOrdersFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Theme.BgCard
            };
            recentCard.Controls.Add(recentOrdersFlow);
            dashboardPanel.Controls.Add(recentCard);

            lblSecurityFooter = new Label
            {
                Text = "Secured with SHA-256 & SQL LocalDB • SkiHotel Terminal v2.5",
                Font = Theme.FontSmall(8.5f),
                ForeColor = Theme.TextMuted,
                Location = new Point(26, 632),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
                AutoSize = true
            };
            dashboardPanel.Controls.Add(lblSecurityFooter);

            dashboardPanel.Resize += (s, e) =>
            {
                int w = Math.Max(600, dashboardPanel.ClientSize.Width - 52);
                welcomeBanner.Width = w;
                kpiGrid.Width = w;
                actionsGrid.Width = w;
                recentCard.Width = w;
                ResizeRecentRows();
            };
        }

        private RoundedPanel CreateKpiCard(Color accentColor, out Label lblTitle, out Label lblValue, out Label lblSub)
        {
            RoundedPanel card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 12, 0),
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 12,
                TopAccentColor = accentColor,
                TopAccentHeight = 4
            };

            lblTitle = new Label
            {
                Text = "Metric",
                Font = Theme.FontSmallBold(9f),
                ForeColor = Theme.TextSecondary,
                Location = new Point(18, 18),
                AutoSize = true
            };

            lblValue = new Label
            {
                Text = "—",
                Font = Theme.FontDisplay(22f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(16, 42),
                AutoSize = true
            };

            lblSub = new Label
            {
                Text = "",
                Font = Theme.FontSmall(8.5f),
                ForeColor = Theme.TextMuted,
                Location = new Point(18, 84),
                AutoSize = true
            };

            card.Controls.Add(lblTitle);
            card.Controls.Add(lblValue);
            card.Controls.Add(lblSub);
            return card;
        }

        private ModernButton CreateQuickActionBtn(string text, ButtonVariant variant)
        {
            return new ModernButton
            {
                Text = text,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 12, 0),
                Variant = variant,
                BorderRadius = 10,
                Font = Theme.FontBodyBold(10f)
            };
        }

        private void RefreshDashboardData()
        {
            if (string.IsNullOrEmpty(currentUsername)) return;

            bool isUk = LocalizationManager.AppLanguage == "uk";

            try
            {
                var orders = OrderService.GetAllOrders();
                var activeOrders = orders.Where(OrderService.IsActiveBooking).ToList();
                var incomingOrders = orders.Where(o => !o.ActualCheckOutAt.HasValue && o.Status != "CheckedOut" && (o.Status == "Incoming" || o.Status == "Waiting for Payment" || o.Status == "Вхідні" || o.Status == "Очікує оплати")).ToList();

                navClients.BadgeCount = incomingOrders.Count;

                int occupied = OrderService.GetOccupiedSpotsForDate(DateTime.Today);
                int freeSpots = Math.Max(0, OrderService.MaxCapacity - occupied);
                lblKpiOccupiedVal.Text = $"{occupied} / {OrderService.MaxCapacity}";
                lblKpiOccupiedSub.Text = isUk
                    ? $"Вільно на {DateTime.Today:dd.MM}: {freeSpots} | Заселення з {OrderService.GuaranteedCheckInHour:00}:00"
                    : $"Free on {DateTime.Today:dd.MM}: {freeSpots} | Check-in from {OrderService.GuaranteedCheckInHour:00}:00";
                pbOccupancy.Value = Math.Min(OrderService.MaxCapacity, occupied);
                pbOccupancy.FillColor = occupied >= 18 ? Theme.Danger : (occupied >= 14 ? Theme.Warning : Theme.Primary);

                lblKpiIncomingVal.Text = incomingOrders.Count.ToString();
                lblKpiIncomingSub.Text = incomingOrders.Count > 0
                    ? (isUk ? "Потребують розгляду" : "Pending review")
                    : (isUk ? "Нерозглянутих заявок немає" : "No pending requests");

                var reviews = ReviewService.GetAllReviews();
                if (reviews.Count > 0)
                {
                    double avg = reviews.Average(r => r.Rating);
                    lblKpiRatingVal.Text = $"{avg.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} ★";
                    lblKpiRatingSub.Text = isUk ? $"За результатами {reviews.Count} відгуків" : $"Based on {reviews.Count} reviews";
                }
                else
                {
                    lblKpiRatingVal.Text = "—";
                    lblKpiRatingSub.Text = isUk ? "Дані відсутні" : "No data";
                }

                var botClients = TelegramBotHandler.GetAllLinkedAccounts();
                lblKpiBotVal.Text = botClients.Count.ToString();
                lblKpiBotSub.Text = isUk ? "Зареєстрованих у Telegram" : "Registered in Telegram";

                var fin = OrderService.GetFinancialStats();
                lblDashHint.Text = isUk
                    ? $"💳 Онлайн-перекази: {fin.totalOnline:N0} грн   |   💵 Готівка (офлайн): {fin.totalCash:N0} грн   |   ⏳ Очікує доплати (2-га пол.): {fin.totalPending:N0} грн"
                    : $"💳 Online transfers: {fin.totalOnline:N0} UAH   |   💵 Cash (offline): {fin.totalCash:N0} UAH   |   ⏳ Balance due (2nd half): {fin.totalPending:N0} UAH";

                recentOrdersFlow.Controls.Clear();
                var latest = orders.OrderByDescending(o => o.Id).Take(6).ToList();
                if (latest.Count == 0)
                {
                    Label lblNone = new Label
                    {
                        Text = isUk ? "Записи замовлень відсутні." : "No booking records available.",
                        Font = Theme.FontBody(10f),
                        ForeColor = Theme.TextMuted,
                        Padding = new Padding(8, 12, 8, 8),
                        AutoSize = true
                    };
                    recentOrdersFlow.Controls.Add(lblNone);
                }
                else
                {
                    foreach (var o in latest)
                    {
                        recentOrdersFlow.Controls.Add(CreateRecentOrderRow(o, isUk));
                    }
                    ResizeRecentRows();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Dashboard refresh error: " + ex.Message);
            }
        }

        private Panel CreateRecentOrderRow(Order o, bool isUk)
        {
            int rowWidth = Math.Max(400, recentOrdersFlow.ClientSize.Width - 24);
            Panel row = new Panel
            {
                Size = new Size(rowWidth, 44),
                BackColor = Theme.BgSubtle,
                Margin = new Padding(0, 0, 0, 6)
            };
            row.Paint += (s, e) =>
            {
                using (Pen p = new Pen(Theme.Border, 1f))
                {
                    e.Graphics.DrawRectangle(p, 0, 0, row.Width - 1, row.Height - 1);
                }
            };

            bool isCheckedOut = o.Status == "CheckedOut" || o.ActualCheckOutAt.HasValue;
            bool isIncoming = !isCheckedOut && (o.Status == "Incoming" || o.Status == "Waiting for Payment" || o.Status == "Вхідні" || o.Status == "Очікує оплати");

            Label lblId = new Label
            {
                Text = $"#{o.Id}",
                Font = Theme.FontBodyBold(9.5f),
                ForeColor = Theme.Primary,
                Location = new Point(12, 12),
                AutoSize = true
            };

            DateTime checkIn = OrderService.GetEffectiveCheckInDate(o);
            string payDetails = isUk
                ? $"Онлайн: {o.PaidOnline:0} | Готівка: {o.PaidCash:0}" + (o.RemainingBalance > 0 ? $" | Борг (2-га пол.): {o.RemainingBalance:0} грн" : " | Сплачено 100%")
                : $"Online: {o.PaidOnline:0} | Cash: {o.PaidCash:0}" + (o.RemainingBalance > 0 ? $" | Due (2nd half): {o.RemainingBalance:0} UAH" : " | Paid 100%");

            Label lblInfo = new Label
            {
                Text = $"{o.ClientName}  |  {checkIn:dd.MM.yyyy} ({o.SkiPassDays} {(isUk ? "дн." : "d.")})  |  {payDetails}",
                Font = Theme.FontBody(9f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(62, 12),
                Size = new Size(Math.Max(260, rowWidth - 330), 20),
                AutoEllipsis = true
            };

            Label lblPrice = new Label
            {
                Text = $"{o.TotalPrice:0} {(isUk ? "грн" : "UAH")}",
                Font = Theme.FontBodyBold(9.5f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(rowWidth - 250, 12),
                Size = new Size(105, 20),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            PillBadge statusBadge = new PillBadge
            {
                Location = new Point(rowWidth - 135, 10),
                Size = new Size(122, 24),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                PillBackColor = isCheckedOut ? Theme.BgCard : (o.IsHalfPaid ? Theme.WarningSoft : (isIncoming ? Theme.WarningSoft : Theme.SuccessSoft)),
                PillForeColor = isCheckedOut ? Theme.TextSecondary : (o.IsHalfPaid ? Theme.Warning : (isIncoming ? Theme.Warning : Theme.Success)),
                Text = isCheckedOut
                    ? (isUk ? "Виселений" : "Checked Out")
                    : (o.IsHalfPaid
                        ? (isUk ? "🌗 1/2 сплачено" : "🌗 1/2 Paid")
                        : (isIncoming
                            ? (isUk ? "⏳ Очікує" : "⏳ Pending")
                            : (o.ActualCheckInAt.HasValue
                                ? (isUk ? "✓ Проживає" : "✓ Checked In")
                                : (isUk ? "✓ Підтверджено" : "✓ Confirmed"))))
            };

            row.Controls.Add(lblId);
            row.Controls.Add(lblInfo);
            row.Controls.Add(lblPrice);
            row.Controls.Add(statusBadge);
            return row;
        }

        private void ResizeRecentRows()
        {
            if (recentOrdersFlow == null) return;
            int w = Math.Max(400, recentOrdersFlow.ClientSize.Width - 24);
            foreach (Control c in recentOrdersFlow.Controls)
            {
                if (c is Panel) c.Width = w;
            }
        }

        private void RefreshActiveView()
        {
            if (activeChildForm == null)
            {
                RefreshDashboardData();
            }
            else
            {
                if (activeSection == "Order") OpenSection("Order", new OrderForm());
                else if (activeSection == "Clients") OpenSection("Clients", new ClientsForm());
                else if (activeSection == "Equipment") OpenSection("Equipment", new EquipmentForm());
                else if (activeSection == "Reviews") OpenSection("Reviews", new ReviewsForm());
                else if (activeSection == "BotChat") OpenSection("BotChat", new BotChatForm());
                else activeChildForm.Refresh();
            }

            string oldText = btnRefresh.Text;
            btnRefresh.Text = LocalizationManager.AppLanguage == "uk" ? "✓ Оновлено" : "✓ Updated";
            Timer t = new Timer { Interval = 900 };
            t.Tick += (ts, te) => { btnRefresh.Text = oldText; t.Stop(); t.Dispose(); };
            t.Start();
        }

        private void OpenSection(string sectionKey, Form childForm)
        {
            if (activeChildForm != null)
            {
                Form prev = activeChildForm;
                activeChildForm = null;
                prev.Close();
                prev.Dispose();
            }

            activeSection = sectionKey;
            UpdateNavActiveState();
            UpdateHeaderForSection();

            activeChildForm = childForm;
            dashboardPanel.Visible = false;

            childForm.TopLevel = false;
            childForm.FormBorderStyle = FormBorderStyle.None;
            childForm.Dock = DockStyle.Fill;
            childForm.FormClosed += (s, args) =>
            {
                if (activeChildForm == childForm)
                {
                    ReturnToDashboard();
                }
            };

            workspacePanel.Controls.Add(childForm);
            childForm.BringToFront();
            childForm.Show();
        }

        private void ReturnToDashboard()
        {
            if (activeChildForm != null)
            {
                Form temp = activeChildForm;
                activeChildForm = null;
                temp.Close();
                temp.Dispose();
            }

            activeSection = "Dashboard";
            UpdateNavActiveState();
            UpdateHeaderForSection();
            dashboardPanel.Visible = true;
            dashboardPanel.BringToFront();
            RefreshDashboardData();
        }

        private void UpdateNavActiveState()
        {
            navDashboard.IsActive = activeSection == "Dashboard";
            navNewOrder.IsActive = activeSection == "Order";
            navClients.IsActive = activeSection == "Clients";
            navEquipment.IsActive = activeSection == "Equipment";
            navStatistics.IsActive = activeSection == "Reviews";
            navBotChat.IsActive = activeSection == "BotChat";
        }

        private void UpdateHeaderForSection()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";

            switch (activeSection)
            {
                case "Order":
                    lblPageTitle.Text = isUk ? "Нове замовлення" : "New Order";
                    lblPageSubtitle.Text = isUk ? "Підбір спорядження, проживання та розрахунок вартості" : "Equipment sizing, accommodation & pricing";
                    break;
                case "Clients":
                    lblPageTitle.Text = isUk ? "Клієнти та бронювання" : "Clients & Bookings";
                    lblPageSubtitle.Text = isUk ? "Підтвердження заявок і контроль завантаженості готелю" : "Approve incoming requests and track hotel capacity";
                    break;
                case "Equipment":
                    lblPageTitle.Text = isUk ? "Склад спорядження" : "Equipment Inventory";
                    lblPageSubtitle.Text = isUk ? "Залишки лиж, черевиків, палиць та інвентарю" : "Manage stock quantities across categories";
                    break;
                case "Reviews":
                    lblPageTitle.Text = isUk ? "Статистика та відгуки" : "Statistics & Reviews";
                    lblPageSubtitle.Text = isUk ? "Аналіз оцінок та коментарів гостей комплексу" : "Guest satisfaction rating and feedback";
                    break;
                case "BotChat":
                    lblPageTitle.Text = isUk ? "Чат з клієнтами (Telegram)" : "Telegram Client Chat";
                    lblPageSubtitle.Text = isUk ? "Живе спілкування з клієнтами бота в реальному часі" : "Real-time support chat with bot users";
                    break;
                default:
                    lblPageTitle.Text = isUk ? "Панель керування" : "Dashboard";
                    lblPageSubtitle.Text = isUk ? "Огляд стану комплексу та швидкий доступ" : "Resort overview & quick actions";
                    break;
            }
        }

        private void ApplyLanguage()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";

            lblBrandSubtitle.Text = isUk ? "Термінал управління" : "Management Terminal";
            btnLanguage.Text = isUk ? "🌐 УКР ▾" : "🌐 ENG ▾";
            btnRefresh.Text = isUk ? "🔄 Оновити" : "🔄 Refresh";
            btnTopExit.Text = isUk ? "✕ Вихід" : "✕ Exit";
            btnSwitchUser.Text = isUk ? "Змінити користувача" : "Switch User";

            navDashboard.LabelText = isUk ? "Головна" : "Dashboard";
            navNewOrder.LabelText = isUk ? "Нове замовлення" : "New Order";
            navClients.LabelText = isUk ? "Клієнти та броні" : "Clients & Bookings";
            navEquipment.LabelText = isUk ? "Спорядження" : "Equipment";
            navStatistics.LabelText = isUk ? "Статистика й відгуки" : "Reviews & Stats";
            navBotChat.LabelText = isUk ? "Чат Telegram" : "Telegram Chat";

            lblDashWelcome.Text = string.IsNullOrEmpty(currentUsername)
                ? (isUk ? "Система управління комплексом SkiHotel" : "SkiHotel Complex Management System")
                : (isUk ? $"Користувач: {currentUsername}" : $"Operator: {currentUsername}");
            lblDashHint.Text = isUk
                ? "Моніторинг завантаженості номерного фонду, обробка бронювань та комунікація з клієнтами."
                : "Occupancy monitoring, reservation processing, and client communications.";

            lblKpiOccupiedTitle.Text = isUk ? "ЗАЙНЯТІСТЬ ГОТЕЛЮ" : "HOTEL OCCUPANCY";
            lblKpiIncomingTitle.Text = isUk ? "ВХІДНІ ЗАЯВКИ" : "INCOMING REQUESTS";
            lblKpiRatingTitle.Text = isUk ? "СЕРЕДНЯ ОЦІНКА" : "AVERAGE RATING";
            lblKpiBotTitle.Text = isUk ? "КЛІЄНТИ В TELEGRAM" : "TELEGRAM CLIENTS";

            lblQuickActionsTitle.Text = isUk ? "Основні операції" : "Quick Operations";
            btnQuickOrder.Text = isUk ? "➕ Нове замовлення" : "➕ New Order";
            btnQuickClients.Text = isUk ? "👥 Заявки та броні" : "👥 Manage Bookings";
            btnQuickEquip.Text = isUk ? "🎿 Склад спорядження" : "🎿 Inventory";
            btnQuickChat.Text = isUk ? "💬 Чат із клієнтами" : "💬 Client Chat";

            lblRecentTitle.Text = isUk ? "Останні бронювання та заявки" : "Recent Bookings & Requests";
            lblSecurityFooter.Text = isUk
                ? "Шифрування даних AES-256 + HMAC та хешування паролів SHA-256 | SQL LocalDB"
                : "AES-256 + HMAC data encryption & SHA-256 password hashing | SQL LocalDB";

            if (string.IsNullOrEmpty(currentUsername))
            {
                lblUserName.Text = isUk ? "Не авторизовано" : "Not signed in";
                badgeUserRole.Text = isUk ? "Гість" : "Guest";
            }
            else
            {
                lblUserName.Text = currentUsername;
                badgeUserRole.Text = currentRole;
            }

            UpdateHeaderForSection();
            RefreshDashboardData();
        }

        private void SetButtonsAccess(bool access)
        {
            navDashboard.Enabled = access;
            navNewOrder.Enabled = access;
            navClients.Enabled = access;
            navEquipment.Enabled = access;
            navStatistics.Enabled = access;
            navBotChat.Enabled = access;
            btnQuickOrder.Enabled = access;
            btnQuickClients.Enabled = access;
            btnQuickEquip.Enabled = access;
            btnQuickChat.Enabled = access;
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            ShowLoginDialog();
        }

        private void ShowLoginDialog()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";

            Form loginForm = new Form
            {
                Width = 540,
                Height = 390,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                Text = isUk ? "SkiHotel — Авторизація" : "SkiHotel — Authorization",
                StartPosition = FormStartPosition.CenterScreen,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Theme.BgCanvas
            };

            Panel leftPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 175,
                BackColor = Theme.SidebarBg
            };

            Label lblDialogAvatar = new Label
            {
                Size = new Size(76, 76),
                Location = new Point(49, 98),
                BackColor = Theme.Primary,
                ForeColor = Color.White,
                Font = Theme.FontDisplay(24f),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "M"
            };
            GraphicsPath avatarPath = new GraphicsPath();
            avatarPath.AddEllipse(0, 0, lblDialogAvatar.Width, lblDialogAvatar.Height);
            lblDialogAvatar.Region = new Region(avatarPath);

            Label lblDialogBrand = new Label
            {
                Text = "SKI HOTEL",
                Font = Theme.FontH2(13f),
                ForeColor = Color.White,
                Location = new Point(0, 192),
                Size = new Size(175, 28),
                TextAlign = ContentAlignment.MiddleCenter
            };

            Label lblDialogTag = new Label
            {
                Text = isUk ? "Термінал персоналу" : "Staff Terminal",
                Font = Theme.FontSmall(8.5f),
                ForeColor = Theme.SidebarTextMuted,
                Location = new Point(0, 220),
                Size = new Size(175, 22),
                TextAlign = ContentAlignment.MiddleCenter
            };

            leftPanel.Controls.Add(lblDialogAvatar);
            leftPanel.Controls.Add(lblDialogBrand);
            leftPanel.Controls.Add(lblDialogTag);
            loginForm.Controls.Add(leftPanel);

            Label lblHeader = new Label
            {
                Left = 202,
                Top = 28,
                Text = isUk ? "Вхід у систему" : "Sign In to Terminal",
                Font = Theme.FontH1(15f),
                ForeColor = Theme.TextPrimary,
                AutoSize = true
            };

            Label lblSubHeader = new Label
            {
                Left = 204,
                Top = 58,
                Text = isUk ? "Оберіть профіль співробітника та введіть пароль" : "Choose staff profile and enter password",
                Font = Theme.FontSmall(9f),
                ForeColor = Theme.TextSecondary,
                AutoSize = true
            };

            Label lblUser = new Label
            {
                Left = 204,
                Top = 98,
                Text = isUk ? "Профіль користувача" : "User Profile",
                Font = Theme.FontSmallBold(9f),
                ForeColor = Theme.TextSecondary,
                AutoSize = true
            };

            ComboBox cmbUser = new ComboBox
            {
                Left = 204,
                Top = 122,
                Width = 292,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Theme.FontBody(10.5f),
                FlatStyle = FlatStyle.Flat
            };
            cmbUser.Items.AddRange(new object[] { "Markiv", "Muhalchuk", "Arendach" });
            cmbUser.SelectedIndex = 0;
            cmbUser.SelectedIndexChanged += (s, e) =>
            {
                if (cmbUser.SelectedItem != null)
                    lblDialogAvatar.Text = cmbUser.SelectedItem.ToString().Substring(0, 1).ToUpper();
            };

            Label lblPass = new Label
            {
                Left = 204,
                Top = 166,
                Text = isUk ? "Пароль доступу" : "Password",
                Font = Theme.FontSmallBold(9f),
                ForeColor = Theme.TextSecondary,
                AutoSize = true
            };

            ModernInputBox txtPassBox = new ModernInputBox
            {
                Left = 204,
                Top = 190,
                Width = 248,
                Height = 38,
                UseSystemPassword = true,
                Placeholder = isUk ? "Введіть пароль" : "Enter password"
            };

            ModernButton btnToggleEye = new ModernButton
            {
                Text = "👁",
                Left = 458,
                Top = 190,
                Size = new Size(38, 38),
                Variant = ButtonVariant.Secondary,
                BorderRadius = 8
            };
            btnToggleEye.Click += (s, e) =>
            {
                txtPassBox.UseSystemPassword = !txtPassBox.UseSystemPassword;
                txtPassBox.InnerTextBox.Focus();
            };

            Label lblError = new Label
            {
                Left = 204,
                Top = 236,
                Size = new Size(292, 22),
                Font = Theme.FontSmallBold(8.5f),
                ForeColor = Theme.Danger,
                Text = ""
            };

            ModernButton btnLogin = new ModernButton
            {
                Text = isUk ? "Увійти в термінал" : "Authorize & Sign In",
                Left = 204,
                Top = 270,
                Width = 292,
                Height = 42,
                Variant = ButtonVariant.Primary,
                BorderRadius = 9
            };

            bool authenticated = false;

            btnLogin.Click += (sender, args) =>
            {
                string inputUser = cmbUser.SelectedItem != null ? cmbUser.SelectedItem.ToString() : "";
                string inputPassHash = SecurityHelper.HashPassword(txtPassBox.Text);

                using (var conn = Database.GetConnection())
                {
                    conn.Open();
                    string query = "SELECT Role FROM Users WHERE Username = @u AND PasswordHash = @p";
                    using (var cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@u", inputUser);
                        cmd.Parameters.AddWithValue("@p", inputPassHash);

                        var roleResult = cmd.ExecuteScalar();
                        if (roleResult != null)
                        {
                            currentUsername = inputUser;
                            currentRole = roleResult.ToString();
                            authenticated = true;
                            loginForm.DialogResult = DialogResult.OK;
                            loginForm.Close();
                            return;
                        }
                    }
                }

                lblError.Text = isUk ? "Невірний пароль. Спробуйте ще раз." : "Incorrect password. Please try again.";
                txtPassBox.BorderColor = Theme.Danger;
                txtPassBox.Invalidate();
                txtPassBox.InnerTextBox.SelectAll();
                txtPassBox.InnerTextBox.Focus();
            };

            loginForm.Controls.Add(lblHeader);
            loginForm.Controls.Add(lblSubHeader);
            loginForm.Controls.Add(lblUser);
            loginForm.Controls.Add(cmbUser);
            loginForm.Controls.Add(lblPass);
            loginForm.Controls.Add(txtPassBox);
            loginForm.Controls.Add(btnToggleEye);
            loginForm.Controls.Add(lblError);
            loginForm.Controls.Add(btnLogin);
            loginForm.AcceptButton = btnLogin;

            loginForm.Shown += (s, e) => txtPassBox.InnerTextBox.Focus();
            loginForm.ShowDialog(this);

            if (authenticated)
            {
                SetButtonsAccess(true);
                lblAvatar.Text = currentUsername.Substring(0, 1).ToUpper();
                badgeUserRole.PillBackColor = currentRole == "Admin" ? Theme.Primary : Theme.Success;
                ApplyLanguage();
                ReturnToDashboard();
            }
            else if (string.IsNullOrEmpty(currentUsername))
            {
                Application.Exit();
            }
        }
    }
}