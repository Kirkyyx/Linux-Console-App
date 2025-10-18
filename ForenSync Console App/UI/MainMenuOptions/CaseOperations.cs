using Microsoft.Data.Sqlite;
using Spectre.Console;
using System;
using System.Collections.Generic;
using System.IO;
using ForenSync_Console_App.UI.MainMenuOptions.Tools_SubMenu;

namespace ForenSync_Console_App.UI.MainMenuOptions
{
    public static class CaseOperations
    {
        private static string GetDbPath() => "/mnt/forensync/publish-windows/forensync.db";

        public static void Show(string caseFolderPath, string userId, bool isNewCase)
        {
            AnsiConsole.Clear();
            AsciiTitle.Render("ForenSync");

            if (isNewCase)
            {
                Console.WriteLine("🆕 Active Case\n");

                using var connection = new SqliteConnection($"Data Source={GetDbPath()}");
                connection.Open();

                string query = @"
                    SELECT 
                        c.case_id,
                        u.firstname || ' ' || u.lastname AS full_name,
                        u.role,
                        c.date
                    FROM case_logs c
                    JOIN users_tbl u ON c.user_id = u.user_id
                    WHERE c.case_id = @caseId
                    LIMIT 1";

                using var command = new SqliteCommand(query, connection);
                command.Parameters.AddWithValue("@caseId", Path.GetFileName(caseFolderPath));

                using var reader = command.ExecuteReader();
                if (reader.Read())
                {
                    string id = reader.GetString(0);
                    string user = reader.GetString(1);
                    string role = reader.GetString(2);
                    string rawDate = reader.GetString(3);

                    string formattedDate = DateTime.TryParse(rawDate, out var createdDate)
                        ? createdDate.ToString("MMM dd, yyyy")
                        : rawDate;

                    Console.WriteLine("📋 Case Summary:");
                    Console.WriteLine("───────────────────────────────────────────────────────────────────────────");
                    Console.WriteLine($"{id} | {user} ({role}) | Created: {formattedDate}");
                    Console.WriteLine("───────────────────────────────────────────────────────────────────────────\n");
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("⚠️ Case not found in database.");
                    Console.ResetColor();
                }
            }
            else
            {
                Console.WriteLine("📂 Welcome Back\n");
            }

            AnsiConsole.MarkupLine("[cyan]📂 Main Menu > Case Operations [/]");

            var choices = new List<string>
            {
                "📁 View Cases",
                "💽 View Mounted Drives",
                "🧲 Image/Clone Drive or Partition",
                "🔙 Back to Main Menu"
            };

            var selected = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[white]Select an operation:[/]")
                    .PageSize(4)
                    .AddChoices(choices));

            switch (selected)
            {
                case "📁 View Cases":
                    CaseOperations_SubMenu.CaseViewer.Show(caseFolderPath, userId, isNewCase);
                    Show(caseFolderPath, userId, isNewCase);
                    break;

                case "💽 View Mounted Drives":
                    DeviceInfo_SubMenu.ViewDiskLayout.Show();
                    Show(caseFolderPath, userId, isNewCase);
                    break;

                case "🧲 Image/Clone Drive or Partition":
                    DriveImager.Show(caseFolderPath, userId, isNewCase);
                    Show(caseFolderPath, userId, isNewCase);
                    break;

                case "🔙 Back to Main Menu":
                    MainMenu.Show(caseFolderPath, userId, isNewCase);
                    break;
            }
        }
    }
}