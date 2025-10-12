using System;
using System.IO;
using Microsoft.Data.Sqlite;
using Spectre.Console;
using ForenSync.Utils;

namespace ForenSync_Console_App.UI.MainMenuOptions.UserManagement_SubMenu
{
    public static class SyncUser
    {
        public static void Render(string caseId, string userId)
        {
            Console.Clear();
            AsciiTitle.Render("Update User Access");

            AnsiConsole.MarkupLine("[yellow]This will refresh local user access permissions from the central system.[/]");
            AnsiConsole.MarkupLine("[grey]Press [[1]] to proceed, [[2]] to cancel.[/]\n");

            var confirm = Console.ReadKey(true).Key;
            if (confirm != ConsoleKey.D1)
            {
                Console.Clear();
                MainMenu.Show(caseId, userId, false);
                return;
            }

            try
            {
                string dbPath = Path.Combine(AppContext.BaseDirectory, "forensync.db");
                using var connection = new SqliteConnection($"Data Source={dbPath}");
                connection.Open();

                // Example: Clear and re-sync local access cache
                var clearCommand = connection.CreateCommand();
                clearCommand.CommandText = "DELETE FROM local_access_cache;";
                clearCommand.ExecuteNonQuery();

                var syncCommand = connection.CreateCommand();
                syncCommand.CommandText = @"
                    INSERT INTO local_access_cache (user_id, role, permissions)
                    SELECT user_id, role, permissions FROM users_tbl;
                ";
                syncCommand.ExecuteNonQuery();

                AuditLogger.Log(userId, AuditAction.ViewUserConfig, "Synced user access from central system");

                AnsiConsole.MarkupLine("\n[green]✅ User access successfully updated.[/]");
            }
            catch (Exception ex)
            {
                AnsiConsole.MarkupLine($"[red]❌ Sync failed:[/] {ex.Message}");
                AnsiConsole.MarkupLine("[grey]Press Enter to try again...[/]");
                Console.ReadLine();
                Render(caseId, userId); // Retry
                return;
            }

            AnsiConsole.MarkupLine("\n[grey]Press Enter to return to main menu.[/]");
            Console.ReadLine();
            MainMenu.Show(caseId, userId, false);
        }
    }
}
