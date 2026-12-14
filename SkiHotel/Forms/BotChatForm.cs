using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using SkiHotel.UI;

namespace SkiHotel.Forms
{
    public class BotChatForm : Form
    {
        private RoundedPanel leftCard;
        private Label lblClientsTitle;
        private ModernInputBox txtSearchClient;
        private FlowLayoutPanel clientsFlow;
        private ModernButton btnRefresh;

        private RoundedPanel rightCard;
        private Panel chatHeaderPanel;
        private PictureBox activeAvatar;
        private Label lblActiveClientName;
        private Label lblActiveClientMeta;
        private FlowLayoutPanel messagesFlow;
        private Panel composerPanel;
        private ModernInputBox txtMessage;
        private ModernButton btnSend;

        private List<BotAccount> allAccounts = new List<BotAccount>();
        private BotAccount selectedAccount = null;

        public BotChatForm()
        {
            Theme.EnableDoubleBuffer(this);
            InitializeUI();
            LoadClients();
            ApplyLanguage();

            LocalizationManager.LanguageChanged += ApplyLanguage;
            TelegramBotHandler.OnClientMessageReceived += OnIncomingBotMessage;
            this.FormClosed += (s, e) =>
            {
                LocalizationManager.LanguageChanged -= ApplyLanguage;
                TelegramBotHandler.OnClientMessageReceived -= OnIncomingBotMessage;
            };
        }

        private void InitializeUI()
        {
            this.Text = "Telegram Client Chat — SkiHotel";
            this.Size = new Size(1020, 660);
            this.BackColor = Theme.BgCanvas;
            this.Padding = new Padding(22, 18, 22, 22);

            leftCard = new RoundedPanel
            {
                Dock = DockStyle.Left,
                Size = new Size(310, 620),
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 12,
                Padding = new Padding(14)
            };

            lblClientsTitle = new Label
            {
                Text = "Telegram Clients",
                Location = new Point(16, 16),
                AutoSize = true,
                Font = Theme.FontH2(11.5f),
                ForeColor = Theme.TextPrimary
            };

            txtSearchClient = new ModernInputBox
            {
                Location = new Point(14, 48),
                Size = new Size(282, 36),
                Placeholder = "Search client..."
            };
            txtSearchClient.InputTextChanged += (s, e) => RenderClientsList();

            clientsFlow = new FlowLayoutPanel
            {
                Location = new Point(14, 94),
                Size = new Size(282, leftCard.Height - 160),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Theme.BgCard
            };
            Theme.EnableDoubleBuffer(clientsFlow);

            btnRefresh = new ModernButton
            {
                Text = "🔄 Refresh Clients",
                Location = new Point(14, leftCard.Height - 52),
                Size = new Size(282, 38),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Variant = ButtonVariant.Secondary
            };
            btnRefresh.Click += (s, e) => LoadClients();

            leftCard.Controls.Add(lblClientsTitle);
            leftCard.Controls.Add(txtSearchClient);
            leftCard.Controls.Add(clientsFlow);
            leftCard.Controls.Add(btnRefresh);

            Panel spacer = new Panel
            {
                Dock = DockStyle.Left,
                Width = 16,
                BackColor = Theme.BgCanvas
            };

            rightCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                Size = new Size(660, 620),
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 12
            };

            chatHeaderPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Theme.BgSubtle
            };
            chatHeaderPanel.Paint += (s, e) =>
            {
                using (Pen p = new Pen(Theme.Border, 1f))
                {
                    e.Graphics.DrawLine(p, 0, chatHeaderPanel.Height - 1, chatHeaderPanel.Width, chatHeaderPanel.Height - 1);
                }
            };

            activeAvatar = new PictureBox
            {
                Size = new Size(40, 40),
                Location = new Point(18, 14),
                BackColor = Color.Transparent
            };
            activeAvatar.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush b = new SolidBrush(Theme.PrimarySoft))
                {
                    e.Graphics.FillEllipse(b, 0, 0, 39, 39);
                }
                string name = selectedAccount != null && !string.IsNullOrWhiteSpace(selectedAccount.FullName)
                    ? selectedAccount.FullName
                    : (selectedAccount != null ? selectedAccount.Phone : "?");
                string initial = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpper();
                TextRenderer.DrawText(e.Graphics, initial, Theme.FontH2(12f), new Rectangle(0, 0, 40, 40), Theme.Primary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };

            lblActiveClientName = new Label
            {
                Text = "Select a client",
                Font = Theme.FontH2(11.5f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(68, 13),
                Size = new Size(480, 22),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true
            };

            lblActiveClientMeta = new Label
            {
                Text = "",
                Font = Theme.FontSmall(8.5f),
                ForeColor = Theme.TextSecondary,
                Location = new Point(68, 37),
                Size = new Size(480, 18),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true
            };

            chatHeaderPanel.Controls.Add(activeAvatar);
            chatHeaderPanel.Controls.Add(lblActiveClientName);
            chatHeaderPanel.Controls.Add(lblActiveClientMeta);

            messagesFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Theme.BgCard,
                Padding = new Padding(18, 14, 18, 14)
            };
            Theme.EnableDoubleBuffer(messagesFlow);
            messagesFlow.Resize += (s, e) => LoadSelectedChatHistory();

            composerPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Size = new Size(660, 68),
                BackColor = Theme.BgSubtle
            };
            composerPanel.Paint += (s, e) =>
            {
                using (Pen p = new Pen(Theme.Border, 1f))
                {
                    e.Graphics.DrawLine(p, 0, 0, composerPanel.Width, 0);
                }
            };

            txtMessage = new ModernInputBox
            {
                Location = new Point(16, 15),
                Size = new Size(composerPanel.Width - 160, 38),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Placeholder = "Type a message to send via Telegram..."
            };
            txtMessage.InnerTextBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    btnSend.PerformClick();
                }
            };

            btnSend = new ModernButton
            {
                Text = "Send ➤",
                Location = new Point(composerPanel.Width - 134, 15),
                Size = new Size(118, 38),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Variant = ButtonVariant.Primary
            };
            btnSend.Click += async (s, e) => await SendMessageAsync();

            composerPanel.Controls.Add(txtMessage);
            composerPanel.Controls.Add(btnSend);

            rightCard.Controls.Add(messagesFlow);
            rightCard.Controls.Add(chatHeaderPanel);
            rightCard.Controls.Add(composerPanel);
            messagesFlow.BringToFront();

            this.Controls.Add(rightCard);
            this.Controls.Add(spacer);
            this.Controls.Add(leftCard);
            rightCard.BringToFront();
        }

        private void ApplyLanguage()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";

            this.Text = isUk ? "Чат з клієнтами Telegram-бота — SkiHotel" : "Telegram Client Chat — SkiHotel";
            lblClientsTitle.Text = isUk ? "Клієнти Telegram" : "Telegram Clients";
            txtSearchClient.Placeholder = isUk ? "Пошук за іменем або телефоном" : "Search by name or phone";
            btnRefresh.Text = isUk ? "🔄 Оновити список" : "🔄 Refresh Clients";
            txtMessage.Placeholder = isUk ? "Введіть повідомлення для надсилання клієнту" : "Enter message to send via Telegram";
            btnSend.Text = isUk ? "Надіслати ➤" : "Send ➤";

            UpdateActiveHeader();
            RenderClientsList();
            LoadSelectedChatHistory();
        }

        private void LoadClients()
        {
            long? prevChatId = selectedAccount != null ? selectedAccount.LastChatId : null;
            allAccounts = TelegramBotHandler.GetAllLinkedAccounts();

            if (prevChatId.HasValue)
            {
                selectedAccount = allAccounts.FirstOrDefault(a => a.LastChatId == prevChatId.Value);
            }
            if (selectedAccount == null && allAccounts.Count > 0)
            {
                selectedAccount = allAccounts[0];
            }

            RenderClientsList();
            UpdateActiveHeader();
            LoadSelectedChatHistory();
        }

        private void RenderClientsList()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";
            string q = (txtSearchClient.Text ?? "").Trim().ToLower();

            var filtered = allAccounts.Where(a => a.LastChatId.HasValue);
            if (!string.IsNullOrEmpty(q))
            {
                filtered = filtered.Where(a =>
                    (a.FullName ?? "").ToLower().Contains(q) ||
                    (a.Phone ?? "").ToLower().Contains(q));
            }

            var list = filtered.ToList();
            clientsFlow.SuspendLayout();
            clientsFlow.Controls.Clear();

            if (list.Count == 0)
            {
                Label lblNone = new Label
                {
                    Text = isUk ? "Прив'язаних клієнтів немає." : "No linked clients found.",
                    Font = Theme.FontBody(9.5f),
                    ForeColor = Theme.TextMuted,
                    AutoSize = true,
                    Padding = new Padding(6, 14, 6, 6)
                };
                clientsFlow.Controls.Add(lblNone);
                clientsFlow.ResumeLayout();
                return;
            }

            foreach (var acc in list)
            {
                clientsFlow.Controls.Add(CreateClientItemCard(acc, isUk));
            }
            clientsFlow.ResumeLayout();
        }

        private RoundedPanel CreateClientItemCard(BotAccount acc, bool isUk)
        {
            bool isSelected = selectedAccount != null && selectedAccount.LastChatId == acc.LastChatId;
            string name = string.IsNullOrWhiteSpace(acc.FullName)
                ? (isUk ? "Без імені" : "Unnamed")
                : acc.FullName;

            RoundedPanel card = new RoundedPanel
            {
                Size = new Size(262, 62),
                FillColor = isSelected ? Theme.PrimarySoft : Theme.BgSubtle,
                BorderColor = isSelected ? Theme.Primary : Theme.Border,
                BorderThickness = isSelected ? 1.5f : 1f,
                BorderRadius = 10,
                Margin = new Padding(0, 0, 0, 8),
                Cursor = Cursors.Hand
            };

            PictureBox av = new PictureBox
            {
                Size = new Size(36, 36),
                Location = new Point(10, 13),
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };
            av.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush b = new SolidBrush(isSelected ? Theme.Primary : Color.FromArgb(203, 213, 225)))
                {
                    e.Graphics.FillEllipse(b, 0, 0, 35, 35);
                }
                string initial = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpper();
                TextRenderer.DrawText(e.Graphics, initial, Theme.FontBodyBold(10.5f), new Rectangle(0, 0, 36, 36),
                    isSelected ? Color.White : Theme.TextPrimary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };

            Label lblN = new Label
            {
                Text = name,
                Font = Theme.FontBodyBold(9.5f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(54, 11),
                Size = new Size(196, 20),
                AutoEllipsis = true,
                Cursor = Cursors.Hand
            };

            Label lblP = new Label
            {
                Text = acc.Phone,
                Font = Theme.FontSmall(8.5f),
                ForeColor = Theme.TextSecondary,
                Location = new Point(54, 33),
                Size = new Size(196, 18),
                AutoEllipsis = true,
                Cursor = Cursors.Hand
            };

            EventHandler onSelect = (s, e) =>
            {
                selectedAccount = acc;
                RenderClientsList();
                UpdateActiveHeader();
                LoadSelectedChatHistory();
            };

            card.Click += onSelect;
            av.Click += onSelect;
            lblN.Click += onSelect;
            lblP.Click += onSelect;

            card.Controls.Add(av);
            card.Controls.Add(lblN);
            card.Controls.Add(lblP);
            return card;
        }

        private void UpdateActiveHeader()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";
            activeAvatar.Invalidate();

            if (selectedAccount == null)
            {
                lblActiveClientName.Text = isUk ? "Оберіть клієнта зліва" : "Select a client from the list";
                lblActiveClientMeta.Text = isUk ? "Історія повідомлень з'явиться тут" : "Chat history will appear here";
                return;
            }

            string name = string.IsNullOrWhiteSpace(selectedAccount.FullName)
                ? (isUk ? "Клієнт без імені" : "Unnamed Client")
                : selectedAccount.FullName;

            lblActiveClientName.Text = name;
            lblActiveClientMeta.Text = isUk
                ? $"Телефон: {selectedAccount.Phone} | Зріст: {selectedAccount.Height} см | Рівень: {selectedAccount.SkillLevel}"
                : $"Phone: {selectedAccount.Phone} | Height: {selectedAccount.Height} cm | Level: {selectedAccount.SkillLevel}";
        }

        private void LoadSelectedChatHistory()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";
            messagesFlow.SuspendLayout();
            messagesFlow.Controls.Clear();

            if (selectedAccount == null || !selectedAccount.LastChatId.HasValue)
            {
                messagesFlow.ResumeLayout();
                return;
            }

            var messages = TelegramBotHandler.GetChatHistory(selectedAccount.LastChatId.Value);
            if (messages.Count == 0)
            {
                Label lblEmpty = new Label
                {
                    Text = isUk ? "Повідомлення у цьому діалозі відсутні." : "No messages in this conversation.",
                    Font = Theme.FontBody(10f),
                    ForeColor = Theme.TextMuted,
                    AutoSize = true,
                    Padding = new Padding(8, 16, 8, 8)
                };
                messagesFlow.Controls.Add(lblEmpty);
                messagesFlow.ResumeLayout();
                return;
            }

            int flowW = Math.Max(420, messagesFlow.ClientSize.Width - 44);
            foreach (var msg in messages)
            {
                messagesFlow.Controls.Add(CreateMessageBubbleRow(msg, flowW, isUk));
            }

            messagesFlow.ResumeLayout();
            if (messagesFlow.Controls.Count > 0)
            {
                messagesFlow.ScrollControlIntoView(messagesFlow.Controls[messagesFlow.Controls.Count - 1]);
            }
        }

        private Panel CreateMessageBubbleRow(BotChatMessage msg, int rowWidth, bool isUk)
        {
            bool isAdmin = msg.Sender == "Admin";
            int maxBubbleW = Math.Min(520, (int)(rowWidth * 0.72));

            Size textSize = TextRenderer.MeasureText(
                msg.MessageText,
                Theme.FontBody(10f),
                new Size(Math.Max(180, maxBubbleW - 28), 0),
                TextFormatFlags.WordBreak
            );

            int bubbleW = Math.Max(215, Math.Min(maxBubbleW, textSize.Width + 32));
            int bubbleH = textSize.Height + 38;

            Panel row = new Panel
            {
                Size = new Size(rowWidth, bubbleH + 8),
                BackColor = Theme.BgCard,
                Margin = new Padding(0, 0, 0, 4)
            };

            RoundedPanel bubble = new RoundedPanel
            {
                Size = new Size(bubbleW, bubbleH),
                Location = new Point(isAdmin ? (rowWidth - bubbleW) : 0, 2),
                FillColor = isAdmin ? Theme.Primary : Theme.BgSubtle,
                BorderColor = isAdmin ? Theme.Primary : Theme.Border,
                BorderRadius = 12
            };

            Label lblMeta = new Label
            {
                Text = $"{(isAdmin ? (isUk ? "Адміністратор" : "Admin") : (isUk ? "Клієнт" : "Client"))} | {msg.SentAt:dd.MM.yyyy HH:mm}",
                Font = Theme.FontSmallBold(8f),
                ForeColor = isAdmin ? Color.FromArgb(219, 234, 254) : Theme.TextMuted,
                Location = new Point(14, 8),
                AutoSize = true
            };

            Label lblText = new Label
            {
                Text = msg.MessageText,
                Font = Theme.FontBody(10f),
                ForeColor = isAdmin ? Color.White : Theme.TextPrimary,
                Location = new Point(14, 26),
                Size = new Size(bubbleW - 28, textSize.Height + 6)
            };

            bubble.Controls.Add(lblMeta);
            bubble.Controls.Add(lblText);
            row.Controls.Add(bubble);
            return row;
        }

        private async System.Threading.Tasks.Task SendMessageAsync()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";

            if (selectedAccount == null || !selectedAccount.LastChatId.HasValue)
            {
                MessageBox.Show(
                    isUk ? "Оберіть клієнта зі списку зліва." : "Please select a client from the list.",
                    isUk ? "Увага" : "Notice",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
                return;
            }

            string text = txtMessage.Text.Trim();
            if (string.IsNullOrEmpty(text)) return;

            btnSend.Enabled = false;
            bool ok = await TelegramBotHandler.SendMessageFromAdminAsync(selectedAccount.LastChatId.Value, text);
            btnSend.Enabled = true;

            if (ok)
            {
                txtMessage.Text = "";
                LoadSelectedChatHistory();
                txtMessage.InnerTextBox.Focus();
            }
            else
            {
                MessageBox.Show(
                    isUk ? "Не вдалося надіслати повідомлення. Перевірте, чи запущений бот." : "Failed to send message. Verify the bot is running.",
                    isUk ? "Помилка" : "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        private void OnIncomingBotMessage(long chatId, string clientName, string text)
        {
            if (this.IsDisposed) return;

            this.BeginInvoke(new Action(() =>
            {
                if (selectedAccount != null && selectedAccount.LastChatId == chatId)
                {
                    LoadSelectedChatHistory();
                }
                else
                {
                    LoadClients();
                }
            }));
        }

        private void InitializeComponent()
        {
            this.SuspendLayout();
            // 
            // BotChatForm
            // 
            this.ClientSize = new System.Drawing.Size(282, 253);
            this.Name = "BotChatForm";
            this.Load += new System.EventHandler(this.BotChatForm_Load);
            this.ResumeLayout(false);

        }

        private void BotChatForm_Load(object sender, EventArgs e)
        {

        }
    }
}