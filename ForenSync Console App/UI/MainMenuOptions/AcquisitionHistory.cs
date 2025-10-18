using Microsoft.Data.Sqlite;
using Spectre.Console;
using System;
using System.Runtime.InteropServices;

namespace ForenSync_Console_App.UI.MainMenuOptions
{
    public static class AcquisitionHistory
    {
        private static string GetDbPath()
        {
            return RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? Path.Combine(AppContext.BaseDirectory, "forensync.db")
                : "/mnt/forensync/publish-windows/forensync.db";
        }

        public static void Show(string caseId, string userId, bool isNewCase)
        {
            AnsiConsole.Clear();
            AsciiTitle.Render("ForenSync");

            if (isNewCase)
            {
                Console.WriteLine("🆕 Starting New Case\n");

                string dbPath = GetDbPath();
                using var connection = new SqliteConnection($"Data Source={dbPath}");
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
                command.Parameters.AddWithValue("@caseId", caseId);

                using var reader = command.ExecuteReader();

                if (reader.Read())
                {
                    string id = reader.GetString(0);
                    string user = reader.GetString(1);
                    string role = reader.GetString(2);
                    string rawDate = reader.GetString(3);

                    DateTime createdDate;
                    string formattedDate = DateTime.TryParse(rawDate, out createdDate)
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

            AnsiConsole.MarkupLine("[cyan]📂 Main Menu > Acquisition History [/]");
            AnsiConsole.MarkupLine("────────────────────────────────────────────");

            var choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[green]Select an option:[/]")
                    .PageSize(3)
                    .AddChoices(new[]
                    {
                        "📜 View Acquisition Logs",
                        "🗂️ Export Acquisition Reports",
                        "🔙 Back to Main Menu"
                    }));

            switch (choice)
            {
                case "📜 View Acquisition Logs":
                    AnsiConsole.MarkupLine("[yellow]→ Displaying acquisition logs...[/]");
                    break;

                case "🗂️ Export Acquisition Reports":
                    AnsiConsole.MarkupLine("[yellow]→ Exporting acquisition reports...[/]");
                    break;

                case "🔙 Back to Main Menu":
                    MainMenu.Show(caseId, userId, isNewCase);
                    break;

                default:
                    AnsiConsole.MarkupLine("[red]Invalid choice. Please try again.[/]");
                    break;
            }
        }
    }
}