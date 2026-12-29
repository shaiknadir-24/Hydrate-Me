using System;

namespace HydrateMe.Desktop.Models
{
    public class NoteReminder
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string NoteText { get; set; } = "";
        public DateTime ScheduledAt { get; set; }
        public string Status { get; set; } = "Pending"; // Pending, Acknowledged
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? AcknowledgedAt { get; set; }
    }
}
