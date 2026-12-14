using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using SkiHotel.Models;
using SkiHotel.Services;
using SkiHotel.UI;

namespace SkiHotel.Forms
{
    public partial class OrderForm : Form
    {
        private Panel scrollContainer;
        private TableLayoutPanel twoColGrid;

        private Label lblClientCardTitle;
        private Label lblPassCardTitle;
        private Label lblEquipmentCardTitle;
        private Label lblSummaryCardTitle;

        private PictureBox avatarBox;
        private Label lblName, lblPhone, lblEmail;
        private ModernInputBox txtName, txtPhone, txtEmail;

        private Label lblCheckInDate;
        private DateTimePicker dtpCheckIn;
        private Label lblDays;
        private NumericUpDown nudDays;
        private CheckBox chkHotel, chkBreakfast, chkSauna;
        private RoundedPanel availabilityPanel;
        private Label lblAvailabilityStatus;
        private Label lblCheckInGuarantee;

        private CheckBox chkOwnEquipment;
        private Label lblWeight, lblHeight, lblShoeSize, lblSkill;
        private NumericUpDown nudWeight, nudHeight, nudShoeSize;
        private ComboBox cmbSkill;
        private RoundedPanel equipPreviewPanel;
        private Label lblEquipPreviewHeader;
        private Label lblSkis, lblBoots, lblPoles;

        private PillBadge badgeBookingMode;
        private Label lblBreakdown;
        private Label lblTotalLabel, lblTotalValue;
        private Label lblPrepayInfo;
        private ModernButton btnReset, btnBook;

        private decimal currentTotal = 0;
        private decimal currentPrepayment = 0;
        private bool currentIsAdvance = false;
        private int currentFreeSpots = OrderService.MaxCapacity;
        private bool _isBookingSubmitted = false;

        public OrderForm()
        {
            InitializeComponent();
            Theme.EnableDoubleBuffer(this);
            CreateOrderForm();
            LocalizationManager.LanguageChanged += ApplyLanguage;
            this.FormClosed += (s, e) => LocalizationManager.LanguageChanged -= ApplyLanguage;
            ApplyLanguage();
            RecalculateLive();
        }

        private void CreateOrderForm()
        {
            BackColor = Theme.BgCanvas;
            Font = Theme.FontBody(10f);

            scrollContainer = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.BgCanvas,
                AutoScroll = true,
                Padding = new Padding(26, 20, 26, 26)
            };
            Theme.EnableDoubleBuffer(scrollContainer);
            Controls.Add(scrollContainer);

            twoColGrid = new TableLayoutPanel
            {
                Location = new Point(26, 20),
                Size = new Size(1020, 680),
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Theme.BgCanvas
            };
            twoColGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            twoColGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            twoColGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Panel leftCol = new Panel { Dock = DockStyle.Fill, BackColor = Theme.BgCanvas, Padding = new Padding(0, 0, 10, 0) };
            Panel rightCol = new Panel { Dock = DockStyle.Fill, BackColor = Theme.BgCanvas, Padding = new Padding(10, 0, 0, 0) };

            RoundedPanel clientCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 270,
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 12,
                TopAccentColor = Theme.Primary,
                TopAccentHeight = 4
            };

            lblClientCardTitle = new Label
            {
                Text = "Client Personal Data",
                Font = Theme.FontH2(12f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(20, 18),
                AutoSize = true
            };
            clientCard.Controls.Add(lblClientCardTitle);

            avatarBox = new PictureBox
            {
                Size = new Size(40, 40),
                Location = new Point(clientCard.Width - 60, 14),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                BackColor = Color.Transparent
            };
            avatarBox.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush brush = new SolidBrush(Theme.PrimarySoft))
                {
                    e.Graphics.FillEllipse(brush, 0, 0, 39, 39);
                }
                string nameText = txtName != null ? txtName.Text.Trim() : "";
                string initial = string.IsNullOrEmpty(nameText) ? "?" : nameText.Substring(0, 1).ToUpper();
                TextRenderer.DrawText(e.Graphics, initial, Theme.FontH2(12f), new Rectangle(0, 0, 40, 40), Theme.Primary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            clientCard.Controls.Add(avatarBox);

            lblName = AddFieldLabel(clientCard, "Full Name:", 58);
            txtName = new ModernInputBox
            {
                Location = new Point(20, 80),
                Size = new Size(clientCard.Width - 40, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Placeholder = "Ivan Petrenko"
            };
            txtName.InputTextChanged += (s, e) =>
            {
                txtName.BorderColor = Theme.Border;
                avatarBox.Invalidate();
            };

            lblPhone = AddFieldLabel(clientCard, "Phone:", 124);
            txtPhone = new ModernInputBox
            {
                Location = new Point(20, 146),
                Size = new Size(clientCard.Width - 40, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Placeholder = "+380XXXXXXXXX"
            };
            txtPhone.InputTextChanged += (s, e) => txtPhone.BorderColor = Theme.Border;

            lblEmail = AddFieldLabel(clientCard, "Email:", 190);
            txtEmail = new ModernInputBox
            {
                Location = new Point(20, 212),
                Size = new Size(clientCard.Width - 40, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Placeholder = "client@gmail.com"
            };
            txtEmail.InputTextChanged += (s, e) => txtEmail.BorderColor = Theme.Border;

            clientCard.Controls.Add(txtName);
            clientCard.Controls.Add(txtPhone);
            clientCard.Controls.Add(txtEmail);

            RoundedPanel passCard = new RoundedPanel
            {
                Location = new Point(0, 286),
                Size = new Size(leftCol.Width - 10, 376),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 12,
                TopAccentColor = Theme.Warning,
                TopAccentHeight = 4
            };

            lblPassCardTitle = new Label
            {
                Text = "Reservation & Accommodation",
                Font = Theme.FontH2(12f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(20, 18),
                AutoSize = true
            };
            passCard.Controls.Add(lblPassCardTitle);

            lblCheckInDate = new Label
            {
                Text = "Check-in Date (up to 1 year ahead):",
                Font = Theme.FontBodyBold(9.5f),
                ForeColor = Theme.TextSecondary,
                Location = new Point(20, 58),
                AutoSize = true
            };

            dtpCheckIn = new DateTimePicker
            {
                Location = new Point(passCard.Width - 150, 54),
                Width = 130,
                Format = DateTimePickerFormat.Short,
                MinDate = DateTime.Today,
                MaxDate = DateTime.Today.AddYears(1),
                Value = DateTime.Today,
                Font = Theme.FontBodyBold(9.5f),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            dtpCheckIn.ValueChanged += (s, e) => RecalculateLive();

            lblDays = new Label
            {
                Text = "Number of Days (1000 UAH/day):",
                Font = Theme.FontBodyBold(9.5f),
                ForeColor = Theme.TextSecondary,
                Location = new Point(20, 98),
                AutoSize = true
            };
            nudDays = new NumericUpDown
            {
                Location = new Point(passCard.Width - 110, 94),
                Width = 90,
                Minimum = 1,
                Maximum = 14,
                Value = 3,
                Font = Theme.FontBodyBold(10.5f),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                TextAlign = HorizontalAlignment.Center
            };
            nudDays.ValueChanged += (s, e) => RecalculateLive();

            chkHotel = new CheckBox
            {
                Text = "Hotel room (+2500 UAH/day)",
                Location = new Point(20, 134),
                Size = new Size(passCard.Width - 40, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = Theme.FontBody(10f),
                ForeColor = Theme.TextPrimary,
                Cursor = Cursors.Hand
            };
            chkHotel.CheckedChanged += (s, e) => RecalculateLive();

            chkBreakfast = new CheckBox
            {
                Text = "Breakfast (+300 UAH/day)",
                Location = new Point(20, 166),
                Size = new Size(passCard.Width - 40, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = Theme.FontBody(10f),
                ForeColor = Theme.TextPrimary,
                Cursor = Cursors.Hand
            };
            chkBreakfast.CheckedChanged += (s, e) => RecalculateLive();

            chkSauna = new CheckBox
            {
                Text = "Sauna (+500 UAH)",
                Location = new Point(20, 198),
                Size = new Size(passCard.Width - 40, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = Theme.FontBody(10f),
                ForeColor = Theme.TextPrimary,
                Cursor = Cursors.Hand
            };
            chkSauna.CheckedChanged += (s, e) => RecalculateLive();

            availabilityPanel = new RoundedPanel
            {
                Location = new Point(20, 236),
                Size = new Size(passCard.Width - 40, 122),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                FillColor = Theme.SuccessSoft,
                BorderColor = Color.FromArgb(187, 247, 208),
                BorderRadius = 10
            };

            lblAvailabilityStatus = new Label
            {
                Location = new Point(14, 12),
                Size = new Size(availabilityPanel.Width - 28, 42),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = Theme.FontBodyBold(9.5f),
                ForeColor = Theme.Success,
                Text = "Available spots: 20 of 20"
            };

            lblCheckInGuarantee = new Label
            {
                Location = new Point(14, 58),
                Size = new Size(availabilityPanel.Width - 28, 52),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = Theme.FontSmall(8.5f),
                ForeColor = Theme.TextSecondary,
                Text = "100% guaranteed check-in from 14:00"
            };

            availabilityPanel.Controls.Add(lblAvailabilityStatus);
            availabilityPanel.Controls.Add(lblCheckInGuarantee);

            passCard.Controls.Add(lblCheckInDate);
            passCard.Controls.Add(dtpCheckIn);
            passCard.Controls.Add(lblDays);
            passCard.Controls.Add(nudDays);
            passCard.Controls.Add(chkHotel);
            passCard.Controls.Add(chkBreakfast);
            passCard.Controls.Add(chkSauna);
            passCard.Controls.Add(availabilityPanel);

            leftCol.Controls.Add(passCard);
            leftCol.Controls.Add(clientCard);

            RoundedPanel equipCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 352,
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 12,
                TopAccentColor = Color.FromArgb(14, 165, 233),
                TopAccentHeight = 4
            };

            lblEquipmentCardTitle = new Label
            {
                Text = "Equipment & Sizing",
                Font = Theme.FontH2(12f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(20, 18),
                AutoSize = true
            };
            equipCard.Controls.Add(lblEquipmentCardTitle);

            chkOwnEquipment = new CheckBox
            {
                Text = "Client has own equipment (saves 800 UAH)",
                Location = new Point(20, 52),
                Size = new Size(equipCard.Width - 40, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = Theme.FontBodyBold(9.5f),
                ForeColor = Theme.Success,
                Cursor = Cursors.Hand
            };
            chkOwnEquipment.CheckedChanged += ChkOwnEquipment_CheckedChanged;
            equipCard.Controls.Add(chkOwnEquipment);

            lblWeight = AddInlineLabel(equipCard, "Weight (kg):", 94);
            nudWeight = CreateNumeric(equipCard, 90, 20, 200, 70);

            lblHeight = AddInlineLabel(equipCard, "Height (cm):", 130);
            nudHeight = CreateNumeric(equipCard, 126, 100, 230, 175);

            lblShoeSize = AddInlineLabel(equipCard, "Shoe Size:", 166);
            nudShoeSize = CreateNumeric(equipCard, 162, 30, 50, 42);

            lblSkill = AddInlineLabel(equipCard, "Skill Level:", 202);
            cmbSkill = new ComboBox
            {
                Location = new Point(equipCard.Width - 185, 198),
                Width = 165,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Theme.FontBody(10f)
            };
            cmbSkill.Items.AddRange(new string[] { "Beginner", "Intermediate", "Professional" });
            cmbSkill.SelectedIndex = 0;
            cmbSkill.SelectedIndexChanged += (s, e) => RecalculateLive();
            equipCard.Controls.Add(cmbSkill);

            nudWeight.ValueChanged += (s, e) => RecalculateLive();
            nudHeight.ValueChanged += (s, e) => RecalculateLive();
            nudShoeSize.ValueChanged += (s, e) => RecalculateLive();

            equipPreviewPanel = new RoundedPanel
            {
                Location = new Point(20, 238),
                Size = new Size(equipCard.Width - 40, 96),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                FillColor = Theme.PrimarySoft,
                BorderColor = Color.FromArgb(191, 219, 254),
                BorderRadius = 10
            };

            lblEquipPreviewHeader = new Label
            {
                Text = "Recommended Rental Set",
                Font = Theme.FontSmallBold(8.5f),
                ForeColor = Theme.Primary,
                Location = new Point(14, 10),
                AutoSize = true
            };

            lblSkis = new Label { Location = new Point(14, 34), AutoSize = true, Font = Theme.FontBodyBold(9.5f), ForeColor = Theme.TextPrimary };
            lblBoots = new Label { Location = new Point(14, 60), AutoSize = true, Font = Theme.FontBodyBold(9.5f), ForeColor = Theme.TextPrimary };
            lblPoles = new Label { Location = new Point(210, 34), AutoSize = true, Font = Theme.FontBodyBold(9.5f), ForeColor = Theme.TextPrimary };

            equipPreviewPanel.Controls.Add(lblEquipPreviewHeader);
            equipPreviewPanel.Controls.Add(lblSkis);
            equipPreviewPanel.Controls.Add(lblBoots);
            equipPreviewPanel.Controls.Add(lblPoles);
            equipCard.Controls.Add(equipPreviewPanel);

            RoundedPanel summaryCard = new RoundedPanel
            {
                Location = new Point(10, 368),
                Size = new Size(rightCol.Width - 10, 294),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 12,
                TopAccentColor = Theme.Success,
                TopAccentHeight = 4
            };

            lblSummaryCardTitle = new Label
            {
                Text = "Order Summary",
                Font = Theme.FontH2(12f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(20, 18),
                AutoSize = true
            };

            badgeBookingMode = new PillBadge
            {
                Location = new Point(summaryCard.Width - 220, 16),
                Size = new Size(200, 24),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                PillBackColor = Theme.PrimarySoft,
                PillForeColor = Theme.Primary,
                Text = "Check-in Today"
            };

            lblBreakdown = new Label
            {
                Text = "",
                Font = Theme.FontSmall(9f),
                ForeColor = Theme.TextSecondary,
                Location = new Point(20, 52),
                Size = new Size(summaryCard.Width - 40, 40),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            lblTotalLabel = new Label
            {
                Text = "Total Order Cost:",
                Font = Theme.FontBodyBold(10.5f),
                ForeColor = Theme.TextSecondary,
                Location = new Point(20, 102),
                AutoSize = true
            };

            lblTotalValue = new Label
            {
                Text = "0 UAH",
                Font = Theme.FontDisplay(18f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(summaryCard.Width - 220, 94),
                Size = new Size(200, 36),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            lblPrepayInfo = new Label
            {
                Text = "",
                Font = Theme.FontBodyBold(9.5f),
                ForeColor = Theme.Primary,
                Location = new Point(20, 140),
                Size = new Size(summaryCard.Width - 40, 74),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            btnReset = new ModernButton
            {
                Text = "Clear",
                Location = new Point(20, 232),
                Size = new Size(120, 40),
                Variant = ButtonVariant.Secondary
            };
            btnReset.Click += (s, e) => ResetForm();

            btnBook = new ModernButton
            {
                Text = "BOOK NOW",
                Location = new Point(152, 232),
                Size = new Size(summaryCard.Width - 172, 40),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Variant = ButtonVariant.Success
            };
            btnBook.Click += BtnBook_Click;

            summaryCard.Controls.Add(lblSummaryCardTitle);
            summaryCard.Controls.Add(badgeBookingMode);
            summaryCard.Controls.Add(lblBreakdown);
            summaryCard.Controls.Add(lblTotalLabel);
            summaryCard.Controls.Add(lblTotalValue);
            summaryCard.Controls.Add(lblPrepayInfo);
            summaryCard.Controls.Add(btnReset);
            summaryCard.Controls.Add(btnBook);

            rightCol.Controls.Add(summaryCard);
            rightCol.Controls.Add(equipCard);

            twoColGrid.Controls.Add(leftCol, 0, 0);
            twoColGrid.Controls.Add(rightCol, 1, 0);
            scrollContainer.Controls.Add(twoColGrid);

            scrollContainer.Resize += (s, e) =>
            {
                int w = Math.Max(780, scrollContainer.ClientSize.Width - 52);
                twoColGrid.Width = Math.Min(1160, w);
            };
        }

        private Label AddFieldLabel(Control parent, string text, int top)
        {
            Label lbl = new Label
            {
                Text = text,
                Location = new Point(20, top),
                AutoSize = true,
                Font = Theme.FontSmallBold(9f),
                ForeColor = Theme.TextSecondary
            };
            parent.Controls.Add(lbl);
            return lbl;
        }

        private Label AddInlineLabel(Control parent, string text, int top)
        {
            Label lbl = new Label
            {
                Text = text,
                Location = new Point(20, top),
                AutoSize = true,
                Font = Theme.FontBody(9.5f),
                ForeColor = Theme.TextSecondary
            };
            parent.Controls.Add(lbl);
            return lbl;
        }

        private NumericUpDown CreateNumeric(Control parent, int top, int min, int max, int val)
        {
            NumericUpDown nud = new NumericUpDown
            {
                Location = new Point(parent.Width - 120, top),
                Width = 100,
                Minimum = min,
                Maximum = max,
                Value = val,
                Font = Theme.FontBodyBold(10f),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                TextAlign = HorizontalAlignment.Center
            };
            parent.Controls.Add(nud);
            return nud;
        }

        private string GetSelectedSkillEnglish()
        {
            switch (cmbSkill.SelectedIndex)
            {
                case 1: return "Intermediate";
                case 2: return "Professional";
                default: return "Beginner";
            }
        }

        private void ApplyLanguage()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";

            lblClientCardTitle.Text = isUk ? "Особисті дані клієнта" : "Client Personal Data";
            lblPassCardTitle.Text = isUk ? "Резервування та проживання" : "Reservation & Accommodation";
            lblEquipmentCardTitle.Text = isUk ? "Параметри спорядження" : "Equipment & Sizing";
            lblSummaryCardTitle.Text = isUk ? "Підсумок замовлення" : "Order Summary";

            lblName.Text = isUk ? "ПІБ клієнта" : "Full Name";
            lblPhone.Text = isUk ? "Телефон" : "Phone";
            lblEmail.Text = "Email";

            txtName.Placeholder = isUk ? "Іван Петренко" : "Ivan Petrenko";

            lblCheckInDate.Text = isUk ? "Дата заїзду (до 1 року наперед):" : "Check-in Date (up to 1 year ahead):";
            lblDays.Text = isUk ? "Кількість днів (1000 грн/день):" : "Number of Days (1000 UAH/day):";
            chkHotel.Text = isUk ? "Номер у готелі (+2500 грн/день)" : "Hotel room (+2500 UAH/day)";
            chkBreakfast.Text = isUk ? "Сніданок (+300 грн/день)" : "Breakfast (+300 UAH/day)";
            chkSauna.Text = isUk ? "Сауна (+500 грн разово)" : "Sauna (+500 UAH flat)";

            chkOwnEquipment.Text = isUk ? "Власне спорядження (без прокату)" : "Own equipment (rental excluded)";
            lblWeight.Text = isUk ? "Вага (кг):" : "Weight (kg):";
            lblHeight.Text = isUk ? "Зріст (см):" : "Height (cm):";
            lblShoeSize.Text = isUk ? "Розмір взуття:" : "Shoe Size:";
            lblSkill.Text = isUk ? "Рівень катання:" : "Skill Level:";

            lblEquipPreviewHeader.Text = isUk ? "Підібраний комплект спорядження" : "Recommended Equipment Set";
            lblTotalLabel.Text = isUk ? "Загальна вартість:" : "Total Order Cost:";
            btnReset.Text = isUk ? "Очистити" : "Clear";

            if (_isBookingSubmitted)
                btnBook.Text = isUk ? "ВІДПРАВЛЕНО" : "SENT";
            else
                btnBook.Text = isUk ? "ЗАБРОНЮВАТИ" : "BOOK NOW";

            int selectedSkillIdx = cmbSkill.SelectedIndex;
            cmbSkill.Items.Clear();
            if (isUk)
                cmbSkill.Items.AddRange(new string[] { "Початківець", "Середній", "Професіонал" });
            else
                cmbSkill.Items.AddRange(new string[] { "Beginner", "Intermediate", "Professional" });
            cmbSkill.SelectedIndex = selectedSkillIdx >= 0 ? selectedSkillIdx : 0;

            RecalculateLive();
        }

        private void ChkOwnEquipment_CheckedChanged(object sender, EventArgs e)
        {
            bool enabled = !chkOwnEquipment.Checked;
            nudWeight.Enabled = enabled;
            nudHeight.Enabled = enabled;
            nudShoeSize.Enabled = enabled;
            cmbSkill.Enabled = enabled;
            RecalculateLive();
        }

        private void RecalculateLive()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";
            int days = (int)nudDays.Value;
            DateTime checkIn = dtpCheckIn.Value.Date;
            DateTime checkOut = checkIn.AddDays(days);

            decimal skipass = days * 1000m;
            decimal rental = chkOwnEquipment.Checked ? 0m : 800m;
            decimal hotel = chkHotel.Checked ? days * 2500m : 0m;
            decimal breakfast = chkBreakfast.Checked ? days * 300m : 0m;
            decimal sauna = chkSauna.Checked ? 500m : 0m;

            currentTotal = skipass + rental + hotel + breakfast + sauna;
            currentIsAdvance = checkIn > DateTime.Today;
            currentPrepayment = currentIsAdvance ? Math.Round(currentTotal * 0.5m, 0) : 0m;
            decimal remainder = currentTotal - currentPrepayment;

            if (chkOwnEquipment.Checked)
            {
                lblSkis.Text = isUk ? "Лижі: Власні" : "Skis: Own";
                lblBoots.Text = isUk ? "Черевики: Власні" : "Boots: Own";
                lblPoles.Text = isUk ? "Палиці: Власні" : "Poles: Own";
            }
            else
            {
                string skillEn = GetSelectedSkillEnglish();
                string skiLength = EquipmentService.GetSkiLength((double)nudHeight.Value, skillEn);
                string poleLength = EquipmentService.GetPoleLength((double)nudHeight.Value);
                string bootSize = EquipmentService.GetBootSize((int)nudShoeSize.Value);

                lblSkis.Text = isUk ? $"Лижі: {skiLength}" : $"Skis: {skiLength}";
                lblBoots.Text = isUk ? $"Черевики: {bootSize}" : $"Boots: {bootSize}";
                lblPoles.Text = isUk ? $"Палиці: {poleLength}" : $"Poles: {poleLength}";
            }

            currentFreeSpots = OrderService.GetFreeSpotsForRange(checkIn, days);
            int occupied = OrderService.MaxCapacity - currentFreeSpots;

            if (currentFreeSpots > 0)
            {
                availabilityPanel.FillColor = currentFreeSpots <= 4 ? Theme.WarningSoft : Theme.SuccessSoft;
                availabilityPanel.BorderColor = currentFreeSpots <= 4 ? Color.FromArgb(253, 230, 138) : Color.FromArgb(187, 247, 208);
                lblAvailabilityStatus.ForeColor = currentFreeSpots <= 4 ? Theme.Warning : Theme.Success;

                lblAvailabilityStatus.Text = isUk
                    ? $"Доступно місць на період {checkIn:dd.MM.yyyy} - {checkOut:dd.MM.yyyy}: {currentFreeSpots} з {OrderService.MaxCapacity} (зайнято: {occupied})."
                    : $"Available capacity for {checkIn:dd.MM.yyyy} - {checkOut:dd.MM.yyyy}: {currentFreeSpots} of {OrderService.MaxCapacity} (occupied: {occupied}).";

                lblCheckInGuarantee.Text = isUk
                    ? $"Гарантований час заселення: з {OrderService.GuaranteedCheckInHour:00}:00 ({checkIn:dd.MM.yyyy}).\nРозрахунковий час виїзду: до {OrderService.CheckOutHour:00}:00."
                    : $"Guaranteed check-in time: from {OrderService.GuaranteedCheckInHour:00}:00 ({checkIn:dd.MM.yyyy}).\nStandard check-out time: by {OrderService.CheckOutHour:00}:00.";
            }
            else
            {
                availabilityPanel.FillColor = Theme.DangerSoft;
                availabilityPanel.BorderColor = Color.FromArgb(254, 202, 202);
                lblAvailabilityStatus.ForeColor = Theme.Danger;

                lblAvailabilityStatus.Text = isUk
                    ? $"Вільні місця на період {checkIn:dd.MM.yyyy} - {checkOut:dd.MM.yyyy} відсутні (зайнято {OrderService.MaxCapacity} з {OrderService.MaxCapacity})."
                    : $"No capacity available for {checkIn:dd.MM.yyyy} - {checkOut:dd.MM.yyyy} ({OrderService.MaxCapacity} of {OrderService.MaxCapacity} occupied).";

                DateTime? nearest = OrderService.FindNearestAvailableDate(checkIn.AddDays(1), days);
                if (nearest.HasValue)
                {
                    lblCheckInGuarantee.Text = isUk
                        ? $"Найближча доступна дата заселення на {days} дн.: {nearest.Value:dd.MM.yyyy}, з {OrderService.GuaranteedCheckInHour:00}:00.\nОберіть іншу дату заїзду."
                        : $"Earliest available check-in date for {days} day(s): {nearest.Value:dd.MM.yyyy}, from {OrderService.GuaranteedCheckInHour:00}:00.\nPlease select another check-in date.";
                }
                else
                {
                    lblCheckInGuarantee.Text = isUk
                        ? "Вільні дати у межах 1 року відсутні для вказаної тривалості."
                        : "No available dates within 1 year for the selected duration.";
                }
            }

            string cur = isUk ? "грн" : "UAH";
            lblBreakdown.Text = isUk
                ? $"Скі-пас ({days} дн.): {skipass:0} {cur}  |  Прокат: {rental:0} {cur}  |  Готель: {hotel:0} {cur}  |  Додатково: {(breakfast + sauna):0} {cur}"
                : $"Ski-pass ({days} d.): {skipass:0} {cur}  |  Rental: {rental:0} {cur}  |  Hotel: {hotel:0} {cur}  |  Extras: {(breakfast + sauna):0} {cur}";

            lblTotalValue.Text = $"{currentTotal:N0} {cur}";

            if (currentIsAdvance)
            {
                badgeBookingMode.PillBackColor = Theme.WarningSoft;
                badgeBookingMode.PillForeColor = Theme.Warning;
                badgeBookingMode.Text = isUk ? "Попереднє бронювання" : "Advance Booking";

                lblPrepayInfo.ForeColor = Theme.Primary;
                lblPrepayInfo.Text = isUk
                    ? $"Обов'язкова передплата (50%): {currentPrepayment:N0} {cur}\n" +
                      $"Залишок до сплати при заселенні ({checkIn:dd.MM.yyyy}, з {OrderService.GuaranteedCheckInHour:00}:00): {remainder:N0} {cur}"
                    : $"Required prepayment (50%): {currentPrepayment:N0} {cur}\n" +
                      $"Balance due upon check-in ({checkIn:dd.MM.yyyy}, from {OrderService.GuaranteedCheckInHour:00}:00): {remainder:N0} {cur}";
            }
            else
            {
                badgeBookingMode.PillBackColor = Theme.PrimarySoft;
                badgeBookingMode.PillForeColor = Theme.Primary;
                badgeBookingMode.Text = isUk ? "Поточна дата" : "Same-Day Check-In";

                lblPrepayInfo.ForeColor = Theme.TextSecondary;
                lblPrepayInfo.Text = isUk
                    ? $"Дата заїзду: {checkIn:dd.MM.yyyy}, час заселення: з {OrderService.GuaranteedCheckInHour:00}:00.\n" +
                      $"Сума до сплати при оформленні: {currentTotal:N0} {cur}."
                    : $"Check-in date: {checkIn:dd.MM.yyyy}, check-in time: from {OrderService.GuaranteedCheckInHour:00}:00.\n" +
                      $"Amount due upon check-in: {currentTotal:N0} {cur}.";
            }

            if (!_isBookingSubmitted)
            {
                btnBook.Enabled = currentFreeSpots > 0;
                btnBook.Text = currentFreeSpots > 0
                    ? (isUk ? "ЗАБРОНЮВАТИ" : "BOOK NOW")
                    : (isUk ? "НЕМАЄ МІСЦЬ" : "NO SPOTS");
            }
        }

        private void ResetForm()
        {
            txtName.Text = "";
            txtPhone.Text = "";
            txtEmail.Text = "";
            dtpCheckIn.Value = DateTime.Today;
            nudDays.Value = 3;
            chkHotel.Checked = false;
            chkBreakfast.Checked = false;
            chkSauna.Checked = false;
            chkOwnEquipment.Checked = false;
            nudWeight.Value = 70;
            nudHeight.Value = 175;
            nudShoeSize.Value = 42;
            cmbSkill.SelectedIndex = 0;
            RecalculateLive();
        }

        private bool IsValidName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            return Regex.IsMatch(name.Trim(), @"^[a-zA-Zа-яА-ЯіІїЇєЄґҐ'\-\s]{2,50}$");
        }

        private bool IsValidPhone(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return false;
            if (phone.Any(char.IsLetter)) return false;
            string cleaned = Regex.Replace(phone.Trim(), @"[\s\-\(\)]", "");
            return Regex.IsMatch(cleaned, @"^(\+?38)?0\d{9}$");
        }

        private bool IsValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;
            return Regex.IsMatch(email.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$");
        }

        private bool ValidateClientInputs()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";

            if (!IsValidName(txtName.Text))
            {
                txtName.BorderColor = Theme.Danger;
                txtName.Invalidate();
                MessageBox.Show(
                    isUk
                        ? "Введіть коректне ПІБ клієнта (тільки літери, мінімум 2 символи, без цифр)."
                        : "Please enter a valid Full Name (letters only, at least 2 characters, no digits or symbols).",
                    isUk ? "Помилка валідації" : "Validation Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
                txtName.InnerTextBox.Focus();
                return false;
            }

            if (!IsValidPhone(txtPhone.Text))
            {
                txtPhone.BorderColor = Theme.Danger;
                txtPhone.Invalidate();
                MessageBox.Show(
                    isUk
                        ? "Введіть коректний номер телефону (наприклад, +380XXXXXXXXX або 0XXXXXXXXX)."
                        : "Please enter a valid phone number (e.g., +380XXXXXXXXX or 0XXXXXXXXX).",
                    isUk ? "Помилка валідації" : "Validation Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
                txtPhone.InnerTextBox.Focus();
                return false;
            }

            if (!IsValidEmail(txtEmail.Text))
            {
                txtEmail.BorderColor = Theme.Danger;
                txtEmail.Invalidate();
                MessageBox.Show(
                    isUk
                        ? "Введіть коректну електронну пошту (наприклад, client@gmail.com)."
                        : "Please enter a valid Email address (e.g., client@gmail.com).",
                    isUk ? "Помилка валідації" : "Validation Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
                txtEmail.InnerTextBox.Focus();
                return false;
            }

            return true;
        }

        private async void BtnBook_Click(object sender, EventArgs e)
        {
            if (_isBookingSubmitted) return;
            if (!ValidateClientInputs()) return;

            bool isUk = LocalizationManager.AppLanguage == "uk";
            RecalculateLive();

            DateTime checkInDate = dtpCheckIn.Value.Date;
            int days = (int)nudDays.Value;

            if (checkInDate < DateTime.Today || checkInDate > DateTime.Today.AddYears(1))
            {
                MessageBox.Show(
                    isUk
                        ? "Бронювання можливе від сьогодні і максимум на 1 рік наперед."
                        : "Reservations are allowed from today up to 1 year in advance.",
                    isUk ? "Некоректна дата" : "Invalid Date",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
                return;
            }

            if (OrderService.GetFreeSpotsForRange(checkInDate, days) <= 0)
            {
                MessageBox.Show(
                    isUk
                        ? $"Вільні місця на період {checkInDate:dd.MM.yyyy} - {checkInDate.AddDays(days):dd.MM.yyyy} відсутні."
                        : $"No capacity available for {checkInDate:dd.MM.yyyy} - {checkInDate.AddDays(days):dd.MM.yyyy}.",
                    isUk ? "Обмеження місткості" : "Capacity Unavailable",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
                return;
            }

            _isBookingSubmitted = true;
            btnBook.Enabled = false;
            btnBook.Text = isUk ? "ВІДПРАВКА..." : "SENDING...";

            try
            {
                string skill = GetSelectedSkillEnglish();

                Order order = new Order
                {
                    ClientName = txtName.Text.Trim(),
                    Phone = txtPhone.Text.Trim(),
                    Email = txtEmail.Text.Trim(),
                    HasEquipment = chkOwnEquipment.Checked ? "Yes" : "No",
                    Weight = nudWeight.Value.ToString() + " kg",
                    Height = nudHeight.Value.ToString() + " cm",
                    ShoeSize = nudShoeSize.Value.ToString(),
                    SkillLevel = skill,
                    SkiPassDays = days,
                    HotelRoom = chkHotel.Checked ? "Yes" : "No",
                    Breakfast = chkBreakfast.Checked,
                    Sauna = chkSauna.Checked,
                    TotalPrice = currentTotal,
                    CheckInDate = checkInDate.AddHours(OrderService.GuaranteedCheckInHour),
                    CheckOutDate = checkInDate.AddDays(days).AddHours(OrderService.CheckOutHour),
                    GuaranteedCheckInTime = $"{OrderService.GuaranteedCheckInHour:00}:00",
                    IsAdvanceBooking = currentIsAdvance,
                    PrepaymentAmount = currentPrepayment,
                    Status = "Incoming"
                };

                if (chkOwnEquipment.Checked)
                {
                    order.Skis = "Own";
                    order.Boots = "Own";
                    order.Poles = "Own";
                }
                else
                {
                    order.Skis = EquipmentService.GetSkiLength((double)nudHeight.Value, skill);
                    order.Boots = EquipmentService.GetBootSize((int)nudShoeSize.Value);
                    order.Poles = EquipmentService.GetPoleLength((double)nudHeight.Value);
                }
                DialogResult payChoice = MessageBox.Show(
                    isUk
                        ? $"Сума до сплати зараз: {(currentIsAdvance ? currentPrepayment : currentTotal):N0} грн.\n\nНатисніть «Так» — сплачено ГОТІВКОЮ (офлайн).\nНатисніть «Ні» — сплачено ОНЛАЙН (переказ на картку).\nНатисніть «Скасувати» — без оплати (очікує)."
                        : $"Amount due now: {(currentIsAdvance ? currentPrepayment : currentTotal):N0} UAH.\n\nYes = Paid CASH (offline)\nNo = Paid ONLINE (card transfer)\nCancel = Unpaid (pending)",
                    isUk ? "Фіксація оплати" : "Record Payment",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question
                );

                decimal amountNow = currentIsAdvance ? currentPrepayment : currentTotal;
                if (payChoice == DialogResult.Yes)
                {
                    order.PaidCash = amountNow;
                    order.PaymentMethod = "Cash";
                    order.Status = currentIsAdvance ? "Partially Paid" : "Booked";
                }
                else if (payChoice == DialogResult.No)
                {
                    order.PaidOnline = amountNow;
                    order.PaymentMethod = "Online";
                    order.Status = currentIsAdvance ? "Partially Paid" : "Booked";
                }

                OrderService.SaveOrder(order);

                OrderService.SaveOrder(order);
                await TelegramBotHandler.SendNewOrderNotificationAsync(order);

                btnBook.Text = isUk ? "ВІДПРАВЛЕНО" : "SENT";

                string prepayLine = order.IsAdvanceBooking
                    ? (isUk
                        ? $"\nПередплата (50%): {order.PrepaymentAmount:N0} грн\nЗалишок при заселенні: {(order.TotalPrice - order.PrepaymentAmount):N0} грн"
                        : $"\nPrepayment (50%): {order.PrepaymentAmount:N0} UAH\nBalance on check-in: {(order.TotalPrice - order.PrepaymentAmount):N0} UAH")
                    : "";

                MessageBox.Show(
                    isUk
                        ? $"Замовлення №{order.Id} зареєстровано.\n\nКлієнт: {order.ClientName}\nДата та час заїзду: {checkInDate:dd.MM.yyyy}, з {OrderService.GuaranteedCheckInHour:00}:00\nЗагальна сума: {order.TotalPrice:N0} грн{prepayLine}\nСтатус: Очікує підтвердження."
                        : $"Order #{order.Id} has been registered.\n\nClient: {order.ClientName}\nCheck-in date and time: {checkInDate:dd.MM.yyyy}, from {OrderService.GuaranteedCheckInHour:00}:00\nTotal amount: {order.TotalPrice:N0} UAH{prepayLine}\nStatus: Pending confirmation.",
                    isUk ? "Оформлення завершено" : "Order Registered",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );

                Close();
            }
            catch (Exception ex)
            {
                _isBookingSubmitted = false;
                btnBook.Enabled = true;
                btnBook.Text = isUk ? "ЗАБРОНЮВАТИ" : "BOOK NOW";
                MessageBox.Show(
                    isUk ? $"Помилка при оформленні замовлення: {ex.Message}" : $"Failed to submit booking: {ex.Message}",
                    isUk ? "Помилка" : "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        private void OrderForm_Load(object sender, EventArgs e) { }
    }
}