using System;

namespace SkiHotel.Models
{
    public class Review
    {
        public int Id { get; set; }
        public string ClientName { get; set; } = "";
        public int Rating { get; set; }
        public string Comment { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? BotAccountId { get; set; }
        public long? BotChatId { get; set; }
        public string PhoneHash { get; set; } = "";
    }
}