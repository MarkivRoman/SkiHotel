using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using SkiHotel.Models;
using SkiHotel.Services;
using SkiHotel.UI;

namespace SkiHotel.Forms
{
    public partial class ClientsForm : Form
    {
        private RoundedPanel toolbarCard;
        private ModernButton btnTabActive;
        private ModernButton btnTabIncoming;
        private ModernButton btnTabCheckedOut;
        private ModernInputBox txtSearch;
        private Label lblCapacity;
        private ModernProgressBar pbCapacity;

        private FlowLayoutPanel panelCardsContainer;

        private List<Order> allOrders = new List<Order>();
        private string currentTab = "ACTIVE";
        private const int MaxCapacity = OrderService.MaxCapacity;

        public ClientsForm()
        {
            InitializeComponent();
            Theme.EnableDoubleBuffer(this);
            SetupUI();
            LocalizationManager.LanguageChanged += ApplyLanguage;
            this.FormClosed += (s, e) => LocalizationManager.LanguageChanged -= ApplyLanguage;
            LoadData();
            ApplyLanguage();
        }

        private void SetupUI()
        {
            BackColor = Theme.BgCanvas;
            Font = Theme.FontBody(10f);

            toolbarCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Size = new Size(920, 112),
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 0,
                Padding = new Padding(26, 16, 26, 14)
            };

            btnTabActive = new ModernButton
            {
                Location = new Point(26, 16),
                Size = new Size(185, 38),
                Variant = ButtonVariant.Primary,
                BorderRadius = 9,
                Font = Theme.FontSmallBold(9f)
            };
            btnTabActive.Click += (s, e) =>
            {
                currentTab = "ACTIVE";
                UpdateTabStyles();
                RenderCards();
            };

            btnTabIncoming = new ModernButton
            {
                Location = new Point(219, 16),
                Size = new Size(195, 38),
                Variant = ButtonVariant.Secondary,
                BorderRadius = 9,
                Font = Theme.FontSmallBold(9f)
            };
            btnTabIncoming.Click += (s, e) =>
            {
                currentTab = "INCOMING";
                UpdateTabStyles();
                RenderCards();
            };

            btnTabCheckedOut = new ModernButton
            {
                Location = new Point(422, 16),
                Size = new Size(160, 38),
                Variant = ButtonVariant.Secondary,
                BorderRadius = 9,
                Font = Theme.FontSmallBold(9f)
            };
            btnTabCheckedOut.Click += (s, e) =>
            {
                currentTab = "CHECKEDOUT";
                UpdateTabStyles();
                RenderCards();
            };

            txtSearch = new ModernInputBox
            {
                Location = new Point(594, 16),
                Size = new Size(toolbarCard.Width - 620, 38),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Placeholder = "Search by name, phone, email, #ID..."
            };
            txtSearch.InputTextChanged += (s, e) => RenderCards();

            lblCapacity = new Label
            {
                Location = new Point(26, 68),
                AutoSize = true,
                Font = Theme.FontSmallBold(9.5f),
                ForeColor = Theme.TextSecondary,
                Text = "Free spots: 20 of 20"
            };

            pbCapacity = new ModernProgressBar
            {
                Location = new Point(470, 72),
                Size = new Size(220, 10),
                Maximum = MaxCapacity,
                Value = 0,
                FillColor = Theme.Success
            };

            toolbarCard.Controls.Add(btnTabActive);
            toolbarCard.Controls.Add(btnTabIncoming);
            toolbarCard.Controls.Add(btnTabCheckedOut);
            toolbarCard.Controls.Add(txtSearch);
            toolbarCard.Controls.Add(lblCapacity);
            toolbarCard.Controls.Add(pbCapacity);

            panelCardsContainer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Theme.BgCanvas,
                Padding = new Padding(26, 18, 26, 24)
            };
            Theme.EnableDoubleBuffer(panelCardsContainer);
            panelCardsContainer.Resize += (s, e) => ResizeCards();

            Controls.Add(panelCardsContainer);
            Controls.Add(toolbarCard);
            toolbarCard.SendToBack();
            panelCardsContainer.BringToFront();
        }

        private void ApplyLanguage()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";

            Text = isUk ? "Управління бронюваннями — SKI HOTEL" : "Booking Management — SKI HOTEL";
            txtSearch.Placeholder = isUk
                ? "Пошук за ім'ям, телефоном, email або #ID"
                : "Search by name, phone, email, or #ID";

            UpdateCountersAndTabs();
            RenderCards();
        }

        private void LoadData()
        {
            allOrders = OrderService.GetAllOrders();
            UpdateCountersAndTabs();
            RenderCards();
        }

        private bool IsActiveOrder(Order o)
        {
            return OrderService.IsActiveBooking(o);
        }

        private bool IsIncomingOrder(Order o)
        {
            return !o.ActualCheckOutAt.HasValue &&
                   o.Status != "CheckedOut" &&
                   (o.Status == "Incoming" || o.Status == "Waiting for Payment" || o.Status == "Вхідні" || o.Status == "Очікує оплати");
        }

        private bool IsCheckedOutOrder(Order o)
        {
            return o.Status == "CheckedOut" || o.ActualCheckOutAt.HasValue;
        }

        private void UpdateCountersAndTabs()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";
            int activeCount = allOrders.Count(IsActiveOrder);
            int incomingCount = allOrders.Count(IsIncomingOrder);
            int checkedOutCount = allOrders.Count(IsCheckedOutOrder);
            int occupiedToday = OrderService.GetOccupiedSpotsForDate(DateTime.Today);
            int freeToday = Math.Max(0, MaxCapacity - occupiedToday);

            btnTabActive.Text = isUk ? $"Активні ({activeCount})" : $"Active ({activeCount})";
            btnTabIncoming.Text = isUk ? $"Вхідні заявки ({incomingCount})" : $"Incoming ({incomingCount})";
            btnTabCheckedOut.Text = isUk ? $"Виселені ({checkedOutCount})" : $"Checked Out ({checkedOutCount})";

            lblCapacity.Text = isUk
                ? $"Зайнятість ({DateTime.Today:dd.MM.yyyy}): {occupiedToday} з {MaxCapacity} | Вільних: {freeToday} | Заселення з {OrderService.GuaranteedCheckInHour:00}:00"
                : $"Occupancy ({DateTime.Today:dd.MM.yyyy}): {occupiedToday} of {MaxCapacity} | Free: {freeToday} | Check-in {OrderService.GuaranteedCheckInHour:00}:00";

            pbCapacity.Value = Math.Min(MaxCapacity, occupiedToday);
            pbCapacity.FillColor = occupiedToday >= 18 ? Theme.Danger : (occupiedToday >= 14 ? Theme.Warning : Theme.Success);

            UpdateTabStyles();
        }

        private void UpdateTabStyles()
        {
            btnTabActive.Variant = currentTab == "ACTIVE" ? ButtonVariant.Primary : ButtonVariant.Secondary;
            btnTabIncoming.Variant = currentTab == "INCOMING" ? ButtonVariant.Primary : ButtonVariant.Secondary;
            btnTabCheckedOut.Variant = currentTab == "CHECKEDOUT" ? ButtonVariant.Primary : ButtonVariant.Secondary;
        }

        private void RenderCards()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";
            string q = (txtSearch.Text ?? "").Trim().ToLower();

            IEnumerable<Order> baseList;
            if (currentTab == "INCOMING") baseList = allOrders.Where(IsIncomingOrder);
            else if (currentTab == "CHECKEDOUT") baseList = allOrders.Where(IsCheckedOutOrder);
            else baseList = allOrders.Where(IsActiveOrder);

            if (!string.IsNullOrEmpty(q))
            {
                baseList = baseList.Where(o =>
                    ("#" + o.Id).Contains(q) ||
                    (o.ClientName ?? "").ToLower().Contains(q) ||
                    (o.Phone ?? "").ToLower().Contains(q) ||
                    (o.Email ?? "").ToLower().Contains(q)
                );
            }

            var orders = baseList.OrderByDescending(o => o.Id).ToList();

            panelCardsContainer.SuspendLayout();
            panelCardsContainer.Controls.Clear();

            if (orders.Count == 0)
            {
                Label lblEmpty = new Label
                {
                    Text = isUk ? "Записів не знайдено." : "No records found.",
                    Font = Theme.FontBody(11f),
                    ForeColor = Theme.TextMuted,
                    AutoSize = true,
                    Padding = new Padding(8, 20, 8, 8)
                };
                panelCardsContainer.Controls.Add(lblEmpty);
                panelCardsContainer.ResumeLayout();
                return;
            }

            foreach (var order in orders)
            {
                panelCardsContainer.Controls.Add(CreateOrderCard(order));
            }
            ResizeCards();
            panelCardsContainer.ResumeLayout();
        }

        private void ResizeCards()
        {
            int w = Math.Max(780, panelCardsContainer.ClientSize.Width - 54);
            foreach (Control c in panelCardsContainer.Controls)
            {
                if (c is RoundedPanel)
                {
                    c.Width = w;
                }
            }
        }

        private RoundedPanel CreateOrderCard(Order order)
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";
            int cardW = Math.Max(780, panelCardsContainer.ClientSize.Width - 54);
            bool isIncomingTab = currentTab == "INCOMING";
            bool isCheckedOutTab = currentTab == "CHECKEDOUT";

            Color accentColor = isIncomingTab ? Theme.Warning : (isCheckedOutTab ? Theme.TextMuted : Theme.Success);

            RoundedPanel card = new RoundedPanel
            {
                Size = new Size(cardW, 172),
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 12,
                Margin = new Padding(0, 0, 0, 12),
                TopAccentColor = accentColor,
                TopAccentHeight = 3
            };

            PictureBox avatarBox = new PictureBox
            {
                Size = new Size(46, 46),
                Location = new Point(18, 20),
                BackColor = Color.Transparent
            };
            avatarBox.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Color avBg = isIncomingTab ? Theme.WarningSoft : (isCheckedOutTab ? Theme.BgSubtle : Theme.PrimarySoft);
                Color avFg = isIncomingTab ? Theme.Warning : (isCheckedOutTab ? Theme.TextSecondary : Theme.Primary);
                using (SolidBrush brush = new SolidBrush(avBg))
                {
                    e.Graphics.FillEllipse(brush, 0, 0, 45, 45);
                }
                string initial = string.IsNullOrEmpty(order.ClientName) ? "?" : order.ClientName.Substring(0, 1).ToUpper();
                TextRenderer.DrawText(e.Graphics, initial, Theme.FontH2(14f), new Rectangle(0, 0, 46, 46), avFg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };

            Label lblOrderId = new Label
            {
                Text = $"#{order.Id}",
                Font = Theme.FontSmallBold(9f),
                ForeColor = Theme.Primary,
                Location = new Point(76, 18),
                AutoSize = true
            };

            Label lblName = new Label
            {
                Text = order.ClientName,
                Font = Theme.FontH2(12.5f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(120, 15),
                Size = new Size(340, 24),
                AutoEllipsis = true
            };

            DateTime checkIn = OrderService.GetEffectiveCheckInDate(order);
            DateTime checkOut = OrderService.GetEffectiveCheckOutDate(order);
            string checkInTime = string.IsNullOrWhiteSpace(order.GuaranteedCheckInTime)
                ? $"{OrderService.GuaranteedCheckInHour:00}:00"
                : order.GuaranteedCheckInTime;
            string cur = isUk ? "грн" : "UAH";

            Label lblContacts = new Label
            {
                Text = isUk
                    ? $"📞 {order.Phone}  •  ✉ {order.Email}  •  План: {checkIn:dd.MM.yyyy} (з {checkInTime}) → {checkOut:dd.MM.yyyy HH:mm}"
                    : $"📞 {order.Phone}  •  ✉ {order.Email}  •  Planned: {checkIn:dd.MM.yyyy} (from {checkInTime}) → {checkOut:dd.MM.yyyy HH:mm}",
                Font = Theme.FontSmall(9f),
                ForeColor = Theme.TextSecondary,
                Location = new Point(76, 43),
                Size = new Size(cardW - 280, 20),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true
            };

            string actualStayText;
            Color actualStayColor;
            if (order.ActualCheckOutAt.HasValue)
            {
                string inPart = order.ActualCheckInAt.HasValue
                    ? order.ActualCheckInAt.Value.ToString("dd.MM.yyyy HH:mm")
                    : (isUk ? "не вказано" : "not set");
                actualStayText = isUk
                    ? $"Заселився: {inPart}  |  Виселився: {order.ActualCheckOutAt.Value:dd.MM.yyyy HH:mm}"
                    : $"Checked in: {inPart}  |  Checked out: {order.ActualCheckOutAt.Value:dd.MM.yyyy HH:mm}";
                actualStayColor = Theme.TextSecondary;
            }
            else if (order.ActualCheckInAt.HasValue)
            {
                actualStayText = isUk
                    ? $"Заселився фактично: {order.ActualCheckInAt.Value:dd.MM.yyyy HH:mm} (проживає)"
                    : $"Checked in: {order.ActualCheckInAt.Value:dd.MM.yyyy HH:mm} (currently staying)";
                actualStayColor = Theme.Success;
            }
            else
            {
                actualStayText = isUk
                    ? "Фактичне заселення та виселення ще не зафіксовані"
                    : "Actual check-in / check-out not recorded yet";
                actualStayColor = Theme.TextMuted;
            }

            Label lblActualStay = new Label
            {
                Text = actualStayText,
                Font = Theme.FontSmallBold(8.5f),
                ForeColor = actualStayColor,
                Location = new Point(76, 65),
                Size = new Size(cardW - 360, 18),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true
            };

            bool ownEq = order.HasEquipment == "Yes" || order.HasEquipment == "Так";
            bool hasHotel = order.HotelRoom == "Yes" || order.HotelRoom == "Так";

            string equipSummary = ownEq
                ? (isUk ? "Власне спорядження" : "Own equipment")
                : (isUk
                    ? $"Прокат: {order.Skis}, {order.Boots}, {order.Poles}"
                    : $"Rental: {order.Skis}, {order.Boots}, {order.Poles}");

            FlowLayoutPanel pillsRow = new FlowLayoutPanel
            {
                Location = new Point(74, 90),
                Size = new Size(cardW - 510, 62),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Theme.BgCard
            };

            pillsRow.Controls.Add(MakeServicePill($"📅 {order.SkiPassDays} {(isUk ? "дн." : "d.")}", Theme.PrimarySoft, Theme.Primary));

            if (order.PaidOnline > 0)
            {
                pillsRow.Controls.Add(MakeServicePill(
                    isUk ? $"💳 Онлайн: {order.PaidOnline:N0} {cur}" : $"💳 Online: {order.PaidOnline:N0} {cur}",
                    Theme.PrimarySoft, Theme.Primary));
            }
            if (order.PaidCash > 0)
            {
                pillsRow.Controls.Add(MakeServicePill(
                    isUk ? $"💵 Готівка: {order.PaidCash:N0} {cur}" : $"💵 Cash: {order.PaidCash:N0} {cur}",
                    Theme.SuccessSoft, Theme.Success));
            }
            if (order.RemainingBalance > 0)
            {
                pillsRow.Controls.Add(MakeServicePill(
                    isUk ? $"⏳ Борг (2-га пол.): {order.RemainingBalance:N0} {cur}" : $"⏳ Due: {order.RemainingBalance:N0} {cur}",
                    Theme.DangerSoft, Theme.Danger));
            }
            else if (order.TotalPrice > 0)
            {
                pillsRow.Controls.Add(MakeServicePill(
                    isUk ? "✓ Сплачено 100%" : "✓ Paid 100%",
                    Theme.SuccessSoft, Theme.Success));
            }

            pillsRow.Controls.Add(MakeServicePill(
                hasHotel ? (isUk ? "🏨 Готель" : "🏨 Hotel") : (isUk ? "Без готелю" : "No Hotel"),
                hasHotel ? Theme.SuccessSoft : Theme.BgSubtle,
                hasHotel ? Theme.Success : Theme.TextSecondary));
            if (order.Breakfast)
                pillsRow.Controls.Add(MakeServicePill(isUk ? "🍳 Сніданок" : "🍳 Breakfast", Theme.WarningSoft, Theme.Warning));
            if (order.Sauna)
                pillsRow.Controls.Add(MakeServicePill(isUk ? "🔥 Сауна" : "🔥 Sauna", Theme.DangerSoft, Theme.Danger));
            pillsRow.Controls.Add(MakeServicePill("🎿 " + equipSummary, Theme.BgSubtle, Theme.TextSecondary, 210));

            Label lblDate = new Label
            {
                Text = order.CreatedAt.ToString("dd.MM.yyyy HH:mm"),
                Font = Theme.FontSmall(8.5f),
                ForeColor = Theme.TextMuted,
                Location = new Point(cardW - 180, 16),
                Size = new Size(160, 18),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            Label lblPrice = new Label
            {
                Text = $"{order.TotalPrice:N0} {cur}",
                Font = Theme.FontH1(14f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(cardW - 190, 38),
                Size = new Size(170, 28),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            if (isIncomingTab)
            {
                ModernButton btnApprove = new ModernButton
                {
                    Text = isUk ? "✓ Підтвердити" : "✓ Approve",
                    Location = new Point(cardW - 266, 114),
                    Size = new Size(132, 36),
                    Anchor = AnchorStyles.Top | AnchorStyles.Right,
                    Variant = ButtonVariant.Success
                };
                btnApprove.Click += (s, e) =>
                {
                    int freeOnRange = OrderService.GetFreeSpotsForRange(checkIn, order.SkiPassDays, order.Id);
                    if (freeOnRange <= 0)
                    {
                        MessageBox.Show(
                            isUk
                                ? $"Досягнуто встановлений ліміт місткості (20 місць) на період {checkIn:dd.MM.yyyy} - {checkOut:dd.MM.yyyy}. Підтвердження неможливе."
                                : $"Maximum capacity (20 spots) has been reached for {checkIn:dd.MM.yyyy} - {checkOut:dd.MM.yyyy}. Approval cannot be completed.",
                            isUk ? "Обмеження місткості" : "Capacity Limit",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning
                        );
                        return;
                    }
                    OrderService.UpdateOrderStatus(order.Id, "Booked");
                    LoadData();
                };
                card.Controls.Add(btnApprove);
            }
            else if (!isCheckedOutTab)
            {
                ModernButton btnCheckIn = new ModernButton
                {
                    Text = order.ActualCheckInAt.HasValue
                        ? (isUk ? "Час заїзду" : "Edit Check-In")
                        : (isUk ? "Заселити" : "Check In"),
                    Location = new Point(cardW - 368, 114),
                    Size = new Size(114, 36),
                    Anchor = AnchorStyles.Top | AnchorStyles.Right,
                    Variant = order.ActualCheckInAt.HasValue ? ButtonVariant.Secondary : ButtonVariant.Primary,
                    Font = Theme.FontSmallBold(9f)
                };
                btnCheckIn.Click += (s, e) => OpenManualStayDialog(order, "CHECKIN");

                ModernButton btnCheckOut = new ModernButton
                {
                    Text = isUk ? "Виселити" : "Check Out",
                    Location = new Point(cardW - 246, 114),
                    Size = new Size(112, 36),
                    Anchor = AnchorStyles.Top | AnchorStyles.Right,
                    Variant = ButtonVariant.Warning,
                    Font = Theme.FontSmallBold(9f)
                };
                btnCheckOut.Click += (s, e) => OpenManualStayDialog(order, "CHECKOUT");

                card.Controls.Add(btnCheckIn);
                card.Controls.Add(btnCheckOut);
            }
            else
            {
                ModernButton btnEditTimes = new ModernButton
                {
                    Text = isUk ? "Редагувати час" : "Edit Times",
                    Location = new Point(cardW - 266, 114),
                    Size = new Size(132, 36),
                    Anchor = AnchorStyles.Top | AnchorStyles.Right,
                    Variant = ButtonVariant.Secondary,
                    Font = Theme.FontSmallBold(9f)
                };
                btnEditTimes.Click += (s, e) => OpenManualStayDialog(order, "BOTH");
                card.Controls.Add(btnEditTimes);
            }

            ModernButton btnDelete = new ModernButton
            {
                Text = isIncomingTab ? (isUk ? "Відхилити" : "Reject") : (isUk ? "Видалити" : "Delete"),
                Location = new Point(cardW - 124, 114),
                Size = new Size(106, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Variant = ButtonVariant.Danger
            };
            btnDelete.Click += (s, e) =>
            {
                string question = isUk
                    ? $"Ви впевнені, що хочете {(isIncomingTab ? "відхилити" : "видалити")} замовлення #{order.Id} ({order.ClientName})?"
                    : $"Are you sure you want to {(isIncomingTab ? "reject" : "delete")} order #{order.Id} ({order.ClientName})?";

                var result = MessageBox.Show(
                    question,
                    isUk ? "Підтвердження" : "Confirmation",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question
                );
                if (result == DialogResult.Yes)
                {
                    OrderService.DeleteOrder(order.Id);
                    LoadData();
                }
            };

            card.Controls.Add(avatarBox);
            card.Controls.Add(lblOrderId);
            card.Controls.Add(lblName);
            card.Controls.Add(lblContacts);
            card.Controls.Add(lblActualStay);
            card.Controls.Add(pillsRow);
            card.Controls.Add(lblDate);
            card.Controls.Add(lblPrice);
            card.Controls.Add(btnDelete);

            return card;
        }

        private void OpenManualStayDialog(Order order, string mode)
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";

            string titleText;
            if (mode == "CHECKIN")
                titleText = isUk ? $"Заселення клієнта — Замовлення #{order.Id}" : $"Client Check-In — Order #{order.Id}";
            else if (mode == "CHECKOUT")
                titleText = isUk ? $"Виселення клієнта — Замовлення #{order.Id}" : $"Client Check-Out — Order #{order.Id}";
            else
                titleText = isUk ? $"Фактичний час проживання — #{order.Id}" : $"Actual Stay Times — #{order.Id}";

            Form dlg = new Form
            {
                Width = 460,
                Height = mode == "BOTH" ? 320 : 250,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                Text = titleText,
                BackColor = Theme.BgCanvas
            };

            Label lblClient = new Label
            {
                Text = $"{order.ClientName} ({order.Phone})",
                Font = Theme.FontH2(11f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(22, 18),
                Size = new Size(400, 24),
                AutoEllipsis = true
            };
            dlg.Controls.Add(lblClient);

            DateTimePicker dtpIn = null;
            DateTimePicker dtpOut = null;

            if (mode == "CHECKIN" || mode == "BOTH")
            {
                Label lblIn = new Label
                {
                    Text = isUk ? "Дата та час заселення (ДД.ММ.РРРР ГГ:ХХ):" : "Check-in date and time (DD.MM.YYYY HH:MM):",
                    Font = Theme.FontSmallBold(9f),
                    ForeColor = Theme.TextSecondary,
                    Location = new Point(22, 54),
                    AutoSize = true
                };

                dtpIn = new DateTimePicker
                {
                    Location = new Point(22, 78),
                    Width = 240,
                    Format = DateTimePickerFormat.Custom,
                    CustomFormat = "dd.MM.yyyy HH:mm",
                    Value = order.ActualCheckInAt ?? DateTime.Now,
                    Font = Theme.FontBodyBold(10f)
                };

                ModernButton btnNowIn = new ModernButton
                {
                    Text = isUk ? "Зараз" : "Now",
                    Location = new Point(274, 75),
                    Size = new Size(146, 32),
                    Variant = ButtonVariant.Secondary,
                    Font = Theme.FontSmallBold(8.5f)
                };
                btnNowIn.Click += (s, e) => dtpIn.Value = DateTime.Now;

                dlg.Controls.Add(lblIn);
                dlg.Controls.Add(dtpIn);
                dlg.Controls.Add(btnNowIn);
            }

            if (mode == "CHECKOUT" || mode == "BOTH")
            {
                int topOffset = mode == "BOTH" ? 124 : 54;

                Label lblOut = new Label
                {
                    Text = isUk ? "Дата та час виселення (ДД.ММ.РРРР ГГ:ХХ):" : "Check-out date and time (DD.MM.YYYY HH:MM):",
                    Font = Theme.FontSmallBold(9f),
                    ForeColor = Theme.TextSecondary,
                    Location = new Point(22, topOffset),
                    AutoSize = true
                };

                dtpOut = new DateTimePicker
                {
                    Location = new Point(22, topOffset + 24),
                    Width = 240,
                    Format = DateTimePickerFormat.Custom,
                    CustomFormat = "dd.MM.yyyy HH:mm",
                    Value = order.ActualCheckOutAt ?? DateTime.Now,
                    Font = Theme.FontBodyBold(10f)
                };

                ModernButton btnNowOut = new ModernButton
                {
                    Text = isUk ? "Зараз" : "Now",
                    Location = new Point(274, topOffset + 21),
                    Size = new Size(146, 32),
                    Variant = ButtonVariant.Secondary,
                    Font = Theme.FontSmallBold(8.5f)
                };
                btnNowOut.Click += (s, e) => dtpOut.Value = DateTime.Now;

                dlg.Controls.Add(lblOut);
                dlg.Controls.Add(dtpOut);
                dlg.Controls.Add(btnNowOut);
            }

            int btnY = mode == "BOTH" ? 216 : 148;

            ModernButton btnCancel = new ModernButton
            {
                Text = isUk ? "Скасувати" : "Cancel",
                Location = new Point(160, btnY),
                Size = new Size(120, 38),
                Variant = ButtonVariant.Secondary
            };
            btnCancel.Click += (s, e) => dlg.Close();

            ModernButton btnSave = new ModernButton
            {
                Text = isUk ? "Зберегти" : "Save",
                Location = new Point(290, btnY),
                Size = new Size(130, 38),
                Variant = ButtonVariant.Success
            };
            btnSave.Click += (s, e) =>
            {
                if (mode == "CHECKIN")
                {
                    OrderService.SetActualCheckIn(order.Id, dtpIn.Value);
                }
                else if (mode == "CHECKOUT")
                {
                    if (order.ActualCheckInAt.HasValue && dtpOut.Value < order.ActualCheckInAt.Value)
                    {
                        MessageBox.Show(
                            isUk
                                ? "Час виселення не може бути раніше фактичного часу заселення."
                                : "Check-out time cannot be earlier than actual check-in time.",
                            isUk ? "Помилка часу" : "Invalid Time",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning
                        );
                        return;
                    }
                    OrderService.SetActualCheckOut(order.Id, dtpOut.Value);
                }
                else
                {
                    if (dtpOut.Value < dtpIn.Value)
                    {
                        MessageBox.Show(
                            isUk
                                ? "Час виселення не може бути раніше часу заселення."
                                : "Check-out time cannot be earlier than check-in time.",
                            isUk ? "Помилка часу" : "Invalid Time",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning
                        );
                        return;
                    }
                    OrderService.UpdateActualStayTimes(order.Id, dtpIn.Value, dtpOut.Value);
                }

                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
            };

            dlg.Controls.Add(btnCancel);
            dlg.Controls.Add(btnSave);
            dlg.AcceptButton = btnSave;

            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                LoadData();
            }
        }

        private PillBadge MakeServicePill(string text, Color bg, Color fg, int width = 0)
        {
            int calcW = width > 0 ? width : Math.Max(78, TextRenderer.MeasureText(text, Theme.FontSmallBold(8.5f)).Width + 18);
            return new PillBadge
            {
                Text = text,
                PillBackColor = bg,
                PillForeColor = fg,
                Size = new Size(calcW, 24),
                Margin = new Padding(0, 0, 6, 4)
            };
        }

        private void ClientsForm_Load(object sender, EventArgs e) { }
    }
}