using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using SkiHotel.Models;

namespace SkiHotel.Services
{
    public static class ReviewService
    {
        public static event Action ReviewsChanged;

        public static void SaveReview(Review review)
        {
            review.CreatedAt = DateTime.Now;

            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = @"
                    INSERT INTO Reviews (CreatedAt, UpdatedAt, ClientName, Rating, Comment, BotAccountId, BotChatId, PhoneHash)
                    VALUES (@CreatedAt, @UpdatedAt, @ClientName, @Rating, @Comment, @BotAccountId, @BotChatId, @PhoneHash);
                    SELECT SCOPE_IDENTITY();";

                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@CreatedAt", review.CreatedAt);
                    cmd.Parameters.AddWithValue("@UpdatedAt", (object)review.UpdatedAt ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@ClientName", SecurityHelper.Encrypt(review.ClientName ?? ""));
                    cmd.Parameters.AddWithValue("@Rating", review.Rating);
                    cmd.Parameters.AddWithValue("@Comment", SecurityHelper.Encrypt(review.Comment ?? ""));
                    cmd.Parameters.AddWithValue("@BotAccountId", (object)review.BotAccountId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@BotChatId", (object)review.BotChatId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@PhoneHash", string.IsNullOrEmpty(review.PhoneHash) ? (object)DBNull.Value : review.PhoneHash);

                    object newId = cmd.ExecuteScalar();
                    if (newId != null)
                    {
                        review.Id = Convert.ToInt32(newId);
                    }
                }
            }

            ReviewsChanged?.Invoke();
        }

        public static Review GetReviewByBotUser(int? botAccountId, long? botChatId, string phoneHash)
        {
            string normalizedHash = phoneHash ?? "";
            if (!botAccountId.HasValue && !botChatId.HasValue && string.IsNullOrEmpty(normalizedHash))
                return null;

            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = @"
                    SELECT TOP 1 * FROM Reviews
                    WHERE (@PhoneHash <> '' AND PhoneHash = @PhoneHash)
                       OR (@BotAccountId IS NOT NULL AND BotAccountId = @BotAccountId)
                       OR (@BotChatId IS NOT NULL AND BotChatId = @BotChatId)
                    ORDER BY Id DESC";

                using (var cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@PhoneHash", normalizedHash);
                    cmd.Parameters.AddWithValue("@BotAccountId", (object)botAccountId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@BotChatId", (object)botChatId ?? DBNull.Value);

                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read()) return null;
                        return MapReview(reader);
                    }
                }
            }
        }

        public static Review SaveOrUpdateBotReview(
            int? botAccountId,
            long? botChatId,
            string phoneHash,
            string clientName,
            int rating,
            string comment,
            out bool isUpdated)
        {
            int safeRating = Math.Max(1, Math.Min(5, rating));
            string normalizedHash = phoneHash ?? "";
            string encryptedName = SecurityHelper.Encrypt(clientName ?? "");
            string encryptedComment = SecurityHelper.Encrypt(comment ?? "");
            DateTime now = DateTime.Now;

            int? existingId = null;
            DateTime existingCreatedAt = now;

            using (var conn = Database.GetConnection())
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    string findQuery = @"
                        SELECT TOP 1 Id, CreatedAt FROM Reviews WITH (UPDLOCK, HOLDLOCK)
                        WHERE (@PhoneHash <> '' AND PhoneHash = @PhoneHash)
                           OR (@BotAccountId IS NOT NULL AND BotAccountId = @BotAccountId)
                           OR (@BotChatId IS NOT NULL AND BotChatId = @BotChatId)
                        ORDER BY Id DESC";

                    using (var findCmd = new SqlCommand(findQuery, conn, tx))
                    {
                        findCmd.Parameters.AddWithValue("@PhoneHash", normalizedHash);
                        findCmd.Parameters.AddWithValue("@BotAccountId", (object)botAccountId ?? DBNull.Value);
                        findCmd.Parameters.AddWithValue("@BotChatId", (object)botChatId ?? DBNull.Value);

                        using (var reader = findCmd.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                existingId = Convert.ToInt32(reader["Id"]);
                                existingCreatedAt = Convert.ToDateTime(reader["CreatedAt"]);
                            }
                        }
                    }

                    Review saved;
                    if (existingId.HasValue)
                    {
                        isUpdated = true;
                        string updateQuery = @"
                            UPDATE Reviews
                            SET ClientName = @ClientName,
                                Rating = @Rating,
                                Comment = @Comment,
                                UpdatedAt = @UpdatedAt,
                                BotAccountId = COALESCE(@BotAccountId, BotAccountId),
                                BotChatId = COALESCE(@BotChatId, BotChatId),
                                PhoneHash = CASE WHEN @PhoneHash <> '' THEN @PhoneHash ELSE PhoneHash END
                            WHERE Id = @Id";

                        using (var updCmd = new SqlCommand(updateQuery, conn, tx))
                        {
                            updCmd.Parameters.AddWithValue("@ClientName", encryptedName);
                            updCmd.Parameters.AddWithValue("@Rating", safeRating);
                            updCmd.Parameters.AddWithValue("@Comment", encryptedComment);
                            updCmd.Parameters.AddWithValue("@UpdatedAt", now);
                            updCmd.Parameters.AddWithValue("@BotAccountId", (object)botAccountId ?? DBNull.Value);
                            updCmd.Parameters.AddWithValue("@BotChatId", (object)botChatId ?? DBNull.Value);
                            updCmd.Parameters.AddWithValue("@PhoneHash", normalizedHash);
                            updCmd.Parameters.AddWithValue("@Id", existingId.Value);
                            updCmd.ExecuteNonQuery();
                        }

                        saved = new Review
                        {
                            Id = existingId.Value,
                            CreatedAt = existingCreatedAt,
                            UpdatedAt = now,
                            ClientName = clientName ?? "",
                            Rating = safeRating,
                            Comment = comment ?? "",
                            BotAccountId = botAccountId,
                            BotChatId = botChatId,
                            PhoneHash = normalizedHash
                        };
                    }
                    else
                    {
                        isUpdated = false;
                        string insertQuery = @"
                            INSERT INTO Reviews (CreatedAt, UpdatedAt, ClientName, Rating, Comment, BotAccountId, BotChatId, PhoneHash)
                            VALUES (@CreatedAt, NULL, @ClientName, @Rating, @Comment, @BotAccountId, @BotChatId, @PhoneHash);
                            SELECT SCOPE_IDENTITY();";

                        int newId;
                        using (var insCmd = new SqlCommand(insertQuery, conn, tx))
                        {
                            insCmd.Parameters.AddWithValue("@CreatedAt", now);
                            insCmd.Parameters.AddWithValue("@ClientName", encryptedName);
                            insCmd.Parameters.AddWithValue("@Rating", safeRating);
                            insCmd.Parameters.AddWithValue("@Comment", encryptedComment);
                            insCmd.Parameters.AddWithValue("@BotAccountId", (object)botAccountId ?? DBNull.Value);
                            insCmd.Parameters.AddWithValue("@BotChatId", (object)botChatId ?? DBNull.Value);
                            insCmd.Parameters.AddWithValue("@PhoneHash", string.IsNullOrEmpty(normalizedHash) ? (object)DBNull.Value : normalizedHash);
                            newId = Convert.ToInt32(insCmd.ExecuteScalar());
                        }

                        saved = new Review
                        {
                            Id = newId,
                            CreatedAt = now,
                            UpdatedAt = null,
                            ClientName = clientName ?? "",
                            Rating = safeRating,
                            Comment = comment ?? "",
                            BotAccountId = botAccountId,
                            BotChatId = botChatId,
                            PhoneHash = normalizedHash
                        };
                    }

                    tx.Commit();
                    ReviewsChanged?.Invoke();
                    return saved;
                }
            }
        }

        public static List<Review> GetAllReviews()
        {
            List<Review> reviews = new List<Review>();

            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "SELECT * FROM Reviews ORDER BY Id ASC";
                using (var cmd = new SqlCommand(query, conn))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        reviews.Add(MapReview(reader));
                    }
                }
            }

            return reviews;
        }

        private static Review MapReview(SqlDataReader reader)
        {
            return new Review
            {
                Id = Convert.ToInt32(reader["Id"]),
                CreatedAt = Convert.ToDateTime(reader["CreatedAt"]),
                UpdatedAt = reader["UpdatedAt"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(reader["UpdatedAt"]),
                ClientName = SecurityHelper.Decrypt(reader["ClientName"]?.ToString() ?? ""),
                Rating = reader["Rating"] == DBNull.Value ? 5 : Convert.ToInt32(reader["Rating"]),
                Comment = SecurityHelper.Decrypt(reader["Comment"]?.ToString() ?? ""),
                BotAccountId = reader["BotAccountId"] == DBNull.Value ? (int?)null : Convert.ToInt32(reader["BotAccountId"]),
                BotChatId = reader["BotChatId"] == DBNull.Value ? (long?)null : Convert.ToInt64(reader["BotChatId"]),
                PhoneHash = reader["PhoneHash"]?.ToString() ?? ""
            };
        }
    }
}