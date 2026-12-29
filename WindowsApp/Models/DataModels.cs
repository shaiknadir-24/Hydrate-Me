using System;

namespace HydrateMe.Desktop.Models
{
    public class UserSettings
    {
        public int DailyGoalMl { get; set; } = 2000;
        public int ReminderIntervalMinutes { get; set; } = 20;
        public int ReminderDurationSeconds { get; set; } = 120;
        public string ActiveStartTime { get; set; } = "08:00 AM";
        public string ActiveEndTime { get; set; } = "10:00 PM";
        public string SelectedAnimation { get; set; } = "WaterDrop";
        public bool SoundEnabled { get; set; } = true;
        public bool FullscreenPauseEnabled { get; set; } = true;
        public bool StartupEnabled { get; set; } = true;
        public string OverlayPosition { get; set; } = "BottomRight";
    }

    public class WaterIntake
    {
        // Using string UUIDs ensures absolute compatibility when you add Cloud Sync later!
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public long Timestamp { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public int AmountMl { get; set; }
        public string Source { get; set; }
        public string ReminderId { get; set; }
    }

    public class Reminder
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public long Timestamp { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        public string Animation { get; set; }
        public string Status { get; set; } // Examples: "DRUNK", "IGNORED", "SNOOZED"
    }
}
