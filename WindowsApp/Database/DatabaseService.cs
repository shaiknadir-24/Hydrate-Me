using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;
using HydrateMe.Desktop.Models;

namespace HydrateMe.Desktop.Database
{
    /// <summary>
    /// Clean Data-Access Layer (DAL) for SQLite.
    /// Engineered to be easily swapped with an API/Cloud sync layer in the future.
    /// </summary>
    public class DatabaseService
    {
        private static readonly object _initLock = new();
        private static bool _schemaInitialized = false;

        public static DatabaseService Instance { get; } = new DatabaseService();

        public static event Action? IntakeChanged;
        public static event Action? NoteRemindersChanged;

        private readonly string DbString;

        public DatabaseService()
        {
            // Safely get the Windows Local AppData folder so SQLite has permission to write!
            string dbPath = Path.Combine(AppEnvironment.LocalFolderPath, "HydrateMe_Local.db");
            DbString = $"Data Source={dbPath};Default Timeout=3";

            EnsureSchemaInitialized();
        }

        private void EnsureSchemaInitialized()
        {
            if (_schemaInitialized) return;
            lock (_initLock)
            {
                if (_schemaInitialized) return;
                InitializeSchema();
                _schemaInitialized = true;
            }
        }

        private void InitializeSchema()
        {
            using var connection = new SqliteConnection(DbString);
            connection.Open();

            // WAL mode prevents reader/writer contention and improves laptop disk smoothness
            using (var pragmaCmd = new SqliteCommand("PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL;", connection))
            {
                pragmaCmd.ExecuteNonQuery();
            }

            string settingsTable = @"
                CREATE TABLE IF NOT EXISTS UserSettings (
                    Key TEXT PRIMARY KEY,
                    Value TEXT NOT NULL
                )";

            string intakeTable = @"
                CREATE TABLE IF NOT EXISTS WaterIntake (
                    Id TEXT PRIMARY KEY,
                    Timestamp INTEGER NOT NULL,
                    AmountMl INTEGER NOT NULL,
                    Source TEXT,
                    ReminderId TEXT
                )";

            string reminderTable = @"
                CREATE TABLE IF NOT EXISTS Reminder (
                    Id TEXT PRIMARY KEY,
                    Timestamp INTEGER NOT NULL,
                    Animation TEXT,
                    Status TEXT
                )";

            // New table for Note Reminders
            string noteReminderTable = @"
                CREATE TABLE IF NOT EXISTS NoteReminders (
                    Id TEXT PRIMARY KEY,
                    NoteText TEXT NOT NULL,
                    ScheduledAt TEXT NOT NULL,
                    Status TEXT NOT NULL DEFAULT 'Pending',
                    CreatedAt TEXT NOT NULL,
                    AcknowledgedAt TEXT
                )";

            using (var cmd = new SqliteCommand(settingsTable, connection)) cmd.ExecuteNonQuery();
            using (var cmd = new SqliteCommand(intakeTable, connection)) cmd.ExecuteNonQuery();
            using (var cmd = new SqliteCommand(reminderTable, connection)) cmd.ExecuteNonQuery();
            using (var cmd = new SqliteCommand(noteReminderTable, connection)) cmd.ExecuteNonQuery();
        }

        // =====================================================
        // Water Intake Methods (existing)
        // =====================================================

        public void SaveWaterIntake(WaterIntake intake)
        {
            using var connection = new SqliteConnection(DbString);
            connection.Open();

            string query = @"
                INSERT INTO WaterIntake (Id, Timestamp, AmountMl, Source, ReminderId)
                VALUES (@Id, @Timestamp, @AmountMl, @Source, @ReminderId)";

            using var cmd = new SqliteCommand(query, connection);
            cmd.Parameters.AddWithValue("@Id", intake.Id);
            cmd.Parameters.AddWithValue("@Timestamp", intake.Timestamp);
            cmd.Parameters.AddWithValue("@AmountMl", intake.AmountMl);
            cmd.Parameters.AddWithValue("@Source", intake.Source ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@ReminderId", intake.ReminderId ?? (object)DBNull.Value);

            cmd.ExecuteNonQuery();
            IntakeChanged?.Invoke();
        }

        public void SaveReminderEvent(Reminder reminder)
        {
            using var connection = new SqliteConnection(DbString);
            connection.Open();

            string query = @"
                INSERT INTO Reminder (Id, Timestamp, Animation, Status)
                VALUES (@Id, @Timestamp, @Animation, @Status)";

            using var cmd = new SqliteCommand(query, connection);
            cmd.Parameters.AddWithValue("@Id", reminder.Id);
            cmd.Parameters.AddWithValue("@Timestamp", reminder.Timestamp);
            cmd.Parameters.AddWithValue("@Animation", reminder.Animation);
            cmd.Parameters.AddWithValue("@Status", reminder.Status);

            cmd.ExecuteNonQuery();
        }

        public List<WaterIntake> GetIntakeForTimeRange(long startTimestamp, long endTimestamp)
        {
            var results = new List<WaterIntake>();
            using var connection = new SqliteConnection(DbString);
            connection.Open();

            string query = "SELECT * FROM WaterIntake WHERE Timestamp >= @Start AND Timestamp <= @End ORDER BY Timestamp ASC";
            using var cmd = new SqliteCommand(query, connection);
            cmd.Parameters.AddWithValue("@Start", startTimestamp);
            cmd.Parameters.AddWithValue("@End", endTimestamp);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                results.Add(new WaterIntake
                {
                    Id = reader.GetString(0),
                    Timestamp = reader.GetInt64(1),
                    AmountMl = reader.GetInt32(2),
                    Source = reader.IsDBNull(3) ? null : reader.GetString(3),
                    ReminderId = reader.IsDBNull(4) ? null : reader.GetString(4)
                });
            }

            return results;
        }

        public int GetTodayIntakeCount()
        {
            try
            {
                var now = DateTimeOffset.Now;
                var startOfDay = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, now.Offset).ToUnixTimeSeconds();
                var endOfDay = new DateTimeOffset(now.Year, now.Month, now.Day, 23, 59, 59, now.Offset).ToUnixTimeSeconds();
                return GetIntakeForTimeRange(startOfDay, endOfDay).Count;
            }
            catch
            {
                return 0;
            }
        }

        public void ClearAllData()
        {
            using var connection = new SqliteConnection(DbString);
            connection.Open();

            string wipeIntake = "DELETE FROM WaterIntake";
            string wipeReminder = "DELETE FROM Reminder";

            using (var cmd = new SqliteCommand(wipeIntake, connection)) cmd.ExecuteNonQuery();
            using (var cmd = new SqliteCommand(wipeReminder, connection)) cmd.ExecuteNonQuery();
            IntakeChanged?.Invoke();
        }

        // =====================================================
        // Note Reminder Methods (new)
        // =====================================================

        public void SaveNoteReminder(NoteReminder reminder)
        {
            using var connection = new SqliteConnection(DbString);
            connection.Open();

            string query = @"
                INSERT INTO NoteReminders (Id, NoteText, ScheduledAt, Status, CreatedAt, AcknowledgedAt)
                VALUES (@Id, @NoteText, @ScheduledAt, @Status, @CreatedAt, @AcknowledgedAt)";

            using var cmd = new SqliteCommand(query, connection);
            cmd.Parameters.AddWithValue("@Id", reminder.Id);
            cmd.Parameters.AddWithValue("@NoteText", reminder.NoteText);
            cmd.Parameters.AddWithValue("@ScheduledAt", reminder.ScheduledAt.ToString("o"));
            cmd.Parameters.AddWithValue("@Status", reminder.Status);
            cmd.Parameters.AddWithValue("@CreatedAt", reminder.CreatedAt.ToString("o"));
            cmd.Parameters.AddWithValue("@AcknowledgedAt",
                reminder.AcknowledgedAt.HasValue
                    ? reminder.AcknowledgedAt.Value.ToString("o")
                    : (object)DBNull.Value);

            cmd.ExecuteNonQuery();
            NoteRemindersChanged?.Invoke();
        }

        public NoteReminder? GetNoteReminderById(string id)
        {
            using var connection = new SqliteConnection(DbString);
            connection.Open();

            string query = "SELECT Id, NoteText, ScheduledAt, Status, CreatedAt, AcknowledgedAt FROM NoteReminders WHERE Id = @Id";
            using var cmd = new SqliteCommand(query, connection);
            cmd.Parameters.AddWithValue("@Id", id);

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                return ReadNoteReminder(reader);
            }
            return null;
        }

        /// <summary>
        /// Returns all pending note reminders, ordered by scheduled time ascending.
        /// </summary>
        public List<NoteReminder> GetPendingNoteReminders()
        {
            var results = new List<NoteReminder>();
            using var connection = new SqliteConnection(DbString);
            connection.Open();

            string query = "SELECT Id, NoteText, ScheduledAt, Status, CreatedAt, AcknowledgedAt FROM NoteReminders WHERE Status = 'Pending' ORDER BY ScheduledAt ASC";
            using var cmd = new SqliteCommand(query, connection);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                results.Add(ReadNoteReminder(reader));
            }
            return results;
        }

        /// <summary>
        /// Returns all pending reminders that are due (ScheduledAt &lt;= now).
        /// </summary>
        public List<NoteReminder> GetDueNoteReminders(DateTime now)
        {
            var results = new List<NoteReminder>();
            using var connection = new SqliteConnection(DbString);
            connection.Open();

            string query = "SELECT Id, NoteText, ScheduledAt, Status, CreatedAt, AcknowledgedAt FROM NoteReminders WHERE Status = 'Pending' AND ScheduledAt <= @Now ORDER BY ScheduledAt ASC";
            using var cmd = new SqliteCommand(query, connection);
            cmd.Parameters.AddWithValue("@Now", now.ToString("o"));

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                results.Add(ReadNoteReminder(reader));
            }
            return results;
        }

        public void UpdateNoteReminder(string id, string noteText, DateTime scheduledAt)
        {
            using var connection = new SqliteConnection(DbString);
            connection.Open();

            string query = @"
                UPDATE NoteReminders
                SET NoteText = @NoteText, ScheduledAt = @ScheduledAt, Status = 'Pending', AcknowledgedAt = NULL
                WHERE Id = @Id";

            using var cmd = new SqliteCommand(query, connection);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@NoteText", noteText);
            cmd.Parameters.AddWithValue("@ScheduledAt", scheduledAt.ToString("o"));

            cmd.ExecuteNonQuery();
            NoteRemindersChanged?.Invoke();
        }

        public void UpdateNoteReminderStatus(string id, string status, DateTime? acknowledgedAt)
        {
            using var connection = new SqliteConnection(DbString);
            connection.Open();

            string query = @"
                UPDATE NoteReminders
                SET Status = @Status, AcknowledgedAt = @AcknowledgedAt
                WHERE Id = @Id";

            using var cmd = new SqliteCommand(query, connection);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@Status", status);
            cmd.Parameters.AddWithValue("@AcknowledgedAt",
                acknowledgedAt.HasValue ? acknowledgedAt.Value.ToString("o") : (object)DBNull.Value);

            cmd.ExecuteNonQuery();
            NoteRemindersChanged?.Invoke();
        }

        public void DeleteNoteReminder(string id)
        {
            using var connection = new SqliteConnection(DbString);
            connection.Open();

            string query = "DELETE FROM NoteReminders WHERE Id = @Id";
            using var cmd = new SqliteCommand(query, connection);
            cmd.Parameters.AddWithValue("@Id", id);

            cmd.ExecuteNonQuery();
            NoteRemindersChanged?.Invoke();
        }

        private NoteReminder ReadNoteReminder(SqliteDataReader reader)
        {
            var reminder = new NoteReminder
            {
                Id = reader.GetString(0),
                NoteText = reader.GetString(1),
                Status = reader.GetString(3),
            };

            if (DateTime.TryParse(reader.GetString(2), out DateTime scheduled))
                reminder.ScheduledAt = scheduled;

            if (DateTime.TryParse(reader.GetString(4), out DateTime created))
                reminder.CreatedAt = created;

            if (!reader.IsDBNull(5) && DateTime.TryParse(reader.GetString(5), out DateTime acked))
                reminder.AcknowledgedAt = acked;

            return reminder;
        }
    }
}
