using System;
using System.Drawing;
using System.Windows.Forms;

namespace SkiHotel.Forms
{
    public class BotChatForm : Form
    {
        private ListBox lstClients;
        private RichTextBox rtbHistory;
        private TextBox txtMessage;
        private Button btnSend;
        private Button btnRefresh;

        private class ClientItem
        {
            public long ChatId { get; set; }
            public string DisplayName { get; set; }
            public override string ToString() => DisplayName;
        }

        public BotChatForm()
        {
            InitializeUI();
            LoadClients();
            TelegramBotHandler.OnClientMessageReceived += OnIncomingBotMessage;
            this.FormClosed += (s, e) => TelegramBotHandler.OnClientMessageReceived -= OnIncomingBotMessage;
        }

        private void InitializeUI()
        {
            this.Text = "Чат з клієнтами Telegram-бота — SkiHotel";
            this.Size = new Size(920, 600);
            this.BackColor = Color.FromArgb(242, 246, 250);

            Label lblClients = new Label
            {
                Text = "Клієнти (прив'язані по телефону):",
                Location = new Point(20, 16),
                AutoSize = true,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(20, 45, 75)
            };

            lstClients = new ListBox
            {
                Location = new Point(20, 44),
                Size = new Size(270, 480),
                Font = new Font("Segoe UI", 10f),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left
            };
            lstClients.SelectedIndexChanged += (s, e) => LoadSelectedChatHistory();

            btnRefresh = new Button
            {
                Text = "🔄 Оновити список клієнтів",
                Location = new Point(20, 534),
                Size = new Size(270, 38),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                BackColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            btnRefresh.Click += (s, e) => LoadClients();

            Label lblChat = new Label
            {
                Text = "Історія переписки з клієнтом:",
                Location = new Point(310, 16),
                AutoSize = true,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(20, 45, 75)
            };

            rtbHistory = new RichTextBox
            {
                Location = new Point(310, 44),
                Size = new Size(585, 480),
                ReadOnly = true,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 10.5f),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };

            txtMessage = new TextBox
            {
                Location = new Point(310, 536),
                Size = new Size(455, 34),
                Font = new Font("Segoe UI", 10.5f),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            txtMessage.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    btnSend.PerformClick();
                }
            };

            btnSend = new Button
            {
                Text = "Надіслати",
                Location = new Point(775, 534),
                Size = new Size(120, 38),
                BackColor = Color.FromArgb(30, 135, 225),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right
            };
            btnSend.FlatAppearance.BorderSize = 0;
            btnSend.Click += async (s, e) => await SendMessageAsync();

            this.Controls.Add(lblClients);
            this.Controls.Add(lstClients);
            this.Controls.Add(btnRefresh);
            this.Controls.Add(lblChat);
            this.Controls.Add(rtbHistory);
            this.Controls.Add(txtMessage);
            this.Controls.Add(btnSend);
        }

        private void LoadClients()
        {
            long? selectedChatId = (lstClients.SelectedItem as ClientItem)?.ChatId;
            lstClients.Items.Clear();

            var accounts = TelegramBotHandler.GetAllLinkedAccounts();
            foreach (var acc in accounts)
            {
                if (!acc.LastChatId.HasValue) continue;
                string name = string.IsNullOrWhiteSpace(acc.FullName) ? "Без імені" : acc.FullName;
                var item = new ClientItem
                {
                    ChatId = acc.LastChatId.Value,
                    DisplayName = $"{name} ({acc.Phone})"
                };
                lstClients.Items.Add(item);

                if (selectedChatId.HasValue && item.ChatId == selectedChatId.Value)
                    lstClients.SelectedItem = item;
            }

            if (lstClients.SelectedIndex == -1 && lstClients.Items.Count > 0)
                lstClients.SelectedIndex = 0;
        }

        private void LoadSelectedChatHistory()
        {
            rtbHistory.Clear();
            if (!(lstClients.SelectedItem is ClientItem selected))
                return;

            var messages = TelegramBotHandler.GetChatHistory(selected.ChatId);
            foreach (var msg in messages)
            {
                bool isAdmin = msg.Sender == "Admin";
                rtbHistory.SelectionColor = isAdmin ? Color.FromArgb(20, 110, 60) : Color.FromArgb(25, 95, 175);
                rtbHistory.SelectionFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                rtbHistory.AppendText($"[{(isAdmin ? "Адміністратор" : selected.DisplayName)} • {msg.SentAt:HH:mm}]:\n");

                rtbHistory.SelectionColor = Color.Black;
                rtbHistory.SelectionFont = new Font("Segoe UI", 10.5f, FontStyle.Regular);
                rtbHistory.AppendText($"{msg.MessageText}\n\n");
            }

            rtbHistory.SelectionStart = rtbHistory.Text.Length;
            rtbHistory.ScrollToCaret();
        }

        private async System.Threading.Tasks.Task SendMessageAsync()
        {
            if (!(lstClients.SelectedItem is ClientItem selected))
            {
                MessageBox.Show("Оберіть клієнта зі списку зліва.", "Увага", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string text = txtMessage.Text.Trim();
            if (string.IsNullOrEmpty(text))
                return;

            btnSend.Enabled = false;
            bool ok = await TelegramBotHandler.SendMessageFromAdminAsync(selected.ChatId, text);
            btnSend.Enabled = true;

            if (ok)
            {
                txtMessage.Clear();
                LoadSelectedChatHistory();
            }
            else
            {
                MessageBox.Show("Не вдалося надіслати повідомлення. Перевірте, чи запущений бот.", "Помилка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnIncomingBotMessage(long chatId, string clientName, string text)
        {
            if (this.IsDisposed) return;

            this.BeginInvoke(new Action(() =>
            {
                if (lstClients.SelectedItem is ClientItem selected && selected.ChatId == chatId)
                {
                    LoadSelectedChatHistory();
                }
                else
                {
                    LoadClients();
                }
            }));
        }
    }
}