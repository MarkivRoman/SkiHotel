using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkiHotel.Models;
using SkiHotel.Services;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.Payments;
using Telegram.Bot.Types.ReplyMarkups;

namespace SkiHotel
{
    public static class LocalizationManager
    {
        private static readonly Dictionary<string, Dictionary<string, string>> Languages =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        private static string _appLanguage = "en";
        public static event Action LanguageChanged;

        public static string AppLanguage
        {
            get => _appLanguage;
            set
            {
                if (_appLanguage != value)
                {
                    _appLanguage = value;
                    LanguageChanged?.Invoke();
                }
            }
        }

        public static void LoadLanguages()
        {
            string baseDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Localization");
            if (!Directory.Exists(baseDir))
            {
                Directory.CreateDirectory(baseDir);
            }

            string[] files = Directory.GetFiles(baseDir, "*.json");
            foreach (var file in files)
            {
                string langCode = Path.GetFileNameWithoutExtension(file);
                string json = File.ReadAllText(file);
                var dictionary = JsonSerializer.Deserialize<Dictionary<string, string>>(json)
                                 ?? new Dictionary<string, string>();
                Languages[langCode] = dictionary;
            }
        }

        public static string Get(string langCode, string key, params object[] args)
        {
            if (string.IsNullOrEmpty(langCode) || !Languages.ContainsKey(langCode))
            {
                langCode = "uk";
            }

            if (Languages.TryGetValue(langCode, out var dict) && dict.TryGetValue(key, out var value))
            {
                return args.Length > 0 ? string.Format(value, args) : value;
            }

            return $"[{key}]";
        }

        public static bool IsMenuKey(string langCode, string key, string text)
        {
            return Get(langCode, key) == text;
        }
    }

    public class BotAccount
    {
        public int Id { get; set; }
        public string Username { get; set; } = "";
        public string PasswordHash { get; set; } = "";
        public string Language { get; set; } = "uk";
        public string FullName { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Email { get; set; } = "";
        public int Height { get; set; } = 0;
        public int Weight { get; set; } = 0;
        public int ShoeSize { get; set; } = 0;
        public string SkillLevel { get; set; } = "Beginner";
        public long? LastChatId { get; set; }
    }

    public class BotChatMessage
    {
        public int Id { get; set; }
        public long ChatId { get; set; }
        public string Sender { get; set; } = "";
        public string MessageText { get; set; } = "";
        public DateTime SentAt { get; set; }
    }

    public class DraftOrder
    {
        public DateTime CheckInDate { get; set; } = DateTime.Today;
        public int Days { get; set; } = 1;
        public bool OwnEquipment { get; set; } = false;
        public bool HotelRoom { get; set; } = false;
        public bool Breakfast { get; set; } = false;
        public bool Sauna { get; set; } = false;
        public decimal TotalPrice { get; set; } = 0m;
        public bool IsAdvanceBooking { get; set; } = false;
        public decimal PrepaymentAmount { get; set; } = 0m;

        public string PendingFullName { get; set; } = "";
        public string PendingEmail { get; set; } = "";
        public int PendingHeight { get; set; } = 0;
        public int PendingWeight { get; set; } = 0;
        public int PendingShoeSize { get; set; } = 0;
    }

    public class BotSession
    {
        public long ChatId { get; set; }
        public string Language { get; set; } = "uk";
        public int? LoggedInAccountId { get; set; }
        public string Step { get; set; } = "None";
        public DraftOrder Draft { get; set; } = new DraftOrder();
        public int PendingReviewRating { get; set; } = 5;
        public string ReviewEditMode { get; set; } = "All";
    }

    public class TelegramBotHandler
    {
        private const int OrderCooldownSeconds = 20;
        private const string BotToken = "8697508694:AAG5voEsyUVLzPqvN7TXbUme7XKO-mx69hE";
        private const string PaymentProviderToken = "1661751239:TEST:7j9B-AgHW-ZTm0-oOJ0";

        private static ITelegramBotClient _botClient;
        private static CancellationTokenSource _cts;

        private static readonly long[] AdminChatIds = { 1108484299, 1629241520, 1092932367 };

        private static readonly ConcurrentDictionary<long, BotSession> Sessions = new ConcurrentDictionary<long, BotSession>();
        private static readonly ConcurrentDictionary<long, DateTime> LastOrderTimeByChat = new ConcurrentDictionary<long, DateTime>();
        private static readonly HashSet<string> SentOrderSignatures = new HashSet<string>();
        private static readonly HashSet<string> ProcessedCallbacks = new HashSet<string>();
        private static readonly List<BotChatMessage> InMemoryMessages = new List<BotChatMessage>();

        public static event Action<long, string, string> OnClientMessageReceived;

        private static bool HasValidCharacters(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return false;

            foreach (char c in input.Trim())
            {
                if (char.IsLetterOrDigit(c))
                    return true;
            }
            return false;
        }

        private static string NormalizePhone(string rawPhone)
        {
            if (string.IsNullOrWhiteSpace(rawPhone)) return "";
            string digits = new string(rawPhone.Where(char.IsDigit).ToArray());
            if (digits.StartsWith("0") && digits.Length == 10)
                digits = "38" + digits;
            return "+" + digits;
        }

        public static void StartBot()
        {
            try
            {
                LocalizationManager.LoadLanguages();

                _botClient = new TelegramBotClient(BotToken);
                _cts = new CancellationTokenSource();

                _botClient.StartReceiving(
                    HandleUpdateAsync,
                    HandleErrorAsync,
                    cancellationToken: _cts.Token
                );

                Console.WriteLine(LocalizationManager.Get("uk", "BotStarted"));
            }
            catch (Exception ex)
            {
                Console.WriteLine(LocalizationManager.Get("uk", "BotStartError", ex.Message));
            }
        }

        #region Public Methods for WinForms (Notifications & Live Chat)

        public static async Task SendNewOrderNotificationAsync(Order order)
        {
            if (_botClient == null || order == null)
                return;

            if (!HasValidCharacters(order.ClientName) ||
               (!HasValidCharacters(order.Phone) && !HasValidCharacters(order.Email)))
                return;

            string signature = $"{order.ClientName.Trim().ToLower()}|{order.Phone?.Trim()}|{order.Email?.Trim().ToLower()}|{order.SkiPassDays}|{order.TotalPrice}";
            if (!SentOrderSignatures.Add(signature))
                return;

            DateTime checkIn = OrderService.GetEffectiveCheckInDate(order);
            string prepayInfo = order.IsAdvanceBooking && order.PrepaymentAmount > 0
                ? $"\nПередплата (50%): {order.PrepaymentAmount:0} UAH"
                : "";

            string message =
                $"🎿 *Нове замовлення №{order.Id}*\n" +
                $"👤 Клієнт: {order.ClientName}\n" +
                $"📞 Телефон: {(string.IsNullOrWhiteSpace(order.Phone) ? "-" : order.Phone)}\n" +
                $"📧 Email: {(string.IsNullOrWhiteSpace(order.Email) ? "-" : order.Email)}\n" +
                $"📆 Заїзд: {checkIn:dd.MM.yyyy}, з {OrderService.GuaranteedCheckInHour:00}:00\n" +
                $"📅 Кількість днів: {order.SkiPassDays}\n" +
                $"💰 Загальна сума: {order.TotalPrice} UAH{prepayInfo}\n" +
                $"📌 Статус: {order.Status}";

            foreach (long adminId in AdminChatIds)
            {
                try
                {
                    await _botClient.SendMessage(
                        chatId: adminId,
                        text: message,
                        parseMode: ParseMode.Markdown
                    );
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Telegram notification error for {adminId}: {ex.Message}");
                }
            }
        }

        public static async Task SendOrderConfirmedNotificationAsync(Order order)
        {
            if (_botClient == null || order == null || !order.BotChatId.HasValue)
                return;

            long chatId = order.BotChatId.Value;
            string lang = "uk";

            if (Sessions.TryGetValue(chatId, out var session) && !string.IsNullOrEmpty(session.Language))
            {
                lang = session.Language;
            }

            DateTime checkIn = OrderService.GetEffectiveCheckInDate(order);
            string text = lang == "en"
                ? $"🎉 *Booking #{order.Id} Confirmed*\n\n" +
                  $"Client: *{order.ClientName}*\n" +
                  $"📆 Check-in: *{checkIn:dd.MM.yyyy}*, from *{OrderService.GuaranteedCheckInHour:00}:00*\n" +
                  $"📅 Duration: *{order.SkiPassDays}* day(s)\n" +
                  $"💰 Total amount: *{order.TotalPrice} UAH*\n\n" +
                  $"Status: Confirmed."
                : $"🎉 *Бронювання №{order.Id} підтверджено*\n\n" +
                  $"Клієнт: *{order.ClientName}*\n" +
                  $"📆 Заїзд: *{checkIn:dd.MM.yyyy}*, з *{OrderService.GuaranteedCheckInHour:00}:00*\n" +
                  $"📅 Тривалість: *{order.SkiPassDays}* дн.\n" +
                  $"💰 Загальна сума: *{order.TotalPrice} грн*\n\n" +
                  $"Статус: Підтверджено.";

            try
            {
                await _botClient.SendMessage(
                    chatId: chatId,
                    text: text,
                    parseMode: ParseMode.Markdown
                );
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Telegram confirmation notification error for {chatId}: {ex.Message}");
            }
        }

        public static async Task<bool> SendMessageFromAdminAsync(long chatId, string text)
        {
            if (_botClient == null || string.IsNullOrWhiteSpace(text))
                return false;

            try
            {
                await _botClient.SendMessage(
                    chatId: chatId,
                    text: $"💬 *Адміністратор SkiHotel:*\n{text.Trim()}",
                    parseMode: ParseMode.Markdown
                );

                SaveChatMessage(chatId, "Admin", text.Trim());
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error sending message from admin to {chatId}: {ex.Message}");
                return false;
            }
        }

        public static List<BotAccount> GetAllLinkedAccounts()
        {
            var list = new List<BotAccount>();
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "SELECT * FROM BotAccounts WHERE LastChatId IS NOT NULL ORDER BY Id DESC";
                using (var cmd = new SqlCommand(query, conn))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        list.Add(MapBotAccount(reader));
                    }
                }
            }
            return list;
        }

        public static List<BotChatMessage> GetChatHistory(long chatId)
        {
            var list = new List<BotChatMessage>();
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "SELECT Id, ChatId, Sender, MessageText, SentAt FROM BotChatMessages WHERE ChatId = @ChatId ORDER BY SentAt ASC, Id ASC";
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@ChatId", chatId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            list.Add(new BotChatMessage
                            {
                                Id = Convert.ToInt32(reader["Id"]),
                                ChatId = Convert.ToInt64(reader["ChatId"]),
                                Sender = reader["Sender"].ToString(),
                                MessageText = SecurityHelper.Decrypt(reader["MessageText"].ToString()),
                                SentAt = Convert.ToDateTime(reader["SentAt"])
                            });
                        }
                    }
                }
            }
            return list;
        }

        private static void SaveChatMessage(long chatId, string sender, string text)
        {
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "INSERT INTO BotChatMessages (ChatId, Sender, MessageText, SentAt) VALUES (@ChatId, @Sender, @Text, @SentAt)";
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@ChatId", chatId);
                    cmd.Parameters.AddWithValue("@Sender", sender);
                    cmd.Parameters.AddWithValue("@Text", SecurityHelper.Encrypt(text ?? ""));
                    cmd.Parameters.AddWithValue("@SentAt", DateTime.Now);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        #endregion

        #region Database Operations for BotAccounts & Payments

        private static BotAccount GetAccountByPhone(string normalizedPhone)
        {
            string phoneHash = SecurityHelper.ComputePhoneHash(normalizedPhone);
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "SELECT TOP 1 * FROM BotAccounts WHERE (PhoneHash = @PhoneHash AND @PhoneHash <> '') OR Phone = @Phone";
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@PhoneHash", phoneHash);
                    cmd.Parameters.AddWithValue("@Phone", normalizedPhone);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read()) return null;
                        return MapBotAccount(reader);
                    }
                }
            }
        }

        private static BotAccount GetAccountByChatId(long chatId)
        {
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "SELECT TOP 1 * FROM BotAccounts WHERE LastChatId = @ChatId AND Phone <> ''";
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@ChatId", chatId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read()) return null;
                        return MapBotAccount(reader);
                    }
                }
            }
        }

        private static BotAccount GetAccountById(int id)
        {
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "SELECT * FROM BotAccounts WHERE Id = @Id";
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Id", id);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read()) return null;
                        return MapBotAccount(reader);
                    }
                }
            }
        }

        private static int GetBotAccountsCount()
        {
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                using (var cmd = new SqlCommand("SELECT COUNT(*) FROM BotAccounts", conn))
                {
                    return Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
        }

        private static BotAccount CreateBotAccountByPhone(string phone, string fullName, string lang, long chatId)
        {
            string phoneHash = SecurityHelper.ComputePhoneHash(phone);
            string usernameValue = string.IsNullOrEmpty(phoneHash) ? phone : phoneHash;

            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = @"
                    INSERT INTO BotAccounts 
                    (Username, PasswordHash, Language, FullName, Phone, PhoneHash, Email, Height, Weight, ShoeSize, SkillLevel, LastChatId)
                    VALUES 
                    (@Username, 'phone_auth', @Language, @FullName, @Phone, @PhoneHash, '', 0, 0, 0, 'Beginner', @ChatId);
                    SELECT SCOPE_IDENTITY();";

                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Username", usernameValue);
                    cmd.Parameters.AddWithValue("@Language", lang);
                    cmd.Parameters.AddWithValue("@FullName", SecurityHelper.Encrypt(fullName ?? ""));
                    cmd.Parameters.AddWithValue("@Phone", SecurityHelper.Encrypt(phone));
                    cmd.Parameters.AddWithValue("@PhoneHash", phoneHash);
                    cmd.Parameters.AddWithValue("@ChatId", chatId);

                    int newId = Convert.ToInt32(cmd.ExecuteScalar());
                    return GetAccountById(newId);
                }
            }
        }

        private static void UpdateBotAccount(BotAccount account)
        {
            string phoneHash = SecurityHelper.ComputePhoneHash(account.Phone);
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = @"
                    UPDATE BotAccounts SET
                        Language = @Language,
                        FullName = @FullName,
                        Phone = @Phone,
                        PhoneHash = @PhoneHash,
                        Email = @Email,
                        Height = @Height,
                        Weight = @Weight,
                        ShoeSize = @ShoeSize,
                        SkillLevel = @SkillLevel,
                        LastChatId = @LastChatId
                    WHERE Id = @Id";

                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Language", account.Language ?? "uk");
                    cmd.Parameters.AddWithValue("@FullName", SecurityHelper.Encrypt(account.FullName ?? ""));
                    cmd.Parameters.AddWithValue("@Phone", SecurityHelper.Encrypt(account.Phone ?? ""));
                    cmd.Parameters.AddWithValue("@PhoneHash", phoneHash);
                    cmd.Parameters.AddWithValue("@Email", SecurityHelper.Encrypt(account.Email ?? ""));
                    cmd.Parameters.AddWithValue("@Height", account.Height);
                    cmd.Parameters.AddWithValue("@Weight", account.Weight);
                    cmd.Parameters.AddWithValue("@ShoeSize", account.ShoeSize);
                    cmd.Parameters.AddWithValue("@SkillLevel", account.SkillLevel ?? "Beginner");
                    cmd.Parameters.AddWithValue("@LastChatId", (object)account.LastChatId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@Id", account.Id);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void LinkOrdersToChatIdByPhone(string phone, long chatId)
        {
            if (string.IsNullOrWhiteSpace(phone)) return;
            string phoneHash = SecurityHelper.ComputePhoneHash(phone);
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "UPDATE Orders SET BotChatId = @ChatId WHERE ((PhoneHash = @PhoneHash AND @PhoneHash <> '') OR Phone = @Phone) AND (BotChatId IS NULL OR BotChatId <> @ChatId)";
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@ChatId", chatId);
                    cmd.Parameters.AddWithValue("@PhoneHash", phoneHash);
                    cmd.Parameters.AddWithValue("@Phone", phone);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static void MarkOrderAsPaid(int orderId)
        {
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "UPDATE Orders SET Status = 'Booked' WHERE Id = @Id";
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Id", orderId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private static BotAccount MapBotAccount(SqlDataReader reader)
        {
            return new BotAccount
            {
                Id = Convert.ToInt32(reader["Id"]),
                Username = reader["Username"]?.ToString() ?? "",
                PasswordHash = reader["PasswordHash"]?.ToString() ?? "",
                Language = reader["Language"]?.ToString() ?? "uk",
                FullName = SecurityHelper.Decrypt(reader["FullName"]?.ToString() ?? ""),
                Phone = SecurityHelper.Decrypt(reader["Phone"]?.ToString() ?? ""),
                Email = SecurityHelper.Decrypt(reader["Email"]?.ToString() ?? ""),
                Height = reader["Height"] != DBNull.Value ? Convert.ToInt32(reader["Height"]) : 0,
                Weight = reader["Weight"] != DBNull.Value ? Convert.ToInt32(reader["Weight"]) : 0,
                ShoeSize = reader["ShoeSize"] != DBNull.Value ? Convert.ToInt32(reader["ShoeSize"]) : 0,
                SkillLevel = reader["SkillLevel"]?.ToString() ?? "Beginner",
                LastChatId = reader["LastChatId"] != DBNull.Value ? Convert.ToInt64(reader["LastChatId"]) : (long?)null
            };
        }

        private static List<Order> GetRecentOrdersForAccount(BotAccount account)
        {
            var result = new List<Order>();
            string phoneHash = SecurityHelper.ComputePhoneHash(account.Phone);
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = @"
                    SELECT TOP 5 * FROM Orders
                    WHERE (@ChatId IS NOT NULL AND BotChatId = @ChatId)
                       OR (@PhoneHash <> '' AND PhoneHash = @PhoneHash)
                    ORDER BY Id DESC";

                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@ChatId", (object)account.LastChatId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@PhoneHash", phoneHash);

                    using (var reader = cmd.ExecuteReader())
                    {
                        int checkInOrdinal = reader.GetOrdinal("CheckInDate");
                        while (reader.Read())
                        {
                            result.Add(new Order
                            {
                                Id = Convert.ToInt32(reader["Id"]),
                                CreatedAt = Convert.ToDateTime(reader["CreatedAt"]),
                                CheckInDate = reader.IsDBNull(checkInOrdinal) ? (DateTime?)null : Convert.ToDateTime(reader["CheckInDate"]),
                                ClientName = SecurityHelper.Decrypt(reader["ClientName"]?.ToString() ?? ""),
                                SkiPassDays = reader["SkiPassDays"] != DBNull.Value ? Convert.ToInt32(reader["SkiPassDays"]) : 1,
                                TotalPrice = reader["TotalPrice"] != DBNull.Value ? Convert.ToDecimal(reader["TotalPrice"]) : 0m,
                                Status = reader["Status"]?.ToString() ?? "Incoming"
                            });
                        }
                    }
                }
            }
            return result;
        }

        #endregion

        #region Menu & Text Helpers

        private static string GetBtn(string lang, string key)
        {
            bool isUk = lang != "en";
            switch (key)
            {
                case "SharePhone": return isUk ? "📱 Поділитися номером телефону" : "📱 Share Phone Number";
                case "Language": return isUk ? "🌐 Змінити мову" : "🌐 Change Language";
                case "About": return isUk ? "ℹ️ Про нас" : "ℹ️ About Us";
                case "Main": return isUk ? "🏠 Головне меню" : "🏠 Main Menu";

                case "ViewParams": return isUk ? "📋 Переглянути параметри" : "📋 View Parameters";
                case "UpdateParams": return isUk ? "✏️ Змінити параметри" : "✏️ Update Parameters";
                case "OrderInfo": return isUk ? "📄 Інформація про замовлення" : "📄 Order Information";
                case "Order": return isUk ? "⛷️ Замовити" : "⛷️ Order";
                case "Review": return isUk ? "⭐ Відгук" : "⭐ Review";
                case "ContactAdmin": return isUk ? "💬 Написати адміністратору" : "💬 Message Administrator";
                case "Logout": return isUk ? "🚪 Відв'язати номер" : "🚪 Unlink Phone";

                case "Yes": return isUk ? "✅ Так" : "✅ Yes";
                case "No": return isUk ? "❌ Ні" : "❌ No";
                case "Cancel": return isUk ? "Скасувати" : "Cancel";
                case "SkipComment": return isUk ? "Без коментаря" : "No comment";
                case "OwnEquip": return isUk ? "🎿 Власне спорядження" : "🎿 Own Equipment";
                case "RentEquip": return isUk ? "🏂 Прокат спорядження (+800 грн)" : "🏂 Rent Equipment (+800 UAH)";
                case "Today": return isUk ? "Сьогодні" : "Today";
                case "Tomorrow": return isUk ? "Завтра" : "Tomorrow";
                default: return key;
            }
        }

        private static bool MatchesBtn(string text, string lang, string key)
        {
            return text == GetBtn(lang, key) || text == GetBtn("uk", key) || text == GetBtn("en", key);
        }

        private static string FormatSkillDisplay(string skill, string lang)
        {
            bool isUk = lang != "en";
            switch ((skill ?? "Beginner").Trim().ToLower())
            {
                case "intermediate":
                case "середній":
                    return isUk ? "Середній" : "Intermediate";
                case "professional":
                case "професіонал":
                    return isUk ? "Професіонал" : "Professional";
                default:
                    return isUk ? "Початківець" : "Beginner";
            }
        }

        private static string NormalizeSkillFromInput(string input)
        {
            string s = (input ?? "").Trim().ToLower();
            if (s == "2" || s.Contains("inter") || s.Contains("серед")) return "Intermediate";
            if (s == "3" || s.Contains("pro") || s.Contains("проф")) return "Professional";
            return "Beginner";
        }

        private static string FormatOrderStatus(string status, string lang)
        {
            bool isUk = lang != "en";
            if (status == "CheckedOut")
                return isUk ? "Виселений (завершено)" : "Checked Out (completed)";
            if (status == "Booked" || status == "Заброньовано" || status == "Paid")
                return isUk ? "✅ Оплачено та підтверджено" : "✅ Paid & Confirmed";
            return isUk ? "⏳ Очікує оплати / підтвердження" : "⏳ Waiting for payment / confirmation";
        }

        private static decimal CalculateDraftTotal(DraftOrder draft)
        {
            decimal total = 0m;
            int days = Math.Max(1, draft.Days);

            total += days * 1000m;
            if (!draft.OwnEquipment) total += 800m;
            if (draft.HotelRoom) total += days * 2500m;
            if (draft.Breakfast) total += days * 300m;
            if (draft.Sauna) total += 500m;

            return total;
        }

        private static async Task SendGuestMenu(ITelegramBotClient bot, long chatId, string lang, string messageText, CancellationToken ct)
        {
            var keyboard = new ReplyKeyboardMarkup(new[]
            {
                new KeyboardButton[] { KeyboardButton.WithRequestContact(GetBtn(lang, "SharePhone")) },
                new KeyboardButton[] { GetBtn(lang, "Language"), GetBtn(lang, "About") }
            })
            {
                ResizeKeyboard = true
            };

            await bot.SendMessage(chatId, messageText, parseMode: ParseMode.Markdown, replyMarkup: keyboard, cancellationToken: ct);
        }

        private static async Task SendAccountMenu(ITelegramBotClient bot, long chatId, string lang, string messageText, CancellationToken ct)
        {
            var keyboard = new ReplyKeyboardMarkup(new[]
            {
                new KeyboardButton[] { GetBtn(lang, "ViewParams"), GetBtn(lang, "UpdateParams") },
                new KeyboardButton[] { GetBtn(lang, "Order"), GetBtn(lang, "OrderInfo") },
                new KeyboardButton[] { GetBtn(lang, "Review"), GetBtn(lang, "ContactAdmin") },
                new KeyboardButton[] { GetBtn(lang, "Language"), GetBtn(lang, "Logout") }
            })
            {
                ResizeKeyboard = true
            };

            await bot.SendMessage(chatId, messageText, parseMode: ParseMode.Markdown, replyMarkup: keyboard, cancellationToken: ct);
        }

        private static string EscapeMarkdown(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value
                .Replace("\\", "\\\\")
                .Replace("_", "\\_")
                .Replace("*", "\\*")
                .Replace("`", "\\`")
                .Replace("[", "\\[");
        }

        private static bool TryParseReviewRating(string input, out int rating)
        {
            rating = 0;
            if (string.IsNullOrWhiteSpace(input)) return false;

            string trimmed = input.Trim();
            if (int.TryParse(trimmed, out int exact) && exact >= 1 && exact <= 5)
            {
                rating = exact;
                return true;
            }

            if (trimmed.Length >= 1 && char.IsDigit(trimmed[0]))
            {
                int first = trimmed[0] - '0';
                if (first >= 1 && first <= 5 && (trimmed.Length == 1 || trimmed.Contains("★")))
                {
                    rating = first;
                    return true;
                }
            }

            return false;
        }

        private static async Task SendReviewRatingKeyboard(ITelegramBotClient bot, long chatId, string lang, string prompt, CancellationToken ct)
        {
            var keyboard = new ReplyKeyboardMarkup(new[]
            {
                new KeyboardButton[] { "5 ★", "4 ★", "3 ★" },
                new KeyboardButton[] { "2 ★", "1 ★", GetBtn(lang, "Cancel") }
            })
            {
                ResizeKeyboard = true,
                OneTimeKeyboard = true
            };

            await bot.SendMessage(chatId, prompt, parseMode: ParseMode.Markdown, replyMarkup: keyboard, cancellationToken: ct);
        }

        private static async Task SendReviewCommentKeyboard(ITelegramBotClient bot, long chatId, string lang, string prompt, bool showSkip, CancellationToken ct)
        {
            var rows = showSkip
                ? new[] { new KeyboardButton[] { GetBtn(lang, "SkipComment"), GetBtn(lang, "Cancel") } }
                : new[] { new KeyboardButton[] { GetBtn(lang, "Cancel") } };

            var keyboard = new ReplyKeyboardMarkup(rows)
            {
                ResizeKeyboard = true,
                OneTimeKeyboard = true
            };

            await bot.SendMessage(chatId, prompt, parseMode: ParseMode.Markdown, replyMarkup: keyboard, cancellationToken: ct);
        }

        private static async Task OpenReviewMenuAsync(ITelegramBotClient bot, BotSession session, BotAccount account, CancellationToken ct)
        {
            long chatId = session.ChatId;
            string lang = session.Language ?? "uk";
            bool isUk = lang != "en";
            string phoneHash = SecurityHelper.ComputePhoneHash(account.Phone);
            Review existing = ReviewService.GetReviewByBotUser(account.Id, chatId, phoneHash);

            if (existing == null)
            {
                session.ReviewEditMode = "All";
                session.Step = "ReviewRating";
                string prompt = isUk
                    ? "*Відгук про SkiHotel*\n\nОдин користувач може залишити 1 відгук із можливістю подальшого редагування.\n\nОберіть оцінку від 1 до 5:"
                    : "*SkiHotel Review*\n\nEach user can submit 1 review and edit it at any time.\n\nSelect a rating from 1 to 5:";
                await SendReviewRatingKeyboard(bot, chatId, lang, prompt, ct);
                return;
            }

            session.Step = "None";
            int clamped = Math.Max(1, Math.Min(5, existing.Rating));
            string stars = new string('★', clamped) + new string('☆', 5 - clamped);
            string commentDisplay = string.IsNullOrWhiteSpace(existing.Comment)
                ? (isUk ? "Без коментаря" : "No comment")
                : EscapeMarkdown(existing.Comment.Trim());
            string dateDisplay = existing.UpdatedAt.HasValue
                ? (isUk ? $"{existing.CreatedAt:dd.MM.yyyy HH:mm} (оновлено {existing.UpdatedAt.Value:dd.MM.yyyy HH:mm})" : $"{existing.CreatedAt:dd.MM.yyyy HH:mm} (edited {existing.UpdatedAt.Value:dd.MM.yyyy HH:mm})")
                : existing.CreatedAt.ToString("dd.MM.yyyy HH:mm");

            string body = isUk
                ? $"*Ваш відгук про SkiHotel*\n\n" +
                  $"Оцінка: *{clamped}/5* ({stars})\n" +
                  $"Коментар: {commentDisplay}\n" +
                  $"Дата: {dateDisplay}\n\n" +
                  $"Один користувач може мати 1 відгук. Оберіть дію для редагування:"
                : $"*Your SkiHotel Review*\n\n" +
                  $"Rating: *{clamped}/5* ({stars})\n" +
                  $"Comment: {commentDisplay}\n" +
                  $"Date: {dateDisplay}\n\n" +
                  $"Each user is limited to 1 review. Select an option to edit it:";

            var inline = new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData(isUk ? "Змінити оцінку і текст" : "Edit rating & comment", "review_edit_all") },
                new[]
                {
                    InlineKeyboardButton.WithCallbackData(isUk ? "Змінити оцінку" : "Change rating", "review_edit_rating"),
                    InlineKeyboardButton.WithCallbackData(isUk ? "Змінити текст" : "Change comment", "review_edit_comment")
                }
            });

            await bot.SendMessage(chatId, body, parseMode: ParseMode.Markdown, replyMarkup: inline, cancellationToken: ct);
        }

        private static async Task SaveAndNotifyBotReviewAsync(
            ITelegramBotClient bot,
            BotSession session,
            BotAccount account,
            int rating,
            string comment,
            CancellationToken ct)
        {
            long chatId = session.ChatId;
            string lang = session.Language ?? "uk";
            bool isUk = lang != "en";
            string phoneHash = SecurityHelper.ComputePhoneHash(account.Phone);
            string clientName = string.IsNullOrWhiteSpace(account.FullName) ? account.Phone : account.FullName.Trim();

            Review saved = ReviewService.SaveOrUpdateBotReview(
                account.Id,
                chatId,
                phoneHash,
                clientName,
                rating,
                comment,
                out bool isUpdated
            );

            session.Step = "None";

            string stars = new string('★', saved.Rating) + new string('☆', 5 - saved.Rating);
            string commentDisplay = string.IsNullOrWhiteSpace(saved.Comment)
                ? (isUk ? "Без коментаря" : "No comment")
                : EscapeMarkdown(saved.Comment.Trim());

            string confirmText = isUk
                ? $"*{(isUpdated ? "Відгук оновлено." : "Відгук збережено.")}*\n\n" +
                  $"Оцінка: *{saved.Rating}/5* ({stars})\n" +
                  $"Коментар: {commentDisplay}"
                : $"*{(isUpdated ? "Review updated." : "Review submitted.")}*\n\n" +
                  $"Rating: *{saved.Rating}/5* ({stars})\n" +
                  $"Comment: {commentDisplay}";

            await SendAccountMenu(bot, chatId, lang, confirmText, ct);

            string adminMsg =
                $"*{(isUpdated ? "Оновлено відгук" : "Новий відгук")}*\n" +
                $"Клієнт: {EscapeMarkdown(clientName)}\n" +
                $"Оцінка: {saved.Rating}/5 ({stars})\n" +
                $"Коментар: {(string.IsNullOrWhiteSpace(saved.Comment) ? "-" : EscapeMarkdown(saved.Comment.Trim()))}";

            foreach (long adminId in AdminChatIds)
            {
                try
                {
                    await bot.SendMessage(adminId, adminMsg, parseMode: ParseMode.Markdown, cancellationToken: ct);
                }
                catch { }
            }
        }

        private static async Task SendYesNoKeyboard(ITelegramBotClient bot, long chatId, string lang, string prompt, CancellationToken ct)
        {
            var keyboard = new ReplyKeyboardMarkup(new[]
            {
                new KeyboardButton[] { GetBtn(lang, "Yes"), GetBtn(lang, "No") }
            })
            {
                ResizeKeyboard = true,
                OneTimeKeyboard = true
            };

            await bot.SendMessage(chatId, prompt, parseMode: ParseMode.Markdown, replyMarkup: keyboard, cancellationToken: ct);
        }

        private static async Task SendCheckInDateKeyboard(ITelegramBotClient bot, long chatId, string lang, string prompt, CancellationToken ct)
        {
            var keyboard = new ReplyKeyboardMarkup(new[]
            {
                new KeyboardButton[] { GetBtn(lang, "Today"), GetBtn(lang, "Tomorrow") }
            })
            {
                ResizeKeyboard = true,
                OneTimeKeyboard = true
            };

            await bot.SendMessage(chatId, prompt, parseMode: ParseMode.Markdown, replyMarkup: keyboard, cancellationToken: ct);
        }

        private static async Task SendPaymentInvoiceAsync(ITelegramBotClient bot, long chatId, Order order, string lang, CancellationToken ct)
        {
            bool isUk = lang != "en";
            decimal payableAmount = (order.IsAdvanceBooking && order.PrepaymentAmount > 0)
                ? order.PrepaymentAmount
                : order.TotalPrice;
            int amountInKopecks = (int)(payableAmount * 100);

            string labelText = order.IsAdvanceBooking && order.PrepaymentAmount > 0
                ? (isUk ? $"Передплата 50% SkiHotel №{order.Id} ({order.SkiPassDays} дн.)" : $"50% Prepayment SkiHotel #{order.Id} ({order.SkiPassDays} days)")
                : (isUk ? $"Бронювання SkiHotel #{order.Id} ({order.SkiPassDays} дн.)" : $"SkiHotel Booking #{order.Id} ({order.SkiPassDays} days)");

            var prices = new List<LabeledPrice>
            {
                new LabeledPrice(labelText, amountInKopecks)
            };

            await bot.SendInvoice(
                chatId: chatId,
                title: isUk ? $"Замовлення №{order.Id} — SkiHotel" : $"Order #{order.Id} — SkiHotel",
                description: isUk
                    ? $"Оплата послуг SkiHotel (заїзд {OrderService.GetEffectiveCheckInDate(order):dd.MM.yyyy} з {OrderService.GuaranteedCheckInHour:00}:00, {order.SkiPassDays} дн.). Тестова картка Portmone: 4444 3333 2222 1111"
                    : $"SkiHotel services payment (check-in {OrderService.GetEffectiveCheckInDate(order):dd.MM.yyyy} from {OrderService.GuaranteedCheckInHour:00}:00, {order.SkiPassDays} days). Test card: 4444 3333 2222 1111",
                payload: order.Id.ToString(),
                providerToken: PaymentProviderToken,
                currency: "UAH",
                prices: prices,
                cancellationToken: ct
            );
        }

        #endregion

        #region Update & Callback Handling

        private static async Task HandleUpdateAsync(ITelegramBotClient bot, Update update, CancellationToken cancellationToken)
        {
            try
            {
                if (update.PreCheckoutQuery != null)
                {
                    var preCheckoutQuery = update.PreCheckoutQuery;
                    await bot.AnswerPreCheckoutQuery(
                        preCheckoutQueryId: preCheckoutQuery.Id,
                        cancellationToken: cancellationToken
                    );
                    return;
                }

                if (update.Message != null && update.Message.SuccessfulPayment != null)
                {
                    var payment = update.Message.SuccessfulPayment;
                    long chatId = update.Message.Chat.Id;
                    var session = Sessions.GetOrAdd(chatId, id => new BotSession { ChatId = id, Language = "uk" });
                    string lang = session.Language ?? "uk";
                    bool isUk = lang != "en";

                    if (int.TryParse(payment.InvoicePayload, out int orderId))
                    {
                        MarkOrderAsPaid(orderId);
                        decimal paidAmount = payment.TotalAmount / 100m;

                        await SendAccountMenu(
                            bot, chatId, lang,
                            isUk
                                ? $"✅ *Оплата на суму {paidAmount} {payment.Currency} пройшла успішно!*\n" +
                                  $"Замовлення *#{orderId}* автоматично підтверджено.\n" +
                                  $"🧾 ID транзакції: `{payment.ProviderPaymentChargeId}`"
                                : $"✅ *Payment of {paidAmount} {payment.Currency} succeeded!*\n" +
                                  $"Order *#{orderId}* is automatically confirmed.\n" +
                                  $"🧾 Transaction ID: `{payment.ProviderPaymentChargeId}`",
                            cancellationToken
                        );

                        foreach (long adminId in AdminChatIds)
                        {
                            try
                            {
                                await bot.SendMessage(
                                    adminId,
                                    $"💳 *Оплачено замовлення #{orderId}!*\nСума: *{paidAmount} UAH*\nТранзакція: `{payment.ProviderPaymentChargeId}`",
                                    parseMode: ParseMode.Markdown,
                                    cancellationToken: cancellationToken
                                );
                            }
                            catch { }
                        }
                    }
                    return;
                }

                if (update.CallbackQuery != null)
                {
                    await HandleCallbackQueryAsync(bot, update.CallbackQuery, cancellationToken);
                    return;
                }

                if (update.Message == null)
                    return;

                long msgChatId = update.Message.Chat.Id;
                var currentSession = Sessions.GetOrAdd(msgChatId, id => new BotSession { ChatId = id, Language = "uk" });
                string currentLang = currentSession.Language ?? "uk";
                bool currentIsUk = currentLang != "en";

                if (update.Message.Contact != null)
                {
                    string normalizedPhone = NormalizePhone(update.Message.Contact.PhoneNumber);
                    string contactName = $"{update.Message.Contact.FirstName} {update.Message.Contact.LastName}".Trim();

                    var account = GetAccountByPhone(normalizedPhone);
                    if (account == null)
                    {
                        account = CreateBotAccountByPhone(normalizedPhone, contactName, currentLang, msgChatId);
                    }
                    else
                    {
                        account.LastChatId = msgChatId;
                        if (string.IsNullOrWhiteSpace(account.FullName) && !string.IsNullOrWhiteSpace(contactName))
                            account.FullName = contactName;
                        UpdateBotAccount(account);
                    }

                    LinkOrdersToChatIdByPhone(normalizedPhone, msgChatId);

                    currentSession.LoggedInAccountId = account.Id;
                    currentSession.Step = "None";

                    await SendAccountMenu(
                        bot, msgChatId, currentLang,
                        currentIsUk
                            ? $"✅ *Номер `{normalizedPhone}` успішно прив'язано!*\n" +
                              $"Вітаємо, *{(string.IsNullOrWhiteSpace(account.FullName) ? normalizedPhone : account.FullName)}*!\n" +
                              $"Усі ваші замовлення за цим номером синхронізовано."
                            : $"✅ *Phone `{normalizedPhone}` successfully linked!*\n" +
                              $"Welcome, *{(string.IsNullOrWhiteSpace(account.FullName) ? normalizedPhone : account.FullName)}*!\n" +
                              $"All your orders for this number are synced.",
                        cancellationToken
                    );
                    return;
                }

                if (update.Message.Text != null)
                {
                    string text = update.Message.Text.Trim();

                    if (!HasValidCharacters(text))
                    {
                        await bot.SendMessage(
                            msgChatId,
                            "Повідомлення не може бути порожнім або без символів.",
                            cancellationToken: cancellationToken
                        );
                        return;
                    }

                    if (!currentSession.LoggedInAccountId.HasValue)
                    {
                        var existingAcc = GetAccountByChatId(msgChatId);
                        if (existingAcc != null)
                        {
                            currentSession.LoggedInAccountId = existingAcc.Id;
                            currentSession.Language = existingAcc.Language ?? "uk";
                            currentLang = currentSession.Language;
                            currentIsUk = currentLang != "en";
                        }
                    }

                    if (text == "/start" || text == LocalizationManager.Get(currentLang, "CmdStart") || MatchesBtn(text, currentLang, "Main"))
                    {
                        currentSession.Step = "None";

                        if (currentSession.LoggedInAccountId.HasValue)
                        {
                            var acc = GetAccountById(currentSession.LoggedInAccountId.Value);
                            if (acc != null)
                            {
                                await SendAccountMenu(
                                    bot, msgChatId, currentLang,
                                    currentIsUk
                                        ? $"🏠 *Головне меню ({acc.Phone})*\nОберіть потрібну дію:"
                                        : $"🏠 *Main Menu ({acc.Phone})*\nSelect an action:",
                                    cancellationToken
                                );
                                return;
                            }
                            currentSession.LoggedInAccountId = null;
                        }

                        await SendGuestMenu(
                            bot, msgChatId, currentLang,
                            currentIsUk
                                ? "🏔️ *Вітаємо у SkiHotel!*\n\nНатисніть кнопку *«📱 Поділитися номером телефону»* нижче, щоб увійти та синхронізувати ваші замовлення:"
                                : "🏔️ *Welcome to SkiHotel!*\n\nPress *«📱 Share Phone Number»* below to sign in and sync your bookings:",
                            cancellationToken
                        );
                        return;
                    }

                    if (MatchesBtn(text, currentLang, "Language") || LocalizationManager.IsMenuKey(currentLang, "MenuLanguage", text))
                    {
                        var inlineKeyboard = new InlineKeyboardMarkup(new[]
                        {
                            new InlineKeyboardButton[]
                            {
                                InlineKeyboardButton.WithCallbackData("Українська 🇺🇦", "lang_uk"),
                                InlineKeyboardButton.WithCallbackData("English 🇬🇧", "lang_en")
                            }
                        });

                        await bot.SendMessage(
                            chatId: msgChatId,
                            text: LocalizationManager.Get(currentLang, "ChooseLanguagePrompt"),
                            replyMarkup: inlineKeyboard,
                            cancellationToken: cancellationToken
                        );
                        return;
                    }

                    if (MatchesBtn(text, currentLang, "About") || LocalizationManager.IsMenuKey(currentLang, "MenuAbout", text))
                    {
                        await bot.SendMessage(
                            msgChatId,
                            LocalizationManager.Get(currentLang, "AboutText"),
                            parseMode: ParseMode.Markdown,
                            cancellationToken: cancellationToken
                        );
                        return;
                    }

                    if (text == "/admin" || text == LocalizationManager.Get(currentLang, "CmdAdmin"))
                    {
                        if (AdminChatIds.Contains(msgChatId))
                        {
                            int totalBotUsers = GetBotAccountsCount();
                            await bot.SendMessage(
                                msgChatId,
                                currentIsUk
                                    ? $"📈 *Статистика SkiHotel:*\n\nПрив'язаних акаунтів у боті: *{totalBotUsers}*"
                                    : $"📈 *SkiHotel Statistics:*\n\nLinked bot accounts: *{totalBotUsers}*",
                                parseMode: ParseMode.Markdown,
                                cancellationToken: cancellationToken
                            );
                        }
                        else
                        {
                            await bot.SendMessage(msgChatId, LocalizationManager.Get(currentLang, "AdminAccessDenied"), cancellationToken: cancellationToken);
                        }
                        return;
                    }

                    if ((currentSession.Step == "ReviewRating" || currentSession.Step == "ReviewComment")
                        && (text.Equals("/review", StringComparison.OrdinalIgnoreCase)
                            || MatchesBtn(text, currentLang, "Review")
                            || MatchesBtn(text, currentLang, "ViewParams")
                            || MatchesBtn(text, currentLang, "UpdateParams")
                            || MatchesBtn(text, currentLang, "Order")
                            || MatchesBtn(text, currentLang, "OrderInfo")
                            || MatchesBtn(text, currentLang, "ContactAdmin")
                            || MatchesBtn(text, currentLang, "Logout")))
                    {
                        currentSession.Step = "None";
                    }

                    if (currentSession.Step != "None")
                    {
                        await HandleStepInputAsync(bot, currentSession, text, cancellationToken);
                        return;
                    }

                    if (!currentSession.LoggedInAccountId.HasValue)
                    {
                        await SendGuestMenu(
                            bot, msgChatId, currentLang,
                            currentIsUk
                                ? "Для роботи з ботом натисніть кнопку *«📱 Поділитися номером телефону»*."
                                : "To use the bot, please press *«📱 Share Phone Number»*.",
                            cancellationToken
                        );
                        return;
                    }

                    BotAccount account = GetAccountById(currentSession.LoggedInAccountId.Value);
                    if (account == null)
                    {
                        currentSession.LoggedInAccountId = null;
                        await SendGuestMenu(
                            bot, msgChatId, currentLang,
                            currentIsUk ? "Акаунт не знайдено. Підтвердіть номер телефону знову." : "Account not found. Please share your phone number again.",
                            cancellationToken
                        );
                        return;
                    }

                    if (MatchesBtn(text, currentLang, "ViewParams"))
                    {
                        var recentOrders = GetRecentOrdersForAccount(account);
                        string ordersBlock = recentOrders.Count == 0
                            ? (currentIsUk ? "Бронювань ще немає." : "No bookings yet.")
                            : string.Join("\n", recentOrders.Select(o =>
                                $"• #{o.Id} ({OrderService.GetEffectiveCheckInDate(o):dd.MM.yyyy}, {o.SkiPassDays} дн., {o.TotalPrice} грн) — {FormatOrderStatus(o.Status, currentLang)}"
                            ));

                        string notSpec = currentIsUk ? "Не вказано" : "Not specified";
                        string profileText = currentIsUk
                            ? $"📋 *Ваш профіль (`{account.Phone}`):*\n\n" +
                              $"• Ім'я: {(string.IsNullOrWhiteSpace(account.FullName) ? notSpec : account.FullName)}\n" +
                              $"• Телефон: *{account.Phone}*\n" +
                              $"• Email: {(string.IsNullOrWhiteSpace(account.Email) ? notSpec : account.Email)}\n" +
                              $"• Зріст: *{account.Height}* см\n" +
                              $"• Вага: *{account.Weight}* кг\n" +
                              $"• Розмір взуття: *{account.ShoeSize}*\n" +
                              $"• Рівень катання: *{FormatSkillDisplay(account.SkillLevel, currentLang)}*\n\n" +
                              $"🧾 *Останні бронювання:*\n{ordersBlock}"
                            : $"📋 *Your Profile (`{account.Phone}`):*\n\n" +
                              $"• Name: {(string.IsNullOrWhiteSpace(account.FullName) ? notSpec : account.FullName)}\n" +
                              $"• Phone: *{account.Phone}*\n" +
                              $"• Email: {(string.IsNullOrWhiteSpace(account.Email) ? notSpec : account.Email)}\n" +
                              $"• Height: *{account.Height}* cm\n" +
                              $"• Weight: *{account.Weight}* kg\n" +
                              $"• Shoe size: *{account.ShoeSize}*\n" +
                              $"• Skill level: *{FormatSkillDisplay(account.SkillLevel, currentLang)}*\n\n" +
                              $"🧾 *Recent Bookings:*\n{ordersBlock}";

                        await bot.SendMessage(msgChatId, profileText, parseMode: ParseMode.Markdown, cancellationToken: cancellationToken);
                        return;
                    }

                    if (MatchesBtn(text, currentLang, "UpdateParams"))
                    {
                        currentSession.Step = "EditFullName";
                        await bot.SendMessage(
                            msgChatId,
                            currentIsUk
                                ? "✏️ *Оновлення параметрів*\n\nВведіть ваше *Ім'я та Прізвище*:"
                                : "✏️ *Update Parameters*\n\nEnter your *Full Name*:",
                            parseMode: ParseMode.Markdown,
                            cancellationToken: cancellationToken
                        );
                        return;
                    }

                    if (MatchesBtn(text, currentLang, "Review") || text.Equals("/review", StringComparison.OrdinalIgnoreCase))
                    {
                        await OpenReviewMenuAsync(bot, currentSession, account, cancellationToken);
                        return;
                    }

                    if (MatchesBtn(text, currentLang, "ContactAdmin"))
                    {
                        currentSession.Step = "ChatWithAdmin";
                        await bot.SendMessage(
                            msgChatId,
                            currentIsUk
                                ? "💬 *Чат з адміністратором SkiHotel*\n\nНапишіть ваше запитання одним повідомленням — адміністратор побачить його у програмі та відповість вам сюди:"
                                : "💬 *Chat with SkiHotel Administrator*\n\nWrite your question in a single message — our administrator will see it in the app and reply here:",
                            parseMode: ParseMode.Markdown,
                            cancellationToken: cancellationToken
                        );
                        return;
                    }

                    if (MatchesBtn(text, currentLang, "OrderInfo"))
                    {
                        string infoText = currentIsUk
                            ? "📄 *Інформація про замовлення та оплату в SkiHotel*\n\n" +
                              "1️⃣ *Тарифи:*\n" +
                              "   • Скі-пас: *1000 грн / день*\n" +
                              "   • Прокат повного комплекту: *800 грн*\n" +
                              "   • Номер у готелі: *2500 грн / день*\n" +
                              "   • Сніданок: *300 грн / день*\n" +
                              "   • Сауна: *500 грн*\n" +
                              "2️⃣ *Умови резервування:* Бронювання наперед можливе до 1 року з обов'язковою передплатою 50%. Заселення — з 14:00, виїзд — до 12:00.\n" +
                              "3️⃣ *Онлайн-оплата:* Після оформлення замовлення бот одразу виставить рахунок для швидкої оплати карткою прямо у Telegram (Portmone)."
                            : "📄 *Booking & Payment Information at SkiHotel*\n\n" +
                              "1️⃣ *Rates:*\n" +
                              "   • Ski pass: *1000 UAH / day*\n" +
                              "   • Full rental set: *800 UAH*\n" +
                              "   • Hotel room: *2500 UAH / day*\n" +
                              "   • Breakfast: *300 UAH / day*\n" +
                              "   • Sauna: *500 UAH*\n" +
                              "2️⃣ *Reservation terms:* Advance booking is available up to 1 year ahead with a 50% prepayment. Check-in is from 14:00, check-out by 12:00.\n" +
                              "3️⃣ *Online Payment:* Right after creating an order, the bot sends an instant Telegram payment invoice.";

                        await bot.SendMessage(msgChatId, infoText, parseMode: ParseMode.Markdown, cancellationToken: cancellationToken);
                        return;
                    }

                    if (MatchesBtn(text, currentLang, "Order"))
                    {
                        if (LastOrderTimeByChat.TryGetValue(msgChatId, out DateTime lastOrderAt))
                        {
                            double elapsedSeconds = (DateTime.Now - lastOrderAt).TotalSeconds;
                            if (elapsedSeconds < OrderCooldownSeconds)
                            {
                                int waitLeft = (int)Math.Ceiling(OrderCooldownSeconds - elapsedSeconds);
                                await bot.SendMessage(
                                    msgChatId,
                                    currentIsUk
                                        ? $"⏳ Зачекайте ще *{waitLeft} сек.* перед створенням наступного замовлення."
                                        : $"⏳ Please wait *{waitLeft} sec.* before placing another order.",
                                    parseMode: ParseMode.Markdown,
                                    cancellationToken: cancellationToken
                                );
                                return;
                            }
                        }

                        if (account.Height <= 0 || account.Weight <= 0 || account.ShoeSize <= 0)
                        {
                            await bot.SendMessage(
                                msgChatId,
                                currentIsUk
                                    ? "⚠️ *Ваші параметри ще не заповнені!*\n\nСпочатку натисніть *«✏️ Змінити параметри»* та вкажіть зріст, вагу і розмір взуття."
                                    : "⚠️ *Your parameters are not set yet!*\n\nPlease press *«✏️ Update Parameters»* first and set your height, weight, and shoe size.",
                                parseMode: ParseMode.Markdown,
                                cancellationToken: cancellationToken
                            );
                            return;
                        }

                        currentSession.Draft = new DraftOrder();
                        currentSession.Step = "OrderCheckInDate";
                        await SendCheckInDateKeyboard(
                            bot, msgChatId, currentLang,
                            currentIsUk
                                ? $"📅 *Нове замовлення (крок 1/6 — Дата заїзду)*\n\nОберіть кнопку нижче або введіть дату заїзду у форматі *ДД.ММ.РРРР* (до *{DateTime.Today.AddYears(1):dd.MM.yyyy}*):"
                                : $"📅 *New Order (step 1/6 — Check-in Date)*\n\nChoose a button below or enter the check-in date as *DD.MM.YYYY* (up to *{DateTime.Today.AddYears(1):dd.MM.yyyy}*):",
                            cancellationToken
                        );
                        return;
                    }

                    if (MatchesBtn(text, currentLang, "Logout"))
                    {
                        currentSession.Step = "ConfirmLogout";
                        await SendYesNoKeyboard(
                            bot, msgChatId, currentLang,
                            currentIsUk
                                ? "🚪 *Ви дійсно хочете відв'язати номер телефону від цього чату?*"
                                : "🚪 *Are you sure you want to unlink your phone number from this chat?*",
                            cancellationToken
                        );
                        return;
                    }

                    string clientDisplay = string.IsNullOrWhiteSpace(account.FullName) ? account.Phone : $"{account.FullName} ({account.Phone})";
                    SaveChatMessage(msgChatId, "Client", text);
                    OnClientMessageReceived?.Invoke(msgChatId, clientDisplay, text);

                    await SendAccountMenu(
                        bot, msgChatId, currentLang,
                        currentIsUk
                            ? "📩 Ваше повідомлення передано адміністратору SkiHotel. Очікуйте відповідь у цьому чаті!"
                            : "📩 Your message has been forwarded to the SkiHotel administrator. Expect a reply here!",
                        cancellationToken
                    );
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }
        }

        private static async Task HandleStepInputAsync(ITelegramBotClient bot, BotSession session, string text, CancellationToken ct)
        {
            long chatId = session.ChatId;
            string lang = session.Language ?? "uk";
            bool isUk = lang != "en";

            switch (session.Step)
            {
                case "ChatWithAdmin":
                    {
                        session.Step = "None";
                        var acc = session.LoggedInAccountId.HasValue ? GetAccountById(session.LoggedInAccountId.Value) : null;
                        string clientDisplay = acc != null
                            ? (string.IsNullOrWhiteSpace(acc.FullName) ? acc.Phone : $"{acc.FullName} ({acc.Phone})")
                            : $"Chat {chatId}";

                        SaveChatMessage(chatId, "Client", text);
                        OnClientMessageReceived?.Invoke(chatId, clientDisplay, text);

                        await SendAccountMenu(
                            bot, chatId, lang,
                            isUk
                                ? "✅ Повідомлення надіслано адміністратору! Ви отримаєте відповідь прямо сюди."
                                : "✅ Message sent to the administrator! You will receive a reply right here.",
                            ct
                        );
                        break;
                    }

                case "ConfirmLogout":
                    {
                        if (MatchesBtn(text, lang, "Yes"))
                        {
                            if (session.LoggedInAccountId.HasValue)
                            {
                                var acc = GetAccountById(session.LoggedInAccountId.Value);
                                if (acc != null)
                                {
                                    acc.LastChatId = null;
                                    UpdateBotAccount(acc);
                                }
                            }
                            session.LoggedInAccountId = null;
                            session.Step = "None";
                            await SendGuestMenu(
                                bot, chatId, lang,
                                isUk
                                    ? "👋 Номер телефону відв'язано. Щоб увійти знову, поділіться контактом."
                                    : "👋 Phone number unlinked. Share your contact again to sign in.",
                                ct
                            );
                        }
                        else if (MatchesBtn(text, lang, "No"))
                        {
                            session.Step = "None";
                            await SendAccountMenu(
                                bot, chatId, lang,
                                isUk ? "Скасовано. Ви залишаєтесь у профілі." : "Cancelled. You remain signed in.",
                                ct
                            );
                        }
                        else
                        {
                            await SendYesNoKeyboard(
                                bot, chatId, lang,
                                isUk ? "Оберіть *«Так»* або *«Ні»*:" : "Please choose *«Yes»* or *«No»*:",
                                ct
                            );
                        }
                        break;
                    }

                case "EditFullName":
                    {
                        session.Draft.PendingFullName = text.Trim();
                        session.Step = "EditEmail";
                        await bot.SendMessage(
                            chatId,
                            isUk ? "📧 Введіть ваш *Email*:" : "📧 Enter your *Email*:",
                            parseMode: ParseMode.Markdown,
                            cancellationToken: ct
                        );
                        break;
                    }

                case "EditEmail":
                    {
                        session.Draft.PendingEmail = text.Trim();
                        session.Step = "EditHeight";
                        await bot.SendMessage(
                            chatId,
                            isUk ? "📏 Вкажіть ваш *Зріст (см)* числом (наприклад, 175):" : "📏 Enter your *Height (cm)* as a number (e.g., 175):",
                            parseMode: ParseMode.Markdown,
                            cancellationToken: ct
                        );
                        break;
                    }

                case "EditHeight":
                    {
                        if (!int.TryParse(text, out int h) || h < 80 || h > 240)
                        {
                            await bot.SendMessage(
                                chatId,
                                isUk ? "❌ Введіть коректний зріст числом (80–240 см):" : "❌ Enter a valid height as a number (80–240 cm):",
                                cancellationToken: ct
                            );
                            return;
                        }
                        session.Draft.PendingHeight = h;
                        session.Step = "EditWeight";
                        await bot.SendMessage(
                            chatId,
                            isUk ? "⚖️ Вкажіть вашу *Вагу (кг)* числом (наприклад, 70):" : "⚖️ Enter your *Weight (kg)* as a number (e.g., 70):",
                            parseMode: ParseMode.Markdown,
                            cancellationToken: ct
                        );
                        break;
                    }

                case "EditWeight":
                    {
                        if (!int.TryParse(text, out int w) || w < 20 || w > 220)
                        {
                            await bot.SendMessage(
                                chatId,
                                isUk ? "❌ Введіть коректну вагу числом (20–220 кг):" : "❌ Enter a valid weight as a number (20–220 kg):",
                                cancellationToken: ct
                            );
                            return;
                        }
                        session.Draft.PendingWeight = w;
                        session.Step = "EditShoeSize";
                        await bot.SendMessage(
                            chatId,
                            isUk ? "👟 Вкажіть ваш *Розмір взуття* числом (наприклад, 42):" : "👟 Enter your *Shoe Size* as a number (e.g., 42):",
                            parseMode: ParseMode.Markdown,
                            cancellationToken: ct
                        );
                        break;
                    }

                case "EditShoeSize":
                    {
                        if (!int.TryParse(text, out int s) || s < 25 || s > 52)
                        {
                            await bot.SendMessage(
                                chatId,
                                isUk ? "❌ Введіть коректний розмір взуття числом (25–52):" : "❌ Enter a valid shoe size as a number (25–52):",
                                cancellationToken: ct
                            );
                            return;
                        }
                        session.Draft.PendingShoeSize = s;
                        session.Step = "EditSkill";

                        var skillKeyboard = new ReplyKeyboardMarkup(new[]
                        {
                            new KeyboardButton[]
                            {
                                isUk ? "Початківець" : "Beginner",
                                isUk ? "Середній" : "Intermediate",
                                isUk ? "Професіонал" : "Professional"
                            }
                        })
                        {
                            ResizeKeyboard = true,
                            OneTimeKeyboard = true
                        };

                        await bot.SendMessage(
                            chatId,
                            isUk ? "⛷️ Оберіть ваш *Рівень катання*:" : "⛷️ Choose your *Skill Level*:",
                            parseMode: ParseMode.Markdown,
                            replyMarkup: skillKeyboard,
                            cancellationToken: ct
                        );
                        break;
                    }

                case "EditSkill":
                    {
                        if (!session.LoggedInAccountId.HasValue)
                        {
                            session.Step = "None";
                            return;
                        }

                        var acc = GetAccountById(session.LoggedInAccountId.Value);
                        if (acc != null)
                        {
                            acc.FullName = session.Draft.PendingFullName ?? acc.FullName;
                            acc.Email = session.Draft.PendingEmail ?? acc.Email;
                            acc.Height = session.Draft.PendingHeight;
                            acc.Weight = session.Draft.PendingWeight;
                            acc.ShoeSize = session.Draft.PendingShoeSize;
                            acc.SkillLevel = NormalizeSkillFromInput(text);
                            acc.LastChatId = chatId;
                            UpdateBotAccount(acc);
                        }

                        session.Step = "None";
                        await SendAccountMenu(
                            bot, chatId, lang,
                            isUk
                                ? "✅ *Параметри успішно збережено в базі даних!*"
                                : "✅ *Parameters successfully saved to the database!*",
                            ct
                        );
                        break;
                    }

                case "OrderCheckInDate":
                    {
                        DateTime parsedDate;
                        if (MatchesBtn(text, lang, "Today"))
                        {
                            parsedDate = DateTime.Today;
                        }
                        else if (MatchesBtn(text, lang, "Tomorrow"))
                        {
                            parsedDate = DateTime.Today.AddDays(1);
                        }
                        else if (!DateTime.TryParseExact(
                            text.Trim(),
                            new[] { "dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "yyyy-MM-dd" },
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.None,
                            out parsedDate))
                        {
                            await SendCheckInDateKeyboard(
                                bot, chatId, lang,
                                isUk
                                    ? "❌ Некоректний формат дати. Введіть дату як *ДД.ММ.РРРР* (наприклад, *15.12.2026*) або натисніть кнопку:"
                                    : "❌ Invalid date format. Enter the date as *DD.MM.YYYY* (e.g., *15.12.2026*) or press a button:",
                                ct
                            );
                            return;
                        }

                        parsedDate = parsedDate.Date;
                        if (parsedDate < DateTime.Today || parsedDate > DateTime.Today.AddYears(1))
                        {
                            await SendCheckInDateKeyboard(
                                bot, chatId, lang,
                                isUk
                                    ? $"❌ Дата заїзду має бути в межах від *{DateTime.Today:dd.MM.yyyy}* до *{DateTime.Today.AddYears(1):dd.MM.yyyy}*:"
                                    : $"❌ Check-in date must be between *{DateTime.Today:dd.MM.yyyy}* and *{DateTime.Today.AddYears(1):dd.MM.yyyy}*:",
                                ct
                            );
                            return;
                        }

                        session.Draft.CheckInDate = parsedDate;
                        session.Step = "OrderDays";
                        await bot.SendMessage(
                            chatId,
                            isUk
                                ? $"📅 *Крок 2/6 — Кількість днів*\nОбрана дата заїзду: *{parsedDate:dd.MM.yyyy}* (заселення з {OrderService.GuaranteedCheckInHour:00}:00).\n\nВведіть кількість днів (від *1* до *14*):"
                                : $"📅 *Step 2/6 — Number of Days*\nSelected check-in date: *{parsedDate:dd.MM.yyyy}* (check-in from {OrderService.GuaranteedCheckInHour:00}:00).\n\nEnter number of days (from *1* to *14*):",
                            parseMode: ParseMode.Markdown,
                            cancellationToken: ct
                        );
                        break;
                    }

                case "OrderDays":
                    {
                        if (!int.TryParse(text, out int days) || days < 1 || days > 14)
                        {
                            await bot.SendMessage(
                                chatId,
                                isUk ? "❌ Введіть число від *1* до *14*:" : "❌ Enter a number from *1* to *14*:",
                                parseMode: ParseMode.Markdown,
                                cancellationToken: ct
                            );
                            return;
                        }

                        int freeSpots = OrderService.GetFreeSpotsForRange(session.Draft.CheckInDate, days);
                        if (freeSpots <= 0)
                        {
                            DateTime? nearest = OrderService.FindNearestAvailableDate(session.Draft.CheckInDate.AddDays(1), days);
                            string nearestText = nearest.HasValue
                                ? (isUk
                                    ? $" Найближча вільна дата для {days} дн.: *{nearest.Value:dd.MM.yyyy}* (заселення з {OrderService.GuaranteedCheckInHour:00}:00)."
                                    : $" Earliest available date for {days} day(s): *{nearest.Value:dd.MM.yyyy}* (check-in from {OrderService.GuaranteedCheckInHour:00}:00).")
                                : "";

                            session.Step = "OrderCheckInDate";
                            await SendCheckInDateKeyboard(
                                bot, chatId, lang,
                                isUk
                                    ? $"❌ На період *{session.Draft.CheckInDate:dd.MM.yyyy} - {session.Draft.CheckInDate.AddDays(days):dd.MM.yyyy}* вільних місць немає (зайнято 20 з 20).{nearestText}\n\nВведіть іншу дату заїзду (*ДД.ММ.РРРР*):"
                                    : $"❌ No available spots for *{session.Draft.CheckInDate:dd.MM.yyyy} - {session.Draft.CheckInDate.AddDays(days):dd.MM.yyyy}* (20 of 20 occupied).{nearestText}\n\nPlease enter another check-in date (*DD.MM.YYYY*):",
                                ct
                            );
                            return;
                        }

                        session.Draft.Days = days;
                        session.Step = "OrderEquipment";

                        var eqKeyboard = new ReplyKeyboardMarkup(new[]
                        {
                            new KeyboardButton[] { GetBtn(lang, "RentEquip"), GetBtn(lang, "OwnEquip") }
                        })
                        {
                            ResizeKeyboard = true,
                            OneTimeKeyboard = true
                        };

                        await bot.SendMessage(
                            chatId,
                            isUk
                                ? $"✓ Доступно місць на {session.Draft.CheckInDate:dd.MM.yyyy} - {session.Draft.CheckInDate.AddDays(days):dd.MM.yyyy}: *{freeSpots} з {OrderService.MaxCapacity}*.\n\n🎿 *Крок 3/6 — Спорядження*\nОберіть варіант:"
                                : $"✓ Available spots for {session.Draft.CheckInDate:dd.MM.yyyy} - {session.Draft.CheckInDate.AddDays(days):dd.MM.yyyy}: *{freeSpots} of {OrderService.MaxCapacity}*.\n\n🎿 *Step 3/6 — Equipment*\nChoose an option:",
                            parseMode: ParseMode.Markdown,
                            replyMarkup: eqKeyboard,
                            cancellationToken: ct
                        );
                        break;
                    }

                case "OrderEquipment":
                    {
                        if (text == GetBtn(lang, "OwnEquip") || text == GetBtn("uk", "OwnEquip") || text == GetBtn("en", "OwnEquip"))
                        {
                            session.Draft.OwnEquipment = true;
                        }
                        else if (text == GetBtn(lang, "RentEquip") || text == GetBtn("uk", "RentEquip") || text == GetBtn("en", "RentEquip"))
                        {
                            session.Draft.OwnEquipment = false;
                        }
                        else
                        {
                            await bot.SendMessage(
                                chatId,
                                isUk ? "Оберіть варіант спорядження з кнопок нижче." : "Choose an equipment option from the buttons below.",
                                cancellationToken: ct
                            );
                            return;
                        }

                        session.Step = "OrderHotel";
                        await SendYesNoKeyboard(
                            bot, chatId, lang,
                            isUk
                                ? "🏨 *Крок 4/6 — Номер у готелі (+2500 грн/день)?*"
                                : "🏨 *Step 4/6 — Hotel room (+2500 UAH/day)?*",
                            ct
                        );
                        break;
                    }

                case "OrderHotel":
                    {
                        if (!MatchesBtn(text, lang, "Yes") && !MatchesBtn(text, lang, "No"))
                        {
                            await SendYesNoKeyboard(bot, chatId, lang, isUk ? "Оберіть *Так* або *Ні*:" : "Choose *Yes* or *No*:", ct);
                            return;
                        }

                        session.Draft.HotelRoom = MatchesBtn(text, lang, "Yes");
                        session.Step = "OrderBreakfast";
                        await SendYesNoKeyboard(
                            bot, chatId, lang,
                            isUk
                                ? "🍳 *Крок 5/6 — Сніданок (+300 грн/день)?*"
                                : "🍳 *Step 5/6 — Breakfast (+300 UAH/day)?*",
                            ct
                        );
                        break;
                    }

                case "OrderBreakfast":
                    {
                        if (!MatchesBtn(text, lang, "Yes") && !MatchesBtn(text, lang, "No"))
                        {
                            await SendYesNoKeyboard(bot, chatId, lang, isUk ? "Оберіть *Так* або *Ні*:" : "Choose *Yes* or *No*:", ct);
                            return;
                        }

                        session.Draft.Breakfast = MatchesBtn(text, lang, "Yes");
                        session.Step = "OrderSauna";
                        await SendYesNoKeyboard(
                            bot, chatId, lang,
                            isUk
                                ? "🔥 *Крок 6/6 — Сауна (+500 грн)?*"
                                : "🔥 *Step 6/6 — Sauna (+500 UAH)?*",
                            ct
                        );
                        break;
                    }

                case "OrderSauna":
                    {
                        if (!MatchesBtn(text, lang, "Yes") && !MatchesBtn(text, lang, "No"))
                        {
                            await SendYesNoKeyboard(bot, chatId, lang, isUk ? "Оберіть *Так* або *Ні*:" : "Choose *Yes* or *No*:", ct);
                            return;
                        }

                        session.Draft.Sauna = MatchesBtn(text, lang, "Yes");
                        session.Draft.TotalPrice = CalculateDraftTotal(session.Draft);
                        session.Draft.IsAdvanceBooking = session.Draft.CheckInDate.Date > DateTime.Today;
                        session.Draft.PrepaymentAmount = session.Draft.IsAdvanceBooking
                            ? Math.Round(session.Draft.TotalPrice * 0.5m, 0)
                            : 0m;
                        session.Step = "OrderConfirm";

                        string yesStr = isUk ? "Так" : "Yes";
                        string noStr = isUk ? "Ні" : "No";
                        string eqStr = session.Draft.OwnEquipment
                            ? (isUk ? "Власне" : "Own")
                            : (isUk ? "Прокат" : "Rental");

                        DateTime checkIn = session.Draft.CheckInDate.Date;
                        DateTime checkOut = checkIn.AddDays(session.Draft.Days);
                        string prepayBlockUk = session.Draft.IsAdvanceBooking
                            ? $"• Передплата зараз (50%): *{session.Draft.PrepaymentAmount} грн*\n" +
                              $"• Залишок при заселенні: *{session.Draft.TotalPrice - session.Draft.PrepaymentAmount} грн*\n"
                            : $"• До сплати: *{session.Draft.TotalPrice} грн*\n";
                        string prepayBlockEn = session.Draft.IsAdvanceBooking
                            ? $"• Prepayment now (50%): *{session.Draft.PrepaymentAmount} UAH*\n" +
                              $"• Balance on check-in: *{session.Draft.TotalPrice - session.Draft.PrepaymentAmount} UAH*\n"
                            : $"• Total due: *{session.Draft.TotalPrice} UAH*\n";

                        string summary = isUk
                            ? $"🧾 *Підтвердження замовлення*\n\n" +
                              $"• Заїзд: *{checkIn:dd.MM.yyyy}* (з *{OrderService.GuaranteedCheckInHour:00}:00*)\n" +
                              $"• Виїзд: *{checkOut:dd.MM.yyyy}* (до *{OrderService.CheckOutHour:00}:00*)\n" +
                              $"• Днів: *{session.Draft.Days}*\n" +
                              $"• Спорядження: *{eqStr}*\n" +
                              $"• Готель: *{(session.Draft.HotelRoom ? yesStr : noStr)}*\n" +
                              $"• Сніданок: *{(session.Draft.Breakfast ? yesStr : noStr)}*\n" +
                              $"• Сауна: *{(session.Draft.Sauna ? yesStr : noStr)}*\n" +
                              $"• Загальна вартість: *{session.Draft.TotalPrice} грн*\n" +
                              prepayBlockUk + "\n" +
                              $"*Підтвердити створення замовлення та перейти до оплати?*"
                            : $"🧾 *Order Confirmation*\n\n" +
                              $"• Check-in: *{checkIn:dd.MM.yyyy}* (from *{OrderService.GuaranteedCheckInHour:00}:00*)\n" +
                              $"• Check-out: *{checkOut:dd.MM.yyyy}* (by *{OrderService.CheckOutHour:00}:00*)\n" +
                              $"• Days: *{session.Draft.Days}*\n" +
                              $"• Equipment: *{eqStr}*\n" +
                              $"• Hotel: *{(session.Draft.HotelRoom ? yesStr : noStr)}*\n" +
                              $"• Breakfast: *{(session.Draft.Breakfast ? yesStr : noStr)}*\n" +
                              $"• Sauna: *{(session.Draft.Sauna ? yesStr : noStr)}*\n" +
                              $"• Total cost: *{session.Draft.TotalPrice} UAH*\n" +
                              prepayBlockEn + "\n" +
                              $"*Confirm order creation and proceed to payment?*";

                        await SendYesNoKeyboard(bot, chatId, lang, summary, ct);
                        break;
                    }

                case "OrderConfirm":
                    {
                        if (MatchesBtn(text, lang, "No"))
                        {
                            session.Step = "None";
                            await SendAccountMenu(
                                bot, chatId, lang,
                                isUk ? "❌ Замовлення скасовано." : "❌ Order cancelled.",
                                ct
                            );
                            return;
                        }

                        if (!MatchesBtn(text, lang, "Yes"))
                        {
                            await SendYesNoKeyboard(
                                bot, chatId, lang,
                                isUk ? "Оберіть *«Так»* для підтвердження або *«Ні»* для скасування:" : "Choose *«Yes»* to confirm or *«No»* to cancel:",
                                ct
                            );
                            return;
                        }

                        if (!session.LoggedInAccountId.HasValue)
                        {
                            session.Step = "None";
                            return;
                        }

                        var acc = GetAccountById(session.LoggedInAccountId.Value);
                        if (acc == null)
                        {
                            session.LoggedInAccountId = null;
                            session.Step = "None";
                            return;
                        }

                        acc.LastChatId = chatId;
                        UpdateBotAccount(acc);

                        string clientName = string.IsNullOrWhiteSpace(acc.FullName) ? acc.Phone : acc.FullName.Trim();
                        string phone = acc.Phone.Trim();
                        string email = string.IsNullOrWhiteSpace(acc.Email) ? $"{phone.Replace("+", "")}@skihotel.local" : acc.Email.Trim();
                        string skill = NormalizeSkillFromInput(acc.SkillLevel);

                        if (OrderService.GetFreeSpotsForRange(session.Draft.CheckInDate, session.Draft.Days) <= 0)
                        {
                            session.Step = "None";
                            await SendAccountMenu(
                                bot, chatId, lang,
                                isUk
                                    ? $"❌ На обраний період ({session.Draft.CheckInDate:dd.MM.yyyy}) вільні місця закінчилися."
                                    : $"❌ No free spots remain for the selected period ({session.Draft.CheckInDate:dd.MM.yyyy}).",
                                ct
                            );
                            return;
                        }

                        Order order = new Order
                        {
                            ClientName = clientName,
                            Phone = phone,
                            Email = email,
                            HasEquipment = session.Draft.OwnEquipment ? "Yes" : "No",
                            Weight = acc.Weight + " kg",
                            Height = acc.Height + " cm",
                            ShoeSize = acc.ShoeSize.ToString(),
                            SkillLevel = skill,
                            SkiPassDays = session.Draft.Days,
                            HotelRoom = session.Draft.HotelRoom ? "Yes" : "No",
                            Breakfast = session.Draft.Breakfast,
                            Sauna = session.Draft.Sauna,
                            TotalPrice = session.Draft.TotalPrice,
                            CheckInDate = session.Draft.CheckInDate.Date.AddHours(OrderService.GuaranteedCheckInHour),
                            CheckOutDate = session.Draft.CheckInDate.Date.AddDays(session.Draft.Days).AddHours(OrderService.CheckOutHour),
                            GuaranteedCheckInTime = $"{OrderService.GuaranteedCheckInHour:00}:00",
                            IsAdvanceBooking = session.Draft.IsAdvanceBooking,
                            PrepaymentAmount = session.Draft.PrepaymentAmount,
                            Status = "Incoming",
                            BotChatId = chatId
                        };

                        if (session.Draft.OwnEquipment)
                        {
                            order.Skis = "Own";
                            order.Boots = "Own";
                            order.Poles = "Own";
                        }
                        else
                        {
                            order.Skis = EquipmentService.GetSkiLength(acc.Height, skill);
                            order.Boots = EquipmentService.GetBootSize(acc.ShoeSize);
                            order.Poles = EquipmentService.GetPoleLength(acc.Height);
                        }

                        OrderService.SaveOrder(order);
                        LastOrderTimeByChat[chatId] = DateTime.Now;
                        session.Step = "None";

                        await SendNewOrderNotificationAsync(order);

                        decimal payableNow = (order.IsAdvanceBooking && order.PrepaymentAmount > 0)
                            ? order.PrepaymentAmount
                            : order.TotalPrice;
                        string payLabelUk = order.IsAdvanceBooking
                            ? $" (передплата 50% від {order.TotalPrice} UAH)"
                            : "";
                        string payLabelEn = order.IsAdvanceBooking
                            ? $" (50% prepayment of {order.TotalPrice} UAH)"
                            : "";

                        await SendAccountMenu(
                            bot, chatId, lang,
                            isUk
                                ? $"✅ *Замовлення #{order.Id} створено!*\nНатисніть кнопку *«Заплатити {payableNow} UAH»*{payLabelUk} у картці рахунку нижче для оплати:"
                                : $"✅ *Order #{order.Id} created!*\nPress *«Pay {payableNow} UAH»*{payLabelEn} in the invoice card below to pay:",
                            ct
                        );

                        await SendPaymentInvoiceAsync(bot, chatId, order, lang, ct);
                        break;
                    }

                case "ReviewRating":
                    {
                        if (MatchesBtn(text, lang, "Cancel") || text.Equals("/cancel", StringComparison.OrdinalIgnoreCase))
                        {
                            session.Step = "None";
                            await SendAccountMenu(
                                bot, chatId, lang,
                                isUk ? "Дію скасовано." : "Action cancelled.",
                                ct
                            );
                            return;
                        }

                        if (!TryParseReviewRating(text, out int rating))
                        {
                            await SendReviewRatingKeyboard(
                                bot, chatId, lang,
                                isUk ? "Вкажіть коректну оцінку числом від 1 до 5 або оберіть кнопку нижче:" : "Please enter a rating from 1 to 5 or choose a button below:",
                                ct
                            );
                            return;
                        }

                        if (!session.LoggedInAccountId.HasValue)
                        {
                            session.Step = "None";
                            return;
                        }

                        var acc = GetAccountById(session.LoggedInAccountId.Value);
                        if (acc == null)
                        {
                            session.LoggedInAccountId = null;
                            session.Step = "None";
                            return;
                        }

                        if (session.ReviewEditMode == "RatingOnly")
                        {
                            string phoneHash = SecurityHelper.ComputePhoneHash(acc.Phone);
                            Review existing = ReviewService.GetReviewByBotUser(acc.Id, chatId, phoneHash);
                            await SaveAndNotifyBotReviewAsync(bot, session, acc, rating, existing?.Comment ?? "", ct);
                            return;
                        }

                        session.PendingReviewRating = rating;
                        session.Step = "ReviewComment";
                        await SendReviewCommentKeyboard(
                            bot, chatId, lang,
                            isUk
                                ? $"Оцінку *{rating}/5* обрано.\n\nВведіть текст відгуку (до 1000 символів) або натисніть «Без коментаря»:"
                                : $"Rating *{rating}/5* selected.\n\nEnter your review text (up to 1000 characters) or press «No comment»:",
                            true,
                            ct
                        );
                        break;
                    }

                case "ReviewComment":
                    {
                        if (MatchesBtn(text, lang, "Cancel") || text.Equals("/cancel", StringComparison.OrdinalIgnoreCase))
                        {
                            session.Step = "None";
                            await SendAccountMenu(
                                bot, chatId, lang,
                                isUk ? "Дію скасовано." : "Action cancelled.",
                                ct
                            );
                            return;
                        }

                        if (!session.LoggedInAccountId.HasValue)
                        {
                            session.Step = "None";
                            return;
                        }

                        var acc = GetAccountById(session.LoggedInAccountId.Value);
                        if (acc == null)
                        {
                            session.LoggedInAccountId = null;
                            session.Step = "None";
                            return;
                        }

                        bool skipComment = session.ReviewEditMode != "CommentOnly" && MatchesBtn(text, lang, "SkipComment");
                        string comment = skipComment ? "" : text.Trim();

                        if (comment.Length > 1000)
                        {
                            await SendReviewCommentKeyboard(
                                bot, chatId, lang,
                                isUk ? "Текст занадто довгий. Скоротіть відгук до 1000 символів:" : "Text is too long. Please keep your review within 1000 characters:",
                                session.ReviewEditMode != "CommentOnly",
                                ct
                            );
                            return;
                        }

                        int rating = session.PendingReviewRating;
                        if (session.ReviewEditMode == "CommentOnly")
                        {
                            string phoneHash = SecurityHelper.ComputePhoneHash(acc.Phone);
                            Review existing = ReviewService.GetReviewByBotUser(acc.Id, chatId, phoneHash);
                            rating = existing?.Rating ?? 5;
                        }

                        await SaveAndNotifyBotReviewAsync(bot, session, acc, rating, comment, ct);
                        break;
                    }
            }
        }

        #endregion

        private static async Task HandleCallbackQueryAsync(ITelegramBotClient bot, CallbackQuery callbackQuery, CancellationToken cancellationToken)
        {
            if (callbackQuery?.Message == null || string.IsNullOrEmpty(callbackQuery.Data))
                return;

            long chatId = callbackQuery.Message.Chat.Id;
            int messageId = callbackQuery.Message.MessageId;
            string callbackKey = $"{chatId}:{messageId}:{callbackQuery.Data}";

            if (!ProcessedCallbacks.Add(callbackKey))
            {
                await bot.AnswerCallbackQuery(callbackQuery.Id, "Дію вже виконано.", cancellationToken: cancellationToken);
                return;
            }

            var session = Sessions.GetOrAdd(chatId, id => new BotSession { ChatId = id, Language = "uk" });

            if (callbackQuery.Data.StartsWith("lang_"))
            {
                string selectedLang = callbackQuery.Data.Replace("lang_", "");
                if (selectedLang != "uk" && selectedLang != "en") selectedLang = "uk";

                session.Language = selectedLang;

                if (session.LoggedInAccountId.HasValue)
                {
                    var acc = GetAccountById(session.LoggedInAccountId.Value);
                    if (acc != null)
                    {
                        acc.Language = selectedLang;
                        acc.LastChatId = chatId;
                        UpdateBotAccount(acc);
                    }
                }

                await bot.AnswerCallbackQuery(callbackQuery.Id, cancellationToken: cancellationToken);
                await bot.EditMessageReplyMarkup(chatId, messageId, replyMarkup: null, cancellationToken: cancellationToken);

                string langMsg = selectedLang == "en"
                    ? "Language successfully changed to English! 🇬🇧"
                    : "Мову успішно змінено на Українську! 🇺🇦";

                await bot.SendMessage(chatId, langMsg, cancellationToken: cancellationToken);

                if (session.LoggedInAccountId.HasValue)
                {
                    await SendAccountMenu(
                        bot, chatId, selectedLang,
                        selectedLang == "en" ? "Select an action from the menu:" : "Оберіть дію з меню:",
                        cancellationToken
                    );
                }
                else
                {
                    await SendGuestMenu(
                        bot, chatId, selectedLang,
                        selectedLang == "en" ? "Share your phone number to continue:" : "Поділіться номером телефону для продовження:",
                        cancellationToken
                    );
                }
                return;
            }

            if (callbackQuery.Data.StartsWith("review_edit_"))
            {
                await bot.AnswerCallbackQuery(callbackQuery.Id, cancellationToken: cancellationToken);
                try { await bot.EditMessageReplyMarkup(chatId, messageId, replyMarkup: null, cancellationToken: cancellationToken); } catch { }

                if (!session.LoggedInAccountId.HasValue)
                {
                    var linked = GetAccountByChatId(chatId);
                    if (linked != null)
                    {
                        session.LoggedInAccountId = linked.Id;
                        session.Language = linked.Language ?? "uk";
                    }
                }

                string lang = session.Language ?? "uk";
                bool isUk = lang != "en";

                if (!session.LoggedInAccountId.HasValue)
                {
                    await SendGuestMenu(
                        bot, chatId, lang,
                        isUk ? "Поділіться номером телефону для продовження:" : "Share your phone number to continue:",
                        cancellationToken
                    );
                    return;
                }

                if (callbackQuery.Data == "review_edit_all")
                {
                    session.ReviewEditMode = "All";
                    session.Step = "ReviewRating";
                    await SendReviewRatingKeyboard(
                        bot, chatId, lang,
                        isUk ? "Оберіть нову оцінку від 1 до 5:" : "Select a new rating from 1 to 5:",
                        cancellationToken
                    );
                }
                else if (callbackQuery.Data == "review_edit_rating")
                {
                    session.ReviewEditMode = "RatingOnly";
                    session.Step = "ReviewRating";
                    await SendReviewRatingKeyboard(
                        bot, chatId, lang,
                        isUk ? "Оберіть нову оцінку від 1 до 5:" : "Select a new rating from 1 to 5:",
                        cancellationToken
                    );
                }
                else if (callbackQuery.Data == "review_edit_comment")
                {
                    session.ReviewEditMode = "CommentOnly";
                    session.Step = "ReviewComment";
                    await SendReviewCommentKeyboard(
                        bot, chatId, lang,
                        isUk ? "Введіть новий текст відгуку (до 1000 символів):" : "Enter your updated review comment (up to 1000 characters):",
                        false,
                        cancellationToken
                    );
                }
            }
        }

        private static Task HandleErrorAsync(
            ITelegramBotClient bot,
            Exception exception,
            HandleErrorSource source,
            CancellationToken cancellationToken)
        {
            Console.WriteLine($"TELEGRAM BOT ERROR ({source}): {exception.Message}");
            return Task.CompletedTask;
        }
    }
}