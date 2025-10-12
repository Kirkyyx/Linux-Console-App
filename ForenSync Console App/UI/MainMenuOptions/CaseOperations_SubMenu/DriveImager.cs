using ForenSync.Utils;
using Microsoft.Data.Sqlite;
using Spectre.Console;
using Spectre.Console.Rendering;
using System;
using System;
using System.Collections.Generic;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;

namespace ForenSync_Console_App.UI.MainMenuOptions.CaseOperations_SubMenu
{
    public static class DriveImager
    {
        public static void Show(string caseId, string userId, bool isNewCase)
        {
            Console.Clear();
            Console.CursorVisible = false;
            AsciiTitle.Render("Drive Imaging");

            var (selectedDrive, driveSize) = PromptDriveSelection();
            if (selectedDrive == null) return;

            var outputName = AnsiConsole.Ask<string>("💾 Enter output image filename (e.g., [grey]volume_image.dd[/]):");
            var casePath = Path.Combine("Cases", caseId, "Evidence", "Cloned Drive");
            Directory.CreateDirectory(casePath);
            var outputPath = Path.Combine(casePath, outputName);

            var rawPath = $"\\\\.\\{selectedDrive.Substring(0, 2)}"; // e.g., "C:"

            ImageVolume(rawPath, outputPath, caseId, userId, driveSize);
        }

        private static (string driveLabel, long driveSize) PromptDriveSelection()
        {
            var drives = DriveInfo.GetDrives();
            var choices = new List<(string label, DriveInfo drive)>();

            foreach (var drive in drives)
            {
                if (!drive.IsReady) continue;
                string label = $"{drive.Name} ({drive.DriveFormat}) - {FormatBytes(drive.TotalFreeSpace)} free of {FormatBytes(drive.TotalSize)}";
                choices.Add((label, drive));
            }

            if (choices.Count == 0)
            {
                AnsiConsole.MarkupLine("[red]❌ No ready drives found.[/]");
                return (null, 0);
            }

            // Render prompt manually
            var console = AnsiConsole.Console;
            var selected = choices[0].label;
            int index = 0;

            while (true)
            {
                console.Clear();
                Console.CursorVisible = false;
                AsciiTitle.Render("Drive Imaging");
                AnsiConsole.MarkupLine("[green]Use ↑↓ to navigate, Enter to select, Esc to cancel.[/]\n");

                for (int i = 0; i < choices.Count; i++)
                {
                    if (i == index)
                        AnsiConsole.MarkupLine($"[blue]> {choices[i].label}[/]");
                    else
                        AnsiConsole.MarkupLine($"  {choices[i].label}");
                }

                var key = Console.ReadKey(true).Key;

                switch (key)
                {
                    case ConsoleKey.UpArrow:
                        index = (index - 1 + choices.Count) % choices.Count;
                        break;
                    case ConsoleKey.DownArrow:
                        index = (index + 1) % choices.Count;
                        break;
                    case ConsoleKey.Enter:
                        return (choices[index].label, choices[index].drive.TotalSize);
                    case ConsoleKey.Escape:
                        return (null, 0);
                }
            }
        }

        private static void ImageVolume(string volumePath, string outputPath, string caseId, string userId, long driveSize)
        {
            if (!IsAdmin())
            {
                AnsiConsole.MarkupLine("[red]🔒 Imaging requires administrator privileges.[/]");
                return;
            }

            AnsiConsole.MarkupLine($"🛠 Imaging [yellow]{volumePath}[/] to [green]{outputPath}[/]...");
            AnsiConsole.MarkupLine($"[grey]Drive Size: {FormatBytes(driveSize)}[/]");
            AnsiConsole.MarkupLine("[grey]Press Esc anytime to cancel imaging...[/]");

            string hash = "";
            var cts = new CancellationTokenSource();

            // Monitor for Esc key in background
            Task.Run(() =>
            {
                while (!cts.IsCancellationRequested)
                {
                    if (Console.KeyAvailable && Console.ReadKey(true).Key == ConsoleKey.Escape)
                    {
                        cts.Cancel();
                        AnsiConsole.MarkupLine("\n[red]❌ Imaging cancelled by user.[/]");
                        break;
                    }
                    Thread.Sleep(100);
                }
            });

            try
            {
                using var src = new FileStream(volumePath, FileMode.Open, FileAccess.Read);
                using var dst = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
                using var hasher = SHA256.Create();

                byte[] buffer = new byte[1024 * 1024]; // 1MB
                long totalBytes = 0;

                var progress = AnsiConsole.Progress()
                    .AutoClear(true)
                    .Columns(new ProgressColumn[]
                    {
            new TaskDescriptionColumn(),
            new ProgressBarColumn(),
            new PercentageColumn(),
            new SpinnerColumn(),
            new MyRemainingTimeColumn(),
            new MyElapsedTimeColumn()
                    });

                progress.Start(ctx =>
                {
                    var task = ctx.AddTask("Imaging volume", autoStart: true);
                    task.MaxValue = driveSize; // Set the total drive size for accurate progress

                    while (!cts.IsCancellationRequested)
                    {
                        int bytesRead = src.Read(buffer, 0, buffer.Length);
                        if (bytesRead == 0) break;

                        dst.Write(buffer, 0, bytesRead);
                        hasher.TransformBlock(buffer, 0, bytesRead, null, 0);
                        totalBytes += bytesRead;
                        task.Increment(bytesRead); // Increment by actual bytes read for accurate progress
                    }
                });

                if (cts.IsCancellationRequested)
                {
                    dst.Close();
                    File.Delete(outputPath); // Optional: remove partial image
                    AuditLogger.Log(userId, AuditAction.Image, $"Imaging cancelled for volume: {volumePath}");
                    return;
                }

                hasher.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                hash = BitConverter.ToString(hasher.Hash).Replace("-", "").ToLowerInvariant();

                LogToDatabase(caseId, "drive", ".NET FileStream", outputPath, hash);
                AuditLogger.Log(userId, AuditAction.Image, $"Imaged volume: {volumePath} → {outputPath} | SHA256: {hash} | Drive Size: {FormatBytes(driveSize)}");

                AnsiConsole.MarkupLine("\n[green]✅ Imaging complete.[/]");
                AnsiConsole.Write(new Table()
                    .Title("📄 Imaging Summary")
                    .AddColumns("Field", "Value")
                    .AddRow("Case ID", caseId)
                    .AddRow("Type", "drive")
                    .AddRow("Tool", ".NET FileStream")
                    .AddRow("Output Path", outputPath)
                    .AddRow("Drive Size", FormatBytes(driveSize))
                    .AddRow("SHA256 Hash", hash)
                    .AddRow("Created At", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
                    .Border(TableBorder.Rounded));

                AnsiConsole.MarkupLine("\n[grey]Press any key to return to Case Operations menu...[/]");
                Console.ReadKey(true);
            }
            catch (Exception ex)
            {
                AnsiConsole.MarkupLine($"⚠️ [red]Error:[/] {ex.Message}");
            }
        }

        // Custom progress columns with clear labels
        private class MyRemainingTimeColumn : ProgressColumn
        {
            public override IRenderable Render(RenderOptions options, ProgressTask task, TimeSpan deltaTime)
            {
                var remaining = task.RemainingTime;
                return remaining == TimeSpan.MaxValue ?
                    new Text("Remaining: --:--:--", new Style(Color.Grey)) :
                    new Text($"Remaining: {remaining:hh\\:mm\\:ss}", new Style(Color.Yellow));
            }
        }

        private class MyElapsedTimeColumn : ProgressColumn
        {
            public override IRenderable Render(RenderOptions options, ProgressTask task, TimeSpan deltaTime)
            {
                var elapsed = task.ElapsedTime;
                return new Text($"Elapsed: {elapsed:hh\\:mm\\:ss}", new Style(Color.Green));
            }
        }

        private static void LogToDatabase(string caseId, string type, string tool, string outputPath, string hash)
        {
            string createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            string outputPathRelative = outputPath.Replace(AppContext.BaseDirectory, "").TrimStart(Path.DirectorySeparatorChar);

            string canonicalEntry = $"{caseId}|{type}|{tool}|{outputPathRelative}|{hash}|{createdAt}";
            string entryHash = ComputeSha256(canonicalEntry);

            string basePath = AppContext.BaseDirectory;
            string dbPath = Path.Combine(basePath, "forensync.db");
            using var connection = new SqliteConnection($"Data Source={dbPath}");
            connection.Open();

            string sql = @"
        INSERT INTO acquisition_log (case_id, type, tool, output_path, hash, created_at, entry_hash)
        VALUES (@case_id, @type, @tool, @output_path, @hash, @created_at, @entry_hash);";

            using var cmd = new SqliteCommand(sql, connection);
            cmd.Parameters.AddWithValue("@case_id", caseId);
            cmd.Parameters.AddWithValue("@type", type);
            cmd.Parameters.AddWithValue("@tool", tool);
            cmd.Parameters.AddWithValue("@output_path", outputPath);
            cmd.Parameters.AddWithValue("@hash", hash);
            cmd.Parameters.AddWithValue("@created_at", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            cmd.Parameters.AddWithValue("@entry_hash", entryHash);

            cmd.ExecuteNonQuery();
        }

        private static string FormatBytes(long bytes)
        {
            double gb = bytes / 1024d / 1024d / 1024d;
            return $"{gb:N2} GB";
        }

        private static bool IsAdmin()
        {
            var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }

        private static string ComputeSha256(string input)
        {
            using var sha256 = SHA256.Create();
            byte[] bytes = Encoding.UTF8.GetBytes(input);
            byte[] hashBytes = sha256.ComputeHash(bytes);
            return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
        }

    }
}