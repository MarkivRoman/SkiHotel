using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using SkiHotel.Models;

namespace SkiHotel.Services
{
    public static class OrderService
    {
        public const int MaxCapacity = 20;
        public const int GuaranteedCheckInHour = 14;
        public const int CheckOutHour = 12;

        public static bool IsActiveBooking(Order o)
        {
            if (o == null) return false;
            if (o.ActualCheckOutAt.HasValue || o.Status == "CheckedOut") return false;
            return o.Status == "Booked" || o.Status == "Partially Paid" || o.Status == "Заброньовано" || string.IsNullOrEmpty(o.Status);
        }

        public static DateTime GetEffectiveCheckInDate(Order o)
        {
            if (o == null) return DateTime.Today;
            return (o.CheckInDate ?? o.CreatedAt).Date;
        }

        public static DateTime GetEffectiveCheckOutDate(Order o)
        {
            if (o == null) return DateTime.Today.AddDays(1);
            if (o.CheckOutDate.HasValue) return o.CheckOutDate.Value;
            return GetEffectiveCheckInDate(o).AddDays(Math.Max(1, o.SkiPassDays)).AddHours(CheckOutHour);
        }

        public static int GetOccupiedSpotsForDate(DateTime date, int? excludeOrderId = null)
        {
            DateTime target = date.Date;
            var orders = GetAllOrders();
            int count = 0;

            foreach (var o in orders)
            {
                if (excludeOrderId.HasValue && o.Id == excludeOrderId.Value) continue;
                if (!IsActiveBooking(o)) continue;

                DateTime start = GetEffectiveCheckInDate(o);
                int days = Math.Max(1, o.SkiPassDays);
                DateTime endExclusive = start.AddDays(days);

                if (target >= start && target < endExclusive)
                {
                    count++;
                }
            }

            return count;
        }

        public static int GetMaxOccupiedSpotsForRange(DateTime checkInDate, int days, int? excludeOrderId = null)
        {
            DateTime start = checkInDate.Date;
            int totalDays = Math.Max(1, days);
            var orders = GetAllOrders();
            int maxOccupied = 0;

            for (int i = 0; i < totalDays; i++)
            {
                DateTime day = start.AddDays(i);
                int dayCount = 0;

                foreach (var o in orders)
                {
                    if (excludeOrderId.HasValue && o.Id == excludeOrderId.Value) continue;
                    if (!IsActiveBooking(o)) continue;

                    DateTime oStart = GetEffectiveCheckInDate(o);
                    int oDays = Math.Max(1, o.SkiPassDays);
                    DateTime oEndExclusive = oStart.AddDays(oDays);

                    if (day >= oStart && day < oEndExclusive)
                    {
                        dayCount++;
                    }
                }

                if (dayCount > maxOccupied)
                {
                    maxOccupied = dayCount;
                }
            }

            return maxOccupied;
        }

        public static int GetFreeSpotsForRange(DateTime checkInDate, int days, int? excludeOrderId = null)
        {
            return Math.Max(0, MaxCapacity - GetMaxOccupiedSpotsForRange(checkInDate, days, excludeOrderId));
        }

        public static DateTime? FindNearestAvailableDate(DateTime startFromDate, int days)
        {
            DateTime maxDate = DateTime.Today.AddYears(1);
            DateTime cursor = startFromDate.Date < DateTime.Today ? DateTime.Today : startFromDate.Date;
            int totalDays = Math.Max(1, days);
            var orders = GetAllOrders();

            while (cursor <= maxDate)
            {
                int maxOccupied = 0;
                for (int i = 0; i < totalDays; i++)
                {
                    DateTime day = cursor.AddDays(i);
                    int dayCount = 0;

                    foreach (var o in orders)
                    {
                        if (!IsActiveBooking(o)) continue;
                        DateTime oStart = GetEffectiveCheckInDate(o);
                        int oDays = Math.Max(1, o.SkiPassDays);
                        if (day >= oStart && day < oStart.AddDays(oDays))
                        {
                            dayCount++;
                        }
                    }

                    if (dayCount > maxOccupied) maxOccupied = dayCount;
                }

                if (maxOccupied < MaxCapacity)
                {
                    return cursor;
                }

                cursor = cursor.AddDays(1);
            }

            return null;
        }

        private static Order MapOrder(SqlDataReader reader)
        {
            int botChatIdOrdinal = reader.GetOrdinal("BotChatId");
            int checkInOrdinal = reader.GetOrdinal("CheckInDate");
            int checkOutOrdinal = reader.GetOrdinal("CheckOutDate");
            int checkInTimeOrdinal = reader.GetOrdinal("GuaranteedCheckInTime");
            int prepaymentOrdinal = reader.GetOrdinal("PrepaymentAmount");
            int isAdvanceOrdinal = reader.GetOrdinal("IsAdvanceBooking");
            int actualInOrdinal = reader.GetOrdinal("ActualCheckInAt");
            int actualOutOrdinal = reader.GetOrdinal("ActualCheckOutAt");

            DateTime createdAt = Convert.ToDateTime(reader["CreatedAt"]);
            DateTime? checkInDate = reader.IsDBNull(checkInOrdinal)
                ? (DateTime?)null
                : Convert.ToDateTime(reader["CheckInDate"]);
            DateTime? checkOutDate = reader.IsDBNull(checkOutOrdinal)
                ? (DateTime?)null
                : Convert.ToDateTime(reader["CheckOutDate"]);
            string checkInTime = reader.IsDBNull(checkInTimeOrdinal) || string.IsNullOrWhiteSpace(reader["GuaranteedCheckInTime"]?.ToString())
                ? $"{GuaranteedCheckInHour:00}:00"
                : reader["GuaranteedCheckInTime"].ToString();
            DateTime? actualIn = reader.IsDBNull(actualInOrdinal) ? (DateTime?)null : Convert.ToDateTime(reader["ActualCheckInAt"]);
            DateTime? actualOut = reader.IsDBNull(actualOutOrdinal) ? (DateTime?)null : Convert.ToDateTime(reader["ActualCheckOutAt"]);

            decimal paidOnline = reader["PaidOnline"] != DBNull.Value ? Convert.ToDecimal(reader["PaidOnline"]) : 0m;
            decimal paidCash = reader["PaidCash"] != DBNull.Value ? Convert.ToDecimal(reader["PaidCash"]) : 0m;
            string paymentMethod = reader["PaymentMethod"]?.ToString() ?? "Unpaid";

            return new Order
            {
                Id = Convert.ToInt32(reader["Id"]),
                CreatedAt = createdAt,
                ClientName = SecurityHelper.Decrypt(reader["ClientName"]?.ToString() ?? ""),
                Phone = SecurityHelper.Decrypt(reader["Phone"]?.ToString() ?? ""),
                Email = SecurityHelper.Decrypt(reader["Email"]?.ToString() ?? ""),
                HasEquipment = reader["HasEquipment"]?.ToString() ?? "No",
                Weight = reader["Weight"]?.ToString() ?? "",
                Height = reader["Height"]?.ToString() ?? "",
                ShoeSize = reader["ShoeSize"]?.ToString() ?? "",
                SkillLevel = reader["SkillLevel"]?.ToString() ?? "",
                Skis = reader["Skis"]?.ToString() ?? "",
                Boots = reader["Boots"]?.ToString() ?? "",
                Poles = reader["Poles"]?.ToString() ?? "",
                SkiPassDays = reader["SkiPassDays"] != DBNull.Value ? Convert.ToInt32(reader["SkiPassDays"]) : 1,
                HotelRoom = reader["HotelRoom"]?.ToString() ?? "No",
                Breakfast = reader["Breakfast"] != DBNull.Value && Convert.ToBoolean(reader["Breakfast"]),
                Sauna = reader["Sauna"] != DBNull.Value && Convert.ToBoolean(reader["Sauna"]),
                TotalPrice = reader["TotalPrice"] != DBNull.Value ? Convert.ToDecimal(reader["TotalPrice"]) : 0m,
                Status = reader["Status"]?.ToString() ?? "Booked",
                BotChatId = reader.IsDBNull(botChatIdOrdinal) ? (long?)null : Convert.ToInt64(reader["BotChatId"]),
                CheckInDate = checkInDate,
                CheckOutDate = checkOutDate,
                GuaranteedCheckInTime = checkInTime,
                PrepaymentAmount = reader.IsDBNull(prepaymentOrdinal) ? 0m : Convert.ToDecimal(reader["PrepaymentAmount"]),
                IsAdvanceBooking = !reader.IsDBNull(isAdvanceOrdinal) && Convert.ToBoolean(reader["IsAdvanceBooking"]),
                ActualCheckInAt = actualIn,
                ActualCheckOutAt = actualOut,
                PaidOnline = paidOnline,
                PaidCash = paidCash,
                PaymentMethod = paymentMethod
            };
        }

        public static List<Order> GetAllOrders()
        {
            List<Order> orders = new List<Order>();

            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "SELECT * FROM Orders ORDER BY Id ASC";
                using (var cmd = new SqlCommand(query, conn))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        orders.Add(MapOrder(reader));
                    }
                }
            }

            return orders;
        }

        public static Order GetOrderById(int orderId)
        {
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "SELECT * FROM Orders WHERE Id = @Id";
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Id", orderId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read()) return null;
                        return MapOrder(reader);
                    }
                }
            }
        }

        public static void SaveOrder(Order order)
        {
            order.CreatedAt = DateTime.Now;
            DateTime checkInDay = (order.CheckInDate ?? DateTime.Today).Date;
            int days = Math.Max(1, order.SkiPassDays);
            order.CheckInDate = checkInDay.AddHours(GuaranteedCheckInHour);
            order.CheckOutDate = checkInDay.AddDays(days).AddHours(CheckOutHour);
            order.GuaranteedCheckInTime = $"{GuaranteedCheckInHour:00}:00";

            if (string.IsNullOrWhiteSpace(order.Status))
            {
                order.Status = "Booked";
            }

            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = @"
    INSERT INTO Orders 
    (CreatedAt, ClientName, Phone, PhoneHash, Email, HasEquipment, Weight, Height, ShoeSize, SkillLevel, Skis, Boots, Poles, SkiPassDays, HotelRoom, Breakfast, Sauna, TotalPrice, Status, BotChatId, CheckInDate, CheckOutDate, GuaranteedCheckInTime, PrepaymentAmount, IsAdvanceBooking, PaidOnline, PaidCash, PaymentMethod) 
    VALUES 
    (@CreatedAt, @ClientName, @Phone, @PhoneHash, @Email, @HasEquipment, @Weight, @Height, @ShoeSize, @SkillLevel, @Skis, @Boots, @Poles, @SkiPassDays, @HotelRoom, @Breakfast, @Sauna, @TotalPrice, @Status, @BotChatId, @CheckInDate, @CheckOutDate, @GuaranteedCheckInTime, @PrepaymentAmount, @IsAdvanceBooking, @PaidOnline, @PaidCash, @PaymentMethod);
    SELECT SCOPE_IDENTITY();";

                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@CreatedAt", order.CreatedAt);
                    cmd.Parameters.AddWithValue("@ClientName", SecurityHelper.Encrypt(order.ClientName ?? ""));
                    cmd.Parameters.AddWithValue("@Phone", SecurityHelper.Encrypt(order.Phone ?? ""));
                    cmd.Parameters.AddWithValue("@PhoneHash", SecurityHelper.ComputePhoneHash(order.Phone));
                    cmd.Parameters.AddWithValue("@Email", SecurityHelper.Encrypt(order.Email ?? ""));
                    cmd.Parameters.AddWithValue("@HasEquipment", order.HasEquipment ?? "No");
                    cmd.Parameters.AddWithValue("@Weight", order.Weight ?? "");
                    cmd.Parameters.AddWithValue("@Height", order.Height ?? "");
                    cmd.Parameters.AddWithValue("@ShoeSize", order.ShoeSize ?? "");
                    cmd.Parameters.AddWithValue("@SkillLevel", order.SkillLevel ?? "");
                    cmd.Parameters.AddWithValue("@Skis", order.Skis ?? "");
                    cmd.Parameters.AddWithValue("@Boots", order.Boots ?? "");
                    cmd.Parameters.AddWithValue("@Poles", order.Poles ?? "");
                    cmd.Parameters.AddWithValue("@SkiPassDays", order.SkiPassDays);
                    cmd.Parameters.AddWithValue("@HotelRoom", order.HotelRoom ?? "No");
                    cmd.Parameters.AddWithValue("@Breakfast", order.Breakfast);
                    cmd.Parameters.AddWithValue("@Sauna", order.Sauna);
                    cmd.Parameters.AddWithValue("@TotalPrice", order.TotalPrice);
                    cmd.Parameters.AddWithValue("@Status", order.Status);
                    cmd.Parameters.AddWithValue("@BotChatId", (object)order.BotChatId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@CheckInDate", (object)order.CheckInDate ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@CheckOutDate", (object)order.CheckOutDate ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@GuaranteedCheckInTime", order.GuaranteedCheckInTime);
                    cmd.Parameters.AddWithValue("@PrepaymentAmount", order.PrepaymentAmount);
                    cmd.Parameters.AddWithValue("@IsAdvanceBooking", order.IsAdvanceBooking);
                    cmd.Parameters.AddWithValue("@PaidOnline", order.PaidOnline);
                    cmd.Parameters.AddWithValue("@PaidCash", order.PaidCash);
                    cmd.Parameters.AddWithValue("@PaymentMethod", order.PaymentMethod ?? "Unpaid");

                    object newId = cmd.ExecuteScalar();
                    if (newId != null)
                    {
                        order.Id = Convert.ToInt32(newId);
                    }
                }
            }
        }

        public static void UpdateOrderStatus(int orderId, string newStatus)
        {
            Order existing = GetOrderById(orderId);

            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "UPDATE Orders SET Status = @Status WHERE Id = @Id";
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Status", newStatus);
                    cmd.Parameters.AddWithValue("@Id", orderId);
                    cmd.ExecuteNonQuery();
                }
            }

            if (existing != null && newStatus == "Booked" && existing.BotChatId.HasValue)
            {
                existing.Status = newStatus;
                _ = TelegramBotHandler.SendOrderConfirmedNotificationAsync(existing);
            }
        }

        public static void SetActualCheckIn(int orderId, DateTime actualCheckInAt)
        {
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "UPDATE Orders SET ActualCheckInAt = @ActualCheckInAt WHERE Id = @Id";
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@ActualCheckInAt", actualCheckInAt);
                    cmd.Parameters.AddWithValue("@Id", orderId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public static void SetActualCheckOut(int orderId, DateTime actualCheckOutAt)
        {
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "UPDATE Orders SET ActualCheckOutAt = @ActualCheckOutAt, Status = 'CheckedOut' WHERE Id = @Id";
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@ActualCheckOutAt", actualCheckOutAt);
                    cmd.Parameters.AddWithValue("@Id", orderId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public static void UpdateActualStayTimes(int orderId, DateTime? actualCheckInAt, DateTime? actualCheckOutAt)
        {
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = actualCheckOutAt.HasValue
                    ? "UPDATE Orders SET ActualCheckInAt = @InAt, ActualCheckOutAt = @OutAt, Status = 'CheckedOut' WHERE Id = @Id"
                    : "UPDATE Orders SET ActualCheckInAt = @InAt, ActualCheckOutAt = NULL, Status = CASE WHEN Status = 'CheckedOut' THEN 'Booked' ELSE Status END WHERE Id = @Id";

                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@InAt", (object)actualCheckInAt ?? DBNull.Value);
                    if (actualCheckOutAt.HasValue)
                        cmd.Parameters.AddWithValue("@OutAt", actualCheckOutAt.Value);
                    cmd.Parameters.AddWithValue("@Id", orderId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public static void DeleteOrder(int orderId)
        {
            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "DELETE FROM Orders WHERE Id = @Id";
                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Id", orderId);
                    cmd.ExecuteNonQuery();
                }
            }
        }
        public static void AddPayment(int orderId, decimal amount, bool isOnline)
        {
            if (amount <= 0) return;

            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string col = isOnline ? "PaidOnline" : "PaidCash";
                string query = $@"
                    UPDATE Orders
                    SET {col} = {col} + @Amount,
                        PaymentMethod = CASE 
                            WHEN (PaidOnline + {(isOnline ? "@Amount" : "0")}) > 0 AND (PaidCash + {(isOnline ? "0" : "@Amount")}) > 0 THEN 'Online + Cash'
                            WHEN (PaidOnline + {(isOnline ? "@Amount" : "0")}) > 0 THEN 'Online'
                            ELSE 'Cash'
                        END,
                        Status = CASE 
                            WHEN (PaidOnline + PaidCash + @Amount) >= TotalPrice AND Status IN ('Incoming', 'Waiting for Payment', 'Partially Paid') THEN 'Booked'
                            WHEN (PaidOnline + PaidCash + @Amount) > 0 AND (PaidOnline + PaidCash + @Amount) < TotalPrice THEN 'Partially Paid'
                            ELSE Status
                        END
                    WHERE Id = @Id;";

                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@Amount", amount);
                    cmd.Parameters.AddWithValue("@Id", orderId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public static (decimal totalOnline, decimal totalCash, decimal totalPending, int halfPaidCount, int fullPaidCount) GetFinancialStats()
        {
            var orders = GetAllOrders();
            decimal online = 0m;
            decimal cash = 0m;
            decimal pending = 0m;
            int halfPaid = 0;
            int fullPaid = 0;

            foreach (var o in orders)
            {
                online += o.PaidOnline;
                cash += o.PaidCash;
                pending += o.RemainingBalance;

                if (o.IsFullyPaid) fullPaid++;
                else if (o.IsHalfPaid) halfPaid++;
            }

            return (online, cash, pending, halfPaid, fullPaid);
        }
    }
}