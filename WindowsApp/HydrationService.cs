using System;
using System.IO;
using Microsoft.Data.Sqlite;
using Windows.Storage;

namespace HydrateMe.Desktop
{
    public class HydrationService
    {
        private readonly string _dbPath;

        public HydrationService()
        {
            // Safely store the database in the Windows LocalAppData folder
            _dbPath = Path.Combine(AppEnvironment.LocalFolderPath, "HydrateMe.db");
            InitializeDatabase();
        }

        private void InitializeDatabase()
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                var command = connection.CreateCommand();
                // Create the table safely using parameterized architecture
                command.CommandText = @"
                    CREATE TABLE IF NOT EXISTS WaterIntake (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        Timestamp TEXT NOT NULL,
                        AmountMl INTEGER NOT NULL,
                        Source TEXT NOT NULL
                    )";
                command.ExecuteNonQuery();
            }
        }

        public void AddIntake(int amountMl, string source)
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = @"
                    INSERT INTO WaterIntake (Timestamp, AmountMl, Source) 
                    VALUES ($timestamp, $amount, $source)";

                // Safe parameterized SQL to prevent injection/errors
                command.Parameters.AddWithValue("$timestamp", DateTime.Now.ToString("O"));
                command.Parameters.AddWithValue("$amount", amountMl);
                command.Parameters.AddWithValue("$source", source);

                command.ExecuteNonQuery();
            }
        }

        public int GetTotalMlForToday()
        {
            using (var connection = new SqliteConnection($"Data Source={_dbPath}"))
            {
                connection.Open();
                var command = connection.CreateCommand();
                // Get all water drank today
                command.CommandText = @"
                    SELECT SUM(AmountMl) FROM WaterIntake 
                    WHERE date(Timestamp) = date('now', 'localtime')";

                var result = command.ExecuteScalar();
                return result != DBNull.Value ? Convert.ToInt32(result) : 0;
            }
        }
    }
}

