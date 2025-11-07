namespace DocLink.Models
{
    public class Notification
    {
        public int NotificationId { get; set; }
        public string? UserId { get; set; }
        public string? Message { get; set; }
        public string? Type { get; set; } // SMS, Email
        public DateTime? SentAt { get; set; }
        public string? Status { get; set; } // Queued, Sent, Failed

        // Navigation property
        public User? User { get; set; }
    }
}