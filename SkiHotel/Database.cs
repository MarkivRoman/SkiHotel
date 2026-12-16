using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.IO;
using SkiHotel.Models;

namespace SkiHotel
{
    public static class Database
    {
        private static string connectionString = @"Server=(localdb)\MSSQLLocalDB;Database=SkiHotelDB;Trusted_Connection=True;";

        public static SqlConnection GetConnection()
        {
            return new SqlConnection(connectionString);
        }

        public static void InitializeDatabase()
        {
            string masterConnectionString = @"Server=(localdb)\MSSQLLocalDB;Database=master;Trusted_Connection=True;";
            using (var masterConn = new SqlConnection(masterConnectionString))
            {
                masterConn.Open();
                string createDbQuery = "IF NOT EXISTS (SELECT * FROM sys.databases WHERE name = 'SkiHotelDB') CREATE DATABASE SkiHotelDB;";
                using (var cmd = new SqlCommand(createDbQuery, masterConn))
                {
                    cmd.ExecuteNonQuery();
                }
            }

            using (var conn = GetConnection())
            {
                conn.Open();

                string createUsersTable = @"
                    IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Users')
                    BEGIN
                        CREATE TABLE Users (
                            Id INT IDENTITY(1,1) PRIMARY KEY,
                            Username NVARCHAR(100) UNIQUE,
                            PasswordHash NVARCHAR(256),
                            Role NVARCHAR(50)
                        )
                    END";
                ExecuteNonQuery(conn, createUsersTable);

                string createBotAccountsTable = @"
                    IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'BotAccounts')
                    BEGIN
                        CREATE TABLE BotAccounts (
                            Id INT IDENTITY(1,1) PRIMARY KEY,
                            Username NVARCHAR(100) NOT NULL UNIQUE,
                            PasswordHash NVARCHAR(256) NOT NULL,
                            Language NVARCHAR(10) NOT NULL DEFAULT 'uk',
                            FullName NVARCHAR(MAX) NULL,
                            Phone NVARCHAR(MAX) NULL,
                            PhoneHash NVARCHAR(64) NULL,
                            Email NVARCHAR(MAX) NULL,
                            Height INT NOT NULL DEFAULT 0,
                            Weight INT NOT NULL DEFAULT 0,
                            ShoeSize INT NOT NULL DEFAULT 0,
                            SkillLevel NVARCHAR(100) NULL,
                            LastChatId BIGINT NULL,
                            CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
                        )
                    END";
                ExecuteNonQuery(conn, createBotAccountsTable);

                string createOrdersTable = @"
                    IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Orders')
                    BEGIN
                        CREATE TABLE Orders (
                            Id INT IDENTITY(1,1) PRIMARY KEY,
                            CreatedAt DATETIME NOT NULL,
                            ClientName NVARCHAR(MAX),
                            Phone NVARCHAR(MAX),
                            PhoneHash NVARCHAR(64) NULL,
                            Email NVARCHAR(MAX),
                            HasEquipment NVARCHAR(50),
                            Weight NVARCHAR(50),
                            Height NVARCHAR(50),
                            ShoeSize NVARCHAR(50),
                            SkillLevel NVARCHAR(100),
                            Skis NVARCHAR(100),
                            Boots NVARCHAR(100),
                            Poles NVARCHAR(100),
                            SkiPassDays INT,
                            HotelRoom NVARCHAR(50),
                            Breakfast BIT,
                            Sauna BIT,
                            TotalPrice DECIMAL(18, 2),
                            Status NVARCHAR(50),
                            BotChatId BIGINT NULL,
                            CheckInDate DATETIME NULL,
                            CheckOutDate DATETIME NULL,
                            GuaranteedCheckInTime NVARCHAR(10) NOT NULL DEFAULT '14:00',
                            PrepaymentAmount DECIMAL(18, 2) NOT NULL DEFAULT 0,
                            IsAdvanceBooking BIT NOT NULL DEFAULT 0,
                            ActualCheckInAt DATETIME NULL,
                            ActualCheckOutAt DATETIME NULL
                        )
                    END";
                ExecuteNonQuery(conn, createOrdersTable);

                string addOrderColumns = @"
                    IF NOT EXISTS (
                        SELECT * FROM sys.columns 
                        WHERE object_id = OBJECT_ID('Orders') AND name = 'BotChatId'
                    )
                    BEGIN
                        ALTER TABLE Orders ADD BotChatId BIGINT NULL;
                    END
                    IF NOT EXISTS (
                        SELECT * FROM sys.columns 
                        WHERE object_id = OBJECT_ID('Orders') AND name = 'CheckInDate'
                    )
                    BEGIN
                        ALTER TABLE Orders ADD CheckInDate DATETIME NULL;
                    END
                    IF NOT EXISTS (
                        SELECT * FROM sys.columns 
                        WHERE object_id = OBJECT_ID('Orders') AND name = 'CheckOutDate'
                    )
                    BEGIN
                        ALTER TABLE Orders ADD CheckOutDate DATETIME NULL;
                    END
                    IF NOT EXISTS (
                        SELECT * FROM sys.columns 
                        WHERE object_id = OBJECT_ID('Orders') AND name = 'GuaranteedCheckInTime'
                    )
                    BEGIN
                        ALTER TABLE Orders ADD GuaranteedCheckInTime NVARCHAR(10) NOT NULL DEFAULT '14:00';
                    END
                    IF NOT EXISTS (
                        SELECT * FROM sys.columns 
                        WHERE object_id = OBJECT_ID('Orders') AND name = 'PrepaymentAmount'
                    )
                    BEGIN
                        ALTER TABLE Orders ADD PrepaymentAmount DECIMAL(18, 2) NOT NULL DEFAULT 0;
                    END
                    IF NOT EXISTS (
                        SELECT * FROM sys.columns 
                        WHERE object_id = OBJECT_ID('Orders') AND name = 'IsAdvanceBooking'
                    )
                    BEGIN
                        ALTER TABLE Orders ADD IsAdvanceBooking BIT NOT NULL DEFAULT 0;
                    END
                    IF NOT EXISTS (
                        SELECT * FROM sys.columns 
                        WHERE object_id = OBJECT_ID('Orders') AND name = 'ActualCheckInAt'
                    )
                    BEGIN
                        ALTER TABLE Orders ADD ActualCheckInAt DATETIME NULL;
                    END
                    IF NOT EXISTS (
                        SELECT * FROM sys.columns 
                        WHERE object_id = OBJECT_ID('Orders') AND name = 'ActualCheckOutAt'
                    )
                    BEGIN
                        ALTER TABLE Orders ADD ActualCheckOutAt DATETIME NULL;
                    END";
                ExecuteNonQuery(conn, addOrderColumns);

                string addPaymentTrackingColumns = @"
                    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Orders') AND name = 'PaidOnline')
                    BEGIN
                        ALTER TABLE Orders ADD PaidOnline DECIMAL(18, 2) NOT NULL DEFAULT 0;
                    END
                    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Orders') AND name = 'PaidCash')
                    BEGIN
                        ALTER TABLE Orders ADD PaidCash DECIMAL(18, 2) NOT NULL DEFAULT 0;
                    END
                    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Orders') AND name = 'PaymentMethod')
                    BEGIN
                        ALTER TABLE Orders ADD PaymentMethod NVARCHAR(50) NOT NULL DEFAULT 'Unpaid';
                    END
                    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Orders') AND name = 'PhoneHash')
                    BEGIN
                        ALTER TABLE Orders ADD PhoneHash NVARCHAR(64) NULL;
                    END
                    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('BotAccounts') AND name = 'PhoneHash')
                    BEGIN
                        ALTER TABLE BotAccounts ADD PhoneHash NVARCHAR(64) NULL;
                    END
                    ALTER TABLE Orders ALTER COLUMN ClientName NVARCHAR(MAX);
                    ALTER TABLE Orders ALTER COLUMN Phone NVARCHAR(MAX);
                    ALTER TABLE Orders ALTER COLUMN Email NVARCHAR(MAX);
                    ALTER TABLE BotAccounts ALTER COLUMN FullName NVARCHAR(MAX) NULL;
                    ALTER TABLE BotAccounts ALTER COLUMN Phone NVARCHAR(MAX) NULL;
                    ALTER TABLE BotAccounts ALTER COLUMN Email NVARCHAR(MAX) NULL;";
                ExecuteNonQuery(conn, addPaymentTrackingColumns);

                string createReviewsTable = @"
                IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Reviews')
                BEGIN
                    CREATE TABLE Reviews (
                        Id INT IDENTITY(1,1) PRIMARY KEY,
                        CreatedAt DATETIME NOT NULL,
                        UpdatedAt DATETIME NULL,
                        ClientName NVARCHAR(MAX),
                        Rating INT,
                        Comment NVARCHAR(MAX),
                        BotAccountId INT NULL,
                        BotChatId BIGINT NULL,
                        PhoneHash NVARCHAR(64) NULL
                    );
                END";
                ExecuteNonQuery(conn, createReviewsTable);

                string addReviewColumns = @"
                    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Reviews') AND name = 'UpdatedAt')
                    BEGIN
                        ALTER TABLE Reviews ADD UpdatedAt DATETIME NULL;
                    END
                    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Reviews') AND name = 'BotAccountId')
                    BEGIN
                        ALTER TABLE Reviews ADD BotAccountId INT NULL;
                    END
                    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Reviews') AND name = 'BotChatId')
                    BEGIN
                        ALTER TABLE Reviews ADD BotChatId BIGINT NULL;
                    END
                    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Reviews') AND name = 'PhoneHash')
                    BEGIN
                        ALTER TABLE Reviews ADD PhoneHash NVARCHAR(64) NULL;
                    END
                    ALTER TABLE Reviews ALTER COLUMN ClientName NVARCHAR(MAX);
                    ALTER TABLE Reviews ALTER COLUMN Comment NVARCHAR(MAX);";
                ExecuteNonQuery(conn, addReviewColumns);

                string createEquipmentTable = @"
                    IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EquipmentInventory')
                    BEGIN
                        CREATE TABLE EquipmentInventory (
                            Id INT IDENTITY(1,1) PRIMARY KEY,
                            Category NVARCHAR(150),
                            SubCategory NVARCHAR(150),
                            ItemName NVARCHAR(200),
                            Quantity INT
                        )
                    END";
                ExecuteNonQuery(conn, createEquipmentTable);

                string createBotChatMessagesTable = @"
                    IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'BotChatMessages')
                    BEGIN
                        CREATE TABLE BotChatMessages (
                            Id INT IDENTITY(1,1) PRIMARY KEY,
                            ChatId BIGINT NOT NULL,
                            Sender NVARCHAR(50) NOT NULL,
                            MessageText NVARCHAR(MAX) NOT NULL,
                            SentAt DATETIME NOT NULL DEFAULT GETDATE()
                        )
                    END";
                ExecuteNonQuery(conn, createBotChatMessagesTable);

                SeedUsers(conn);

                MigrateLegacyEquipment(conn);
                MigrateLegacyOrders(conn);
                MigrateLegacyReviews(conn);
                EncryptExistingPlaintextData(conn);
            }
        }

        private static void ExecuteNonQuery(SqlConnection conn, string query)
        {
            using (var cmd = new SqlCommand(query, conn))
            {
                cmd.ExecuteNonQuery();
            }
        }

        private static void SeedUsers(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COUNT(*) FROM Users", conn))
            {
                if ((int)cmd.ExecuteScalar() == 0)
                {
                    string passMarkiv = SecurityHelper.HashPassword("markiv123");
                    string passMuhalchuk = SecurityHelper.HashPassword("muhalchuk123");
                    string passArendach = SecurityHelper.HashPassword("arendach123");

                    string insertQuery = $@"
                        INSERT INTO Users (Username, PasswordHash, Role) VALUES ('Markiv', '{passMarkiv}', 'Admin');
                        INSERT INTO Users (Username, PasswordHash, Role) VALUES ('Muhalchuk', '{passMuhalchuk}', 'User');
                        INSERT INTO Users (Username, PasswordHash, Role) VALUES ('Arendach', '{passArendach}', 'User');
                    ";
                    ExecuteNonQuery(conn, insertQuery);
                }
            }
        }

        private static void MigrateLegacyEquipment(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COUNT(*) FROM EquipmentInventory", conn))
            {
                if ((int)cmd.ExecuteScalar() > 0) return;
            }

            string filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "equipment.txt");
            if (File.Exists(filePath))
            {
                var lines = File.ReadAllLines(filePath);
                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var parts = line.Split('|');
                    if (parts.Length >= 4 && int.TryParse(parts[3].Trim(), out int qty))
                    {
                        string query = "INSERT INTO EquipmentInventory (Category, SubCategory, ItemName, Quantity) VALUES (@c, @s, @n, @q)";
                        using (var insertCmd = new SqlCommand(query, conn))
                        {
                            insertCmd.Parameters.AddWithValue("@c", parts[0].Trim());
                            insertCmd.Parameters.AddWithValue("@s", parts[1].Trim());
                            insertCmd.Parameters.AddWithValue("@n", parts[2].Trim());
                            insertCmd.Parameters.AddWithValue("@q", qty);
                            insertCmd.ExecuteNonQuery();
                        }
                    }
                }
            }
            else
            {
                string query = "INSERT INTO EquipmentInventory (Category, SubCategory, ItemName, Quantity) VALUES ('Skies and Poles', 'Beginner', 'Sample Ski Item', 10)";
                ExecuteNonQuery(conn, query);
            }
        }

        private static void MigrateLegacyOrders(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COUNT(*) FROM Orders", conn))
            {
                if ((int)cmd.ExecuteScalar() > 0) return;
            }

            string filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "orders.txt");
            if (!File.Exists(filePath)) return;

            string content = File.ReadAllText(filePath);
            if (string.IsNullOrWhiteSpace(content)) return;

            string[] blocks = content.Split(new[] { "========================================" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string block in blocks)
            {
                if (!block.Contains("Client:") && !block.Contains("Клієнт:")) continue;

                DateTime createdAt = DateTime.TryParse(ReadLegacyValue(block, "Date:", "Дата:"), out DateTime dt) ? dt : DateTime.Now;
                string client = ReadLegacyValue(block, "Client:", "Клієнт:");
                string phone = ReadLegacyValue(block, "Phone:", "Телефон:");
                string email = ReadLegacyValue(block, "Email:", "Email:");
                string hasEq = ReadLegacyValue(block, "Own equipment:", "Власне спорядження:");
                string weight = ReadLegacyValue(block, "Weight:", "Вага:");
                string height = ReadLegacyValue(block, "Height:", "Зріст:");
                string shoe = ReadLegacyValue(block, "Shoe size:", "Розмір взуття:");
                string level = ReadLegacyValue(block, "Skill level:", "Рівень:");
                string skis = ReadLegacyValue(block, "Skis:", "Лижі:");
                string boots = ReadLegacyValue(block, "Boots:", "Черевики:");
                string poles = ReadLegacyValue(block, "Poles:", "Палиці:");
                int days = int.TryParse(ReadLegacyValue(block, "Ski pass days:", "Днів абонемента:"), out int d) ? d : 1;
                string room = ReadLegacyValue(block, "Hotel room:", "Номер у готелі:");
                string brStr = ReadLegacyValue(block, "Breakfast:", "Сніданок:");
                bool breakfast = (brStr == "Yes" || brStr == "Так" || brStr == "True");
                string saunaStr = ReadLegacyValue(block, "Sauna:", "Сауна:");
                bool sauna = (saunaStr == "Yes" || saunaStr == "Так" || saunaStr == "True");
                string costStr = ReadLegacyValue(block, "Cost:", "Вартість:").Replace(" UAH", "").Replace(" грн", "").Trim();
                decimal price = decimal.TryParse(costStr, out decimal p) ? p : 0;
                string status = ReadLegacyValue(block, "Status:", "Статус:");
                if (string.IsNullOrWhiteSpace(status)) status = "Booked";

                string query = @"INSERT INTO Orders 
                    (CreatedAt, ClientName, Phone, PhoneHash, Email, HasEquipment, Weight, Height, ShoeSize, SkillLevel, Skis, Boots, Poles, SkiPassDays, HotelRoom, Breakfast, Sauna, TotalPrice, Status) 
                    VALUES (@CreatedAt, @ClientName, @Phone, @PhoneHash, @Email, @HasEquipment, @Weight, @Height, @ShoeSize, @SkillLevel, @Skis, @Boots, @Poles, @SkiPassDays, @HotelRoom, @Breakfast, @Sauna, @TotalPrice, @Status)";

                using (var insertCmd = new SqlCommand(query, conn))
                {
                    insertCmd.Parameters.AddWithValue("@CreatedAt", createdAt);
                    insertCmd.Parameters.AddWithValue("@ClientName", SecurityHelper.Encrypt(client));
                    insertCmd.Parameters.AddWithValue("@Phone", SecurityHelper.Encrypt(phone));
                    insertCmd.Parameters.AddWithValue("@PhoneHash", SecurityHelper.ComputePhoneHash(phone));
                    insertCmd.Parameters.AddWithValue("@Email", SecurityHelper.Encrypt(email));
                    insertCmd.Parameters.AddWithValue("@HasEquipment", hasEq);
                    insertCmd.Parameters.AddWithValue("@Weight", weight);
                    insertCmd.Parameters.AddWithValue("@Height", height);
                    insertCmd.Parameters.AddWithValue("@ShoeSize", shoe);
                    insertCmd.Parameters.AddWithValue("@SkillLevel", level);
                    insertCmd.Parameters.AddWithValue("@Skis", skis);
                    insertCmd.Parameters.AddWithValue("@Boots", boots);
                    insertCmd.Parameters.AddWithValue("@Poles", poles);
                    insertCmd.Parameters.AddWithValue("@SkiPassDays", days);
                    insertCmd.Parameters.AddWithValue("@HotelRoom", room);
                    insertCmd.Parameters.AddWithValue("@Breakfast", breakfast);
                    insertCmd.Parameters.AddWithValue("@Sauna", sauna);
                    insertCmd.Parameters.AddWithValue("@TotalPrice", price);
                    insertCmd.Parameters.AddWithValue("@Status", status);
                    insertCmd.ExecuteNonQuery();
                }
            }
        }

        private static void MigrateLegacyReviews(SqlConnection conn)
        {
            using (var cmd = new SqlCommand("SELECT COUNT(*) FROM Reviews", conn))
            {
                if ((int)cmd.ExecuteScalar() > 0) return;
            }

            string filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "reviews.txt");
            if (!File.Exists(filePath)) return;

            string content = File.ReadAllText(filePath, System.Text.Encoding.UTF8);
            if (content.Contains("\uFFFD"))
            {
                content = File.ReadAllText(filePath, System.Text.Encoding.GetEncoding(1251));
            }
            if (string.IsNullOrWhiteSpace(content)) return;

            string[] blocks = content.Split(new[] { "========================================" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string block in blocks)
            {
                if (!block.Contains("Client:") && !block.Contains("Клієнт:")) continue;

                DateTime createdAt = DateTime.TryParse(ReadLegacyValue(block, "Date:", "Дата:"), out DateTime dt) ? dt : DateTime.Now;
                string client = ReadLegacyValue(block, "Client:", "Клієнт:");
                string ratingStr = ReadLegacyValue(block, "Rating:", "Оцінка:");
                if (ratingStr.Contains("/")) ratingStr = ratingStr.Split('/')[0].Trim();
                int rating = int.TryParse(ratingStr, out int r) ? r : 5;
                string comment = ReadLegacyValue(block, "Comment:", "Коментар:");

                string query = "INSERT INTO Reviews (CreatedAt, ClientName, Rating, Comment) VALUES (@CreatedAt, @ClientName, @Rating, @Comment)";
                using (var insertCmd = new SqlCommand(query, conn))
                {
                    insertCmd.Parameters.AddWithValue("@CreatedAt", createdAt);
                    insertCmd.Parameters.AddWithValue("@ClientName", SecurityHelper.Encrypt(client));
                    insertCmd.Parameters.AddWithValue("@Rating", rating);
                    insertCmd.Parameters.AddWithValue("@Comment", SecurityHelper.Encrypt(comment));
                    insertCmd.ExecuteNonQuery();
                }
            }
        }

        private static void EncryptExistingPlaintextData(SqlConnection conn)
        {
            using (var tx = conn.BeginTransaction())
            {
                var ordersToEncrypt = new List<Tuple<int, string, string, string, string>>();
                using (var cmd = new SqlCommand("SELECT Id, ClientName, Phone, Email, PhoneHash FROM Orders", conn, tx))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        int id = Convert.ToInt32(reader["Id"]);
                        string name = reader["ClientName"]?.ToString() ?? "";
                        string phone = reader["Phone"]?.ToString() ?? "";
                        string email = reader["Email"]?.ToString() ?? "";
                        string phoneHash = reader["PhoneHash"]?.ToString() ?? "";

                        bool needsUpdate = (!string.IsNullOrEmpty(name) && !name.StartsWith("ENC:", StringComparison.Ordinal))
                            || (!string.IsNullOrEmpty(phone) && !phone.StartsWith("ENC:", StringComparison.Ordinal))
                            || (!string.IsNullOrEmpty(email) && !email.StartsWith("ENC:", StringComparison.Ordinal))
                            || (!string.IsNullOrEmpty(phone) && string.IsNullOrEmpty(phoneHash));

                        if (needsUpdate)
                        {
                            ordersToEncrypt.Add(Tuple.Create(id, name, phone, email, phoneHash));
                        }
                    }
                }

                foreach (var item in ordersToEncrypt)
                {
                    string plainPhone = SecurityHelper.Decrypt(item.Item3);
                    string hash = string.IsNullOrEmpty(item.Item5) ? SecurityHelper.ComputePhoneHash(plainPhone) : item.Item5;
                    using (var upd = new SqlCommand("UPDATE Orders SET ClientName = @Name, Phone = @Phone, Email = @Email, PhoneHash = @PhoneHash WHERE Id = @Id", conn, tx))
                    {
                        upd.Parameters.AddWithValue("@Name", SecurityHelper.Encrypt(item.Item2));
                        upd.Parameters.AddWithValue("@Phone", SecurityHelper.Encrypt(item.Item3));
                        upd.Parameters.AddWithValue("@Email", SecurityHelper.Encrypt(item.Item4));
                        upd.Parameters.AddWithValue("@PhoneHash", hash);
                        upd.Parameters.AddWithValue("@Id", item.Item1);
                        upd.ExecuteNonQuery();
                    }
                }

                var accountsToEncrypt = new List<Tuple<int, string, string, string, string, string>>();
                using (var cmd = new SqlCommand("SELECT Id, Username, FullName, Phone, Email, PhoneHash FROM BotAccounts", conn, tx))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        int id = Convert.ToInt32(reader["Id"]);
                        string username = reader["Username"]?.ToString() ?? "";
                        string fullName = reader["FullName"]?.ToString() ?? "";
                        string phone = reader["Phone"]?.ToString() ?? "";
                        string email = reader["Email"]?.ToString() ?? "";
                        string phoneHash = reader["PhoneHash"]?.ToString() ?? "";

                        bool needsUpdate = (!string.IsNullOrEmpty(fullName) && !fullName.StartsWith("ENC:", StringComparison.Ordinal))
                            || (!string.IsNullOrEmpty(phone) && !phone.StartsWith("ENC:", StringComparison.Ordinal))
                            || (!string.IsNullOrEmpty(email) && !email.StartsWith("ENC:", StringComparison.Ordinal))
                            || (!string.IsNullOrEmpty(phone) && string.IsNullOrEmpty(phoneHash));

                        if (needsUpdate)
                        {
                            accountsToEncrypt.Add(Tuple.Create(id, username, fullName, phone, email, phoneHash));
                        }
                    }
                }

                foreach (var item in accountsToEncrypt)
                {
                    string plainPhone = SecurityHelper.Decrypt(item.Item4);
                    string hash = string.IsNullOrEmpty(item.Item6) ? SecurityHelper.ComputePhoneHash(plainPhone) : item.Item6;
                    string safeUsername = string.IsNullOrEmpty(hash) ? item.Item2 : hash;

                    using (var upd = new SqlCommand("UPDATE BotAccounts SET Username = @User, FullName = @Name, Phone = @Phone, Email = @Email, PhoneHash = @PhoneHash WHERE Id = @Id", conn, tx))
                    {
                        upd.Parameters.AddWithValue("@User", safeUsername);
                        upd.Parameters.AddWithValue("@Name", SecurityHelper.Encrypt(item.Item3));
                        upd.Parameters.AddWithValue("@Phone", SecurityHelper.Encrypt(item.Item4));
                        upd.Parameters.AddWithValue("@Email", SecurityHelper.Encrypt(item.Item5));
                        upd.Parameters.AddWithValue("@PhoneHash", hash);
                        upd.Parameters.AddWithValue("@Id", item.Item1);
                        upd.ExecuteNonQuery();
                    }
                }

                var reviewsToEncrypt = new List<Tuple<int, string, string>>();
                using (var cmd = new SqlCommand("SELECT Id, ClientName, Comment FROM Reviews", conn, tx))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        int id = Convert.ToInt32(reader["Id"]);
                        string name = reader["ClientName"]?.ToString() ?? "";
                        string comment = reader["Comment"]?.ToString() ?? "";

                        if ((!string.IsNullOrEmpty(name) && !name.StartsWith("ENC:", StringComparison.Ordinal))
                            || (!string.IsNullOrEmpty(comment) && !comment.StartsWith("ENC:", StringComparison.Ordinal)))
                        {
                            reviewsToEncrypt.Add(Tuple.Create(id, name, comment));
                        }
                    }
                }

                foreach (var item in reviewsToEncrypt)
                {
                    using (var upd = new SqlCommand("UPDATE Reviews SET ClientName = @Name, Comment = @Comment WHERE Id = @Id", conn, tx))
                    {
                        upd.Parameters.AddWithValue("@Name", SecurityHelper.Encrypt(item.Item2));
                        upd.Parameters.AddWithValue("@Comment", SecurityHelper.Encrypt(item.Item3));
                        upd.Parameters.AddWithValue("@Id", item.Item1);
                        upd.ExecuteNonQuery();
                    }
                }

                var msgsToEncrypt = new List<Tuple<int, string>>();
                using (var cmd = new SqlCommand("SELECT Id, MessageText FROM BotChatMessages", conn, tx))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        int id = Convert.ToInt32(reader["Id"]);
                        string msg = reader["MessageText"]?.ToString() ?? "";
                        if (!string.IsNullOrEmpty(msg) && !msg.StartsWith("ENC:", StringComparison.Ordinal))
                        {
                            msgsToEncrypt.Add(Tuple.Create(id, msg));
                        }
                    }
                }

                foreach (var item in msgsToEncrypt)
                {
                    using (var upd = new SqlCommand("UPDATE BotChatMessages SET MessageText = @Msg WHERE Id = @Id", conn, tx))
                    {
                        upd.Parameters.AddWithValue("@Msg", SecurityHelper.Encrypt(item.Item2));
                        upd.Parameters.AddWithValue("@Id", item.Item1);
                        upd.ExecuteNonQuery();
                    }
                }

                tx.Commit();
            }
        }

        private static string ReadLegacyValue(string block, params string[] labels)
        {
            string[] lines = block.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            foreach (string line in lines)
            {
                string trimmed = line.Trim();
                foreach (string label in labels)
                {
                    if (trimmed.StartsWith(label, StringComparison.OrdinalIgnoreCase))
                        return trimmed.Substring(label.Length).Trim();
                }
            }
            return "";
        }
    }
}