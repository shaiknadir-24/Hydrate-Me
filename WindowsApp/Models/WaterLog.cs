using System;

namespace HydrateMe.Desktop.Models
{
    public class WaterLog
    {
        public int Id { get; set; }
        public string Date { get; set; }        // e.g., "2026-09-30"
        public string Time { get; set; }        // e.g., "08:20 AM"
        public int AmountMl { get; set; }       // e.g., 250
        public string Source { get; set; }      // e.g., "Manual", "Chrome Extension", "Windows Tray"
        public string ReminderId { get; set; }  // Link to specific notification trigger
    }
}
