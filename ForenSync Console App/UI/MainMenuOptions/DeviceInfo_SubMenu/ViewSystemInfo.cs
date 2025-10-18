using System;
using System.Text;
using System.IO;
using System.Security.Cryptography;
using Spectre.Console;
using Microsoft.Data.Sqlite;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ForenSync_Console_App.UI.MainMenuOptions.Tools_SubMenu
{
    public static class ViewSystemInfo
    {
        [DllImport("libc")]
        private static extern uint geteuid();

        private static readonly string BasePath = "/mnt/forensync/publish-windows";
        private static string GetDbPath() => Path.Combine(BasePath, "forensync.db");

        public static void Show(string caseFolderPath, string userId)
        {
            Console.WriteLine("→ Entered ViewSystemInfo.Show()");

            if (geteuid() != 0)
            {
                AnsiConsole.MarkupLine("[red]❌ This tool must be run as root on Linux.[/]");
                return;
            }

            AnsiConsole.Clear();
            Console.CursorVisible = false;
            RenderTitle();

            var table = new Table()
                .RoundedBorder()
                .Title("[bold yellow]Hardware Overview[/]")
                .AddColumn("[blue]Property[/]")
                .AddColumn("[green]Value[/]");

            var sb = new StringBuilder();

            try
            {
                AddRow(table, sb, "Machine Name", Run("hostname"));
                AddRow(table, sb, "CPU Model", Run("lscpu | awk -F':' '/Model name/ {print $2}'"));
                AddRow(table, sb, "CPU Cores", Run("nproc"));
                AddRow(table, sb, "Memory", Run("free -h | awk '/Mem:/ {print $2 \" total, \" $3 \" used, \" $4 \" free\"}'"));
                AddRow(table, sb, "BIOS Vendor", Run("dmidecode -s bios-vendor || echo 'Unavailable'"));
                AddRow(table, sb, "BIOS Version", Run("dmidecode -s bios-version || echo 'Unavailable'"));
                AddRow(table, sb, "BIOS Release Date", Run("dmidecode -s bios-release-date || echo 'Unavailable'"));
                AddRow(table, sb, "Motherboard Manufacturer", Run("dmidecode -s baseboard-manufacturer || echo 'Unavailable'"));
                AddRow(table, sb, "Motherboard Product", Run("dmidecode -s baseboard-product-name || echo 'Unavailable'"));

                AnsiConsole.Write(new Panel(table)
                    .Header("[bold green]System Info Snapshot[/]")
                    .Border(BoxBorder.Double)
                    .Padding(1, 1)
                    .BorderStyle(new Style(Color.Blue)));
            }
            catch (Exception ex)
            {
                AnsiConsole.MarkupLine($"[red]❌ Failed to retrieve system info: {ex.Message}[/]");
            }

            // User prompt
            AnsiConsole.MarkupLine("\n[green][[S]][/] Save snapshot   [grey][[Esc]][/] Return to Device Info");
            var key = Console.ReadKey(true);

            if (key.Key == ConsoleKey.S)
            {
                SaveSnapshot(caseFolderPath, userId, sb.ToString());
            }
            else
            {
                AnsiConsole.MarkupLine("[grey]Returning to Device Info...[/]");
            }
        }

        private static string Run(string command)
        {
            string safeCommand = command.Replace("\"", "\\\"");
            var psi = new ProcessStartInfo
            {
                FileName = "/bin/bash",
                Arguments = $"-c \"{safeCommand}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            try
            {
                using var process = Process.Start(psi);
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();

                if (process.ExitCode != 0)
                    return $"Error: {error.Trim()}";

                return output.Trim();
            }
            catch (Exception ex)
            {
                return $"Exception: {ex.Message}";
            }
        }

        private static void SaveSnapshot(string caseFolderPath, string userId, string snapshotText)
        {
            if (string.IsNullOrWhiteSpace(snapshotText) || snapshotText.Length < 10)
            {
                AnsiConsole.MarkupLine("[red]⚠️ Snapshot is empty or incomplete. Nothing saved.[/]");
                return;
            }

            string caseId = Path.GetFileName(caseFolderPath.TrimEnd(Path.DirectorySeparatorChar));
            string evidenceDir = Path.Combine(BasePath, "cases", caseId, "systeminfo");
            Directory.CreateDirectory(evidenceDir);

            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string filename = $"system_info_snapshot_{timestamp}.txt";
            string fullPath = Path.Combine(evidenceDir, filename);

            File.WriteAllText(fullPath, snapshotText);

            string hash = ComputeFileHash(fullPath);
            string createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            string canonicalEntry = $"{caseId}|snapshot|ForenSync|ViewSystemInfo|{fullPath}|{hash}|{createdAt}";
            string entryHash = ComputeSha256(canonicalEntry);

            try
            {
                string dbPath = GetDbPath();
                if (!File.Exists(dbPath))
                {
                    AnsiConsole.MarkupLine($"[red]⚠ Database not found at:[/] {dbPath}");
                    return;
                }

                using var connection = new SqliteConnection($"Data Source={dbPath}");
                connection.Open();

                using var cmd = connection.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO acquisition_log 
                    (case_id, type, tool, output_path, hash, created_at, entry_hash)
                    VALUES (@case_id, @type, @tool, @output_path, @hash, @created_at, @entry_hash)";
                cmd.Parameters.AddWithValue("@case_id", caseId);
                cmd.Parameters.AddWithValue("@type", "snapshot");
                cmd.Parameters.AddWithValue("@tool", "ForenSync | ViewSystemInfo");
                cmd.Parameters.AddWithValue("@output_path", fullPath);
                cmd.Parameters.AddWithValue("@hash", hash);
                cmd.Parameters.AddWithValue("@created_at", createdAt);
                cmd.Parameters.AddWithValue("@entry_hash", entryHash);
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                AnsiConsole.MarkupLine($"[red]❌ Failed to insert snapshot record into DB: {ex.Message}[/]");
                return;
            }

            AnsiConsole.MarkupLine($"\n[green]✅ Snapshot saved successfully![/]");
            AnsiConsole.MarkupLine($"[grey]File:[/] [bold]{fullPath}[/]");
            AnsiConsole.MarkupLine($"[grey]SHA-256:[/] [blue]{hash}[/]");
        }

        private static string ComputeFileHash(string filePath)
        {
            using var sha = SHA256.Create();
            using var stream = File.OpenRead(filePath);
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        private static string ComputeSha256(string input)
        {
            using var sha = SHA256.Create();
            byte[] bytes = Encoding.UTF8.GetBytes(input);
            byte[] hash = sha.ComputeHash(bytes);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }

        private static void AddRow(Table table, StringBuilder sb, string label, string value)
        {
            string val = string.IsNullOrWhiteSpace(value) ? "N/A" : value.Trim();
            table.AddRow(label, val);
            sb.AppendLine($"{label}: {val}");
        }

        private static void RenderTitle()
        {
            // Fix glitchy double-title
            var rule = new Rule("[bold cyan]ForenSync Toolkit 2025[/]");
            rule.Centered();
            AnsiConsole.Write(rule);
            AnsiConsole.WriteLine();
        }
    }
}
