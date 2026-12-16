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
    public partial class ReviewsForm : Form
    {
        private RoundedPanel summaryCard;
        private Label lblBigScore;
        private Label lblBigStars;
        private Label lblReviewCount;
        private ModernProgressBar[] distBars = new ModernProgressBar[5];
        private Label[] distCounts = new Label[5];

        private RoundedPanel filterBar;
        private ModernButton btnFilterAll;
        private ModernButton btnFilterGood;
        private ModernButton btnFilterNeutral;
        private ModernButton btnFilterBad;
        private ModernInputBox txtSearch;

        private FlowLayoutPanel panelReviewsContainer;

        private List<Review> allReviews = new List<Review>();
        private string currentFilter = "ALL";

        public ReviewsForm()
        {
            InitializeComponent();
            Theme.EnableDoubleBuffer(this);
            SetupUI();
            LocalizationManager.LanguageChanged += ApplyLanguage;
            ReviewService.ReviewsChanged += OnReviewsChanged;
            this.FormClosed += (s, e) =>
            {
                LocalizationManager.LanguageChanged -= ApplyLanguage;
                ReviewService.ReviewsChanged -= OnReviewsChanged;
            };
            LoadReviews();
            ApplyLanguage();
        }

        private void SetupUI()
        {
            BackColor = Theme.BgCanvas;
            Font = Theme.FontBody(10f);

            summaryCard = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Height = 148,
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 0
            };

            lblBigScore = new Label
            {
                Text = "—",
                Font = Theme.FontDisplay(32f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(26, 20),
                Size = new Size(110, 54)
            };

            lblBigStars = new Label
            {
                Text = "☆☆☆☆☆",
                Font = Theme.FontH2(14f),
                ForeColor = Theme.Warning,
                Location = new Point(28, 76),
                AutoSize = true
            };

            lblReviewCount = new Label
            {
                Text = "0 reviews",
                Font = Theme.FontSmall(9.5f),
                ForeColor = Theme.TextSecondary,
                Location = new Point(28, 106),
                MaximumSize = new Size(340, 36),
                AutoSize = true
            };

            summaryCard.Controls.Add(lblBigScore);
            summaryCard.Controls.Add(lblBigStars);
            summaryCard.Controls.Add(lblReviewCount);

            for (int i = 0; i < 5; i++)
            {
                int stars = 5 - i;
                int y = 18 + i * 23;

                Label lblStar = new Label
                {
                    Text = $"{stars} ★",
                    Font = Theme.FontSmallBold(8.5f),
                    ForeColor = Theme.TextSecondary,
                    Location = new Point(385, y),
                    Size = new Size(34, 18)
                };

                ModernProgressBar bar = new ModernProgressBar
                {
                    Location = new Point(425, y + 4),
                    Size = new Size(280, 10),
                    Maximum = 100,
                    Value = 0,
                    FillColor = stars >= 4 ? Theme.Success : (stars == 3 ? Theme.Warning : Theme.Danger)
                };

                Label lblCount = new Label
                {
                    Text = "0",
                    Font = Theme.FontSmall(8.5f),
                    ForeColor = Theme.TextMuted,
                    Location = new Point(715, y),
                    Size = new Size(46, 18)
                };

                distBars[i] = bar;
                distCounts[i] = lblCount;

                summaryCard.Controls.Add(lblStar);
                summaryCard.Controls.Add(bar);
                summaryCard.Controls.Add(lblCount);
            }

            filterBar = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Size = new Size(900, 64),
                FillColor = Theme.BgSubtle,
                BorderColor = Theme.Border,
                BorderRadius = 0
            };

            btnFilterAll = CreateFilterBtn("All", 26, ButtonVariant.Primary, 95);
            btnFilterGood = CreateFilterBtn("Positive (4-5★)", 130, ButtonVariant.Secondary, 130);
            btnFilterNeutral = CreateFilterBtn("Neutral (3★)", 269, ButtonVariant.Secondary, 130);
            btnFilterBad = CreateFilterBtn("Negative (1-2★)", 408, ButtonVariant.Secondary, 125);

            btnFilterAll.Click += (s, e) => SetFilter("ALL");
            btnFilterGood.Click += (s, e) => SetFilter("GOOD");
            btnFilterNeutral.Click += (s, e) => SetFilter("NEUTRAL");
            btnFilterBad.Click += (s, e) => SetFilter("BAD");

            txtSearch = new ModernInputBox
            {
                Location = new Point(filterBar.Width - 296, 13),
                Size = new Size(270, 38),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Placeholder = "Search reviews..."
            };
            txtSearch.InputTextChanged += (s, e) => DisplayFilteredReviews();

            filterBar.Controls.Add(btnFilterAll);
            filterBar.Controls.Add(btnFilterGood);
            filterBar.Controls.Add(btnFilterNeutral);
            filterBar.Controls.Add(btnFilterBad);
            filterBar.Controls.Add(txtSearch);

            panelReviewsContainer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Theme.BgCanvas,
                Padding = new Padding(26, 18, 26, 24)
            };
            Theme.EnableDoubleBuffer(panelReviewsContainer);
            panelReviewsContainer.Resize += (s, e) => ResizeCards();

            Controls.Add(panelReviewsContainer);
            Controls.Add(filterBar);
            Controls.Add(summaryCard);
            panelReviewsContainer.BringToFront();
        }

        private ModernButton CreateFilterBtn(string text, int x, ButtonVariant variant, int width)
        {
            return new ModernButton
            {
                Text = text,
                Location = new Point(x, 14),
                Size = new Size(width, 36),
                Variant = variant,
                BorderRadius = 9,
                Font = Theme.FontSmallBold(9f)
            };
        }

        private void ApplyLanguage()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";

            Text = isUk ? "Відгуки клієнтів — SKI HOTEL" : "Customer Reviews — SKI HOTEL";
            btnFilterAll.Text = isUk ? "Усі" : "All";
            btnFilterGood.Text = isUk ? "Позитивні (4-5★)" : "Positive (4-5★)";
            btnFilterNeutral.Text = isUk ? "Нейтральні (3★)" : "Neutral (3★)";
            btnFilterBad.Text = isUk ? "Негативні (1-2★)" : "Negative (1-2★)";
            txtSearch.Placeholder = isUk ? "Пошук за іменем або текстом" : "Search by name or comment";

            UpdateSummary();
            DisplayFilteredReviews();
        }

        private void SetFilter(string filterType)
        {
            currentFilter = filterType;
            btnFilterAll.Variant = filterType == "ALL" ? ButtonVariant.Primary : ButtonVariant.Secondary;
            btnFilterGood.Variant = filterType == "GOOD" ? ButtonVariant.Primary : ButtonVariant.Secondary;
            btnFilterNeutral.Variant = filterType == "NEUTRAL" ? ButtonVariant.Primary : ButtonVariant.Secondary;
            btnFilterBad.Variant = filterType == "BAD" ? ButtonVariant.Primary : ButtonVariant.Secondary;
            DisplayFilteredReviews();
        }

        private void OnReviewsChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(LoadReviews)); } catch { }
                return;
            }
            LoadReviews();
        }

        private void LoadReviews()
        {
            allReviews = ReviewService.GetAllReviews();
            UpdateSummary();
            DisplayFilteredReviews();
        }

        private void UpdateSummary()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";

            if (allReviews == null || allReviews.Count == 0)
            {
                lblBigScore.Text = "0.0";
                lblBigStars.Text = "☆☆☆☆☆";
                lblReviewCount.Text = isUk ? "Немає відгуків" : "No reviews yet";
                for (int i = 0; i < 5; i++)
                {
                    distBars[i].Value = 0;
                    distCounts[i].Text = "0";
                }
                return;
            }

            double avgScore = allReviews.Average(r => r.Rating);
            double pct = (avgScore / 5.0) * 100.0;
            int filledStars = Math.Max(0, Math.Min(5, (int)Math.Round(avgScore)));

            lblBigScore.Text = avgScore.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            lblBigStars.Text = new string('★', filledStars) + new string('☆', 5 - filledStars);
            lblReviewCount.Text = isUk
                ? $"Кількість відгуків: {allReviews.Count} | Індекс задоволеності: {pct:0}%"
                : $"Reviews count: {allReviews.Count} | Satisfaction index: {pct:0}%";

            int total = allReviews.Count;
            for (int i = 0; i < 5; i++)
            {
                int starVal = 5 - i;
                int count = allReviews.Count(r => r.Rating == starVal);
                distBars[i].Value = (int)Math.Round((count * 100.0) / total);
                distCounts[i].Text = count.ToString();
            }
        }

        private void DisplayFilteredReviews()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";
            string q = (txtSearch.Text ?? "").Trim().ToLower();

            IEnumerable<Review> query = allReviews;
            if (currentFilter == "GOOD") query = query.Where(r => r.Rating >= 4);
            else if (currentFilter == "NEUTRAL") query = query.Where(r => r.Rating == 3);
            else if (currentFilter == "BAD") query = query.Where(r => r.Rating <= 2);

            if (!string.IsNullOrEmpty(q))
            {
                query = query.Where(r =>
                    (r.ClientName ?? "").ToLower().Contains(q) ||
                    (r.Comment ?? "").ToLower().Contains(q));
            }

            var filtered = query
                .OrderByDescending(r => r.UpdatedAt ?? r.CreatedAt)
                .ThenByDescending(r => r.Id)
                .ToList();

            panelReviewsContainer.SuspendLayout();
            panelReviewsContainer.Controls.Clear();

            if (filtered.Count == 0)
            {
                Label lblEmpty = new Label
                {
                    Text = isUk ? "Відгуків за цим фільтром не знайдено." : "No reviews found for this filter.",
                    Font = Theme.FontBody(11f),
                    ForeColor = Theme.TextMuted,
                    AutoSize = true,
                    Padding = new Padding(6, 18, 6, 6)
                };
                panelReviewsContainer.Controls.Add(lblEmpty);
                panelReviewsContainer.ResumeLayout();
                return;
            }

            foreach (var review in filtered)
            {
                panelReviewsContainer.Controls.Add(CreateReviewCard(review, isUk));
            }
            ResizeCards();
            panelReviewsContainer.ResumeLayout();
        }

        private void ResizeCards()
        {
            int w = Math.Max(700, panelReviewsContainer.ClientSize.Width - 54);
            foreach (Control c in panelReviewsContainer.Controls)
            {
                if (c is RoundedPanel) c.Width = w;
            }
        }

        private RoundedPanel CreateReviewCard(Review review, bool isUk)
        {
            int cardW = Math.Max(700, panelReviewsContainer.ClientSize.Width - 54);

            Color accent = review.Rating >= 4 ? Theme.Success : (review.Rating == 3 ? Theme.Warning : Theme.Danger);
            Color softBg = review.Rating >= 4 ? Theme.SuccessSoft : (review.Rating == 3 ? Theme.WarningSoft : Theme.DangerSoft);

            string commentText = string.IsNullOrWhiteSpace(review.Comment)
                ? (isUk ? "Без коментаря" : "No comment provided")
                : review.Comment.Trim();

            Size textSize = TextRenderer.MeasureText(
                commentText,
                Theme.FontBody(10f),
                new Size(Math.Max(400, cardW - 110), 0),
                TextFormatFlags.WordBreak
            );
            int cardHeight = Math.Max(104, 68 + textSize.Height + 18);

            RoundedPanel card = new RoundedPanel
            {
                Size = new Size(cardW, cardHeight),
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 12,
                Margin = new Padding(0, 0, 0, 12),
                TopAccentColor = accent,
                TopAccentHeight = 3
            };

            PictureBox avatarBox = new PictureBox
            {
                Size = new Size(42, 42),
                Location = new Point(18, 18),
                BackColor = Color.Transparent
            };
            avatarBox.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush brush = new SolidBrush(softBg))
                {
                    e.Graphics.FillEllipse(brush, 0, 0, 41, 41);
                }
                string initial = string.IsNullOrEmpty(review.ClientName) ? "?" : review.ClientName.Substring(0, 1).ToUpper();
                TextRenderer.DrawText(e.Graphics, initial, Theme.FontH2(13f), new Rectangle(0, 0, 42, 42), accent,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };

            Label lblName = new Label
            {
                Text = review.ClientName,
                Font = Theme.FontH2(11.5f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(72, 16),
                AutoSize = true
            };

            int clampedRating = Math.Max(0, Math.Min(5, review.Rating));
            string stars = new string('★', clampedRating) + new string('☆', 5 - clampedRating);
            PillBadge ratingBadge = new PillBadge
            {
                Text = $"{stars}  {review.Rating}/5",
                PillBackColor = softBg,
                PillForeColor = accent,
                Location = new Point(72, 42),
                Size = new Size(122, 22)
            };

            string dateText = review.UpdatedAt.HasValue
                ? (isUk ? $"Оновлено: {review.UpdatedAt.Value:dd.MM.yyyy HH:mm}" : $"Edited: {review.UpdatedAt.Value:dd.MM.yyyy HH:mm}")
                : review.CreatedAt.ToString("dd.MM.yyyy HH:mm");

            Label lblDate = new Label
            {
                Text = dateText,
                Font = Theme.FontSmall(8.5f),
                ForeColor = Theme.TextMuted,
                Location = new Point(cardW - 230, 18),
                Size = new Size(210, 18),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            Label lblComment = new Label
            {
                Text = commentText,
                Font = Theme.FontBody(10f),
                ForeColor = Theme.TextSecondary,
                Location = new Point(72, 72),
                Size = new Size(cardW - 96, textSize.Height + 8),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            card.Controls.Add(avatarBox);
            card.Controls.Add(lblName);
            card.Controls.Add(ratingBadge);
            card.Controls.Add(lblDate);
            card.Controls.Add(lblComment);

            return card;
        }

        private void ReviewsForm_Load(object sender, EventArgs e) { }
    }
}