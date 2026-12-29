using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using HydrateMe.Desktop.Models;

namespace HydrateMe.Desktop.Database
{
    public class HydrationRepository
    {
        private const string DbName = "HydrationHistory.db";

        public HydrationRepository()
        {
            InitializeDatabase();
        }

        private void InitializeDatabase()
        {
            using var connection = new SqliteConnection($"Data Source={DbName}");
            connection.Open();

            string createTableQuery = @"
                CREATE TABLE IF NOT EXISTS WaterLogs (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Date TEXT NOT NULL,
                    Time TEXT NOT NULL,
                    AmountMl INTEGER NOT NULL,
                    Source TEXT,
                    ReminderId TEXT
                )";

            using var command = new SqliteCommand(createTableQuery, connection);
            command.ExecuteNonQuery();
        }

        // Inserts a new water log and immediately saves it
        public void AddWaterLog(int amountMl, string source, string reminderId = null)
        {
            using var connection = new SqliteConnection($"Data Source={DbName}");
            connection.Open();

            string insertQuery = @"
                INSERT INTO WaterLogs (Date, Time, AmountMl, Source, ReminderId)
                VALUES (@Date, @Time, @AmountMl, @Source, @ReminderId)";

            using var command = new SqliteCommand(insertQuery, connection);
            // Example format: 2026-09-30
            command.Parameters.AddWithValue("@Date", DateTime.Now.ToString("yyyy-MM-dd"));
            // Example format: 08:20 AM
            command.Parameters.AddWithValue("@Time", DateTime.Now.ToString("hh:mm tt")); 
            command.Parameters.AddWithValue("@AmountMl", amountMl);
            command.Parameters.AddWithValue("@Source", source ?? "Manual");
            command.Parameters.AddWithValue("@ReminderId", string.IsNullOrEmpty(reminderId) ? DBNull.Value : reminderId);

            command.ExecuteNonQuery();
        }

        // Fetches today's logs to populate the UI history view instantly
        public List<WaterLog> GetLogsForToday()
        {
            var logs = new List<WaterLog>();
            using var connection = new SqliteConnection($"Data Source={DbName}");
            connection.Open();

            string selectQuery = "SELECT * FROM WaterLogs WHERE Date = @Date ORDER BY Id ASC";
            using var command = new SqliteCommand(selectQuery, connection);
            command.Parameters.AddWithValue("@Date", DateTime.Now.ToString("yyyy-MM-dd"));

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                logs.Add(new WaterLog
                {
                    Id = reader.GetInt32(0),
                    Date = reader.GetString(1),
                    Time = reader.GetString(2),
                    AmountMl = reader.GetInt32(3),
                    Source = reader.IsDBNull(4) ? null : reader.GetString(4),
                    ReminderId = reader.IsDBNull(5) ? null : reader.GetString(5)
                });
            }

            return logs;
        }
    }
}
