using Microsoft.Data.Sqlite;
using Spectre.Console;
using System;
using System.Collections.Generic;
using System.IO;

namespace ForenSync_Console_App.UI.MainMenuOptions
{
    public static class DeviceInfo
    {
        private static string GetDbPath() => "/mnt/forensync/publish-windows/forensync.db";

        public static void Show(string caseFolderPath, string userId, bool isNewCase)
        {
            AnsiConsole.Clear();
            AsciiTitle.Render("ForenSync");

            if (string.IsNullOrWhiteSpace(caseFolderPath))
            {
                AnsiConsole.MarkupLine("[red]❌ Invalid case path. Cannot proceed.[/]");
                return;
            }

            if (isNewCase)
            {
                Console.WriteLine("🆕 Starting New Case\n");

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

            AnsiConsole.MarkupLine("[cyan]📂 Main Menu > Device Info [/]");

            var choices = new List<string>
            {
                "🖥️ View system info",
                "💽 View Disk Layout",
                "🔙 Back to Main Menu"
            };

            var selected = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[white]Select an option:[/]")
                    .PageSize(3)
                    .AddChoices(choices));

            switch (selected)
            {
                case "🖥️ View system info":
                    AnsiConsole.MarkupLine("[yellow]→ Gathering system info...[/]");
                    Tools_SubMenu.ViewSystemInfo.Show(caseFolderPath, userId);
                    Show(caseFolderPath, userId, isNewCase);
                    break;

                case "💽 View Disk Layout":
                    DeviceInfo_SubMenu.ViewDiskLayout.Show();
                    Show(caseFolderPath, userId, isNewCase);
                    break;

                case "🔙 Back to Main Menu":
                    MainMenu.Show(caseFolderPath, userId, isNewCase);
                    break;

                default:
                    AnsiConsole.MarkupLine("[red]Invalid choice. Please try again.[/]");
                    Show(caseFolderPath, userId, isNewCase);
                    break;
            }
        }
    }
}