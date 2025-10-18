using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Data.Sqlite;

namespace ForenSync_Console_App.Data
{
    public static class UserAuthenticator
    {
        private static string GetDbPath()
        {
            return RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? Path.Combine(AppContext.BaseDirectory, "forensync.db")
                : "/mnt/forensync/publish-windows/forensync.db";
        }

        public static bool ValidateUser(string userId, string password)
        {
            string dbPath = GetDbPath();

            using var connection = new SqliteConnection($"Data Source={dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = @"
                SELECT COUNT(*) FROM users_tbl
                WHERE user_id = $userId AND password = $password AND active = 1;";

            command.Parameters.AddWithValue("$userId", userId);
            command.Parameters.AddWithValue("$password", password);

            long count = (long)command.ExecuteScalar();
            return count == 1;
        }

        public static string AuthenticateAndStartSession(string userId, string password)
        {
            if (!ValidateUser(userId, password))
            {
                return null;
            }

            string sessionId = SessionLogger.StartSession(userId);
            return sessionId;
        }
    }
}