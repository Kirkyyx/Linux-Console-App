using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Spectre.Console;

namespace ForenSync_Console_App.UI.MainMenuOptions.Tools_SubMenu
{
    public static class DriveImager
    {
        public static void Show(string caseFolderPath, string userId, bool isNewCase)
        {
            if (string.IsNullOrWhiteSpace(caseFolderPath))
            {
                AnsiConsole.MarkupLine("[red]❌ Invalid case path. Cannot proceed.[/]");
                return;
            }

            Console.Clear();
            AsciiTitle.Render("Drive Imaging");

            string evidenceFolder = Path.Combine(caseFolderPath, "Evidence", "Cloned Drive");
            Directory.CreateDirectory(evidenceFolder);

            Console.WriteLine($"[debug] Resolved case folder path: {caseFolderPath}");

            if (!IsRoot())
            {
                AnsiConsole.MarkupLine("[red]❌ dd requires root privileges. Please run ForenSync with sudo.[/]");
                Console.ReadKey();
                return;
            }

            if (!ToolsAvailable())
            {
                AnsiConsole.MarkupLine("[red]❌ Required tools not found. Check SleuthKit and analyzeMFT paths.[/]");
                Console.ReadKey();
                return;
            }

            var devices = GetDevices();
            if (devices.Count == 0)
            {
                AnsiConsole.MarkupLine("[red]No drives or partitions detected.[/]");
                Console.ReadKey();
                return;
            }

            Console.WriteLine("\nSelect a drive or partition to acquire:\n");
            for (int i = 0; i < devices.Count; i++)
            {
                var d = devices[i];
                Console.WriteLine($"{i + 1}. {d.name,-10} {d.size,-8} {d.type}");
            }

            Console.Write("\nDrive number: ");
            if (!int.TryParse(Console.ReadLine(), out int choice) || choice < 1 || choice > devices.Count)
            {
                AnsiConsole.MarkupLine("[red]Invalid choice.[/]");
                Console.ReadKey();
                return;
            }

            var selected = devices[choice - 1].name;

            Console.Write("\nEnter image name (no extension): ");
            string imageName = Console.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(imageName)) imageName = selected;

            imageName = imageName.Replace(" ", "_");

            string imagePath = Path.Combine(evidenceFolder, $"{imageName}.dd");
            string mftPath = Path.Combine(evidenceFolder, $"{imageName}_$MFT.bin");
            string csvPath = Path.Combine(evidenceFolder, $"{imageName}_MFT.csv");

            AnsiConsole.MarkupLine($"[yellow]→ Acquiring /dev/{selected} ...[/]");
            string ddCmd = $"sudo dd if=/dev/{selected} of=\"{imagePath}\" bs=4M status=progress conv=noerror,sync";
            RunCommand(ddCmd, evidenceFolder);

            if (!File.Exists(imagePath) || new FileInfo(imagePath).Length == 0)
            {
                AnsiConsole.MarkupLine("[red]❌ Acquisition failed — no .dd file created or file is empty.[/]");
                AnsiConsole.MarkupLine("[grey]Check stderr output above for permission or device errors.[/]");
                Console.ReadKey();
                return;
            }

            ExtractAndParseMFT(imagePath, mftPath, csvPath, evidenceFolder);

            AnsiConsole.MarkupLine("[green]✅ Acquisition complete![/]");
            AnsiConsole.MarkupLine($"Image: {Markup.Escape(imagePath)}");
            AnsiConsole.MarkupLine($"MFT: {Markup.Escape(mftPath)}");
            AnsiConsole.MarkupLine($"CSV: {Markup.Escape(csvPath)}");
            AnsiConsole.MarkupLine("[grey]Press any key to return...[/]");
            Console.ReadKey();
        }

        private static bool IsRoot()
        {
            var psi = new ProcessStartInfo
            {
                FileName = "bash",
                Arguments = "-c \"id -u\"",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            var process = Process.Start(psi);
            string output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();

            return output == "0";
        }

        private static bool ToolsAvailable()
        {
            return ToolExists("mmls") && ToolExists("fls") && ToolExists("icat") &&
                   File.Exists("/home/forensync/venvs/analyzemft/analyzeMFT/analyzeMFT.py");
        }

        private static bool ToolExists(string toolName)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "bash",
                Arguments = $"-c \"which {toolName}\"",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            var process = Process.Start(psi);
            string output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();

            return !string.IsNullOrEmpty(output) && File.Exists(output);
        }

        private static List<(string name, string size, string type)> GetDevices()
        {
            var psi = new ProcessStartInfo
            {
                FileName = "bash",
                Arguments = "-c \"lsblk -o NAME,SIZE,TYPE -J\"",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            var process = Process.Start(psi);
            string json = process.StandardOutput.ReadToEnd();
            process.WaitForExit();

            var root = System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty("blockdevices");
            var list = new List<(string, string, string)>();

            foreach (var dev in root.EnumerateArray())
            {
                string name = dev.GetProperty("name").GetString() ?? "?";
                string size = dev.TryGetProperty("size", out var s) ? s.GetString() ?? "?" : "?";
                string type = dev.TryGetProperty("type", out var t) ? t.GetString() ?? "?" : "?";
                list.Add((name, size, type));

                if (dev.TryGetProperty("children", out var children))
                {
                    foreach (var c in children.EnumerateArray())
                    {
                        string cname = c.GetProperty("name").GetString() ?? "?";
                        string csize = c.TryGetProperty("size", out var cs) ? cs.GetString() ?? "?" : "?";
                        string ctype = c.TryGetProperty("type", out var ct) ? ct.GetString() ?? "?" : "?";
                        list.Add((cname, csize, ctype));
                    }
                }
            }

            return list;
        }

        private static void ExtractAndParseMFT(string imagePath, string mftPath, string csvPath, string workingDir)
        {
            AnsiConsole.MarkupLine("[yellow]→ Extracting $MFT from NTFS image...[/]");

            string offset = "0";

            string inodeCmd = $"fls -r -o {offset} \"{imagePath}\" | grep '\\\\$MFT' | head -n 1 | awk '{{print $1}}' | tr -d ':'";
            string inode = RunCommandWithOutput($"bash -c \"{inodeCmd}\"", workingDir).Trim();

            if (string.IsNullOrEmpty(inode))
            {
                AnsiConsole.MarkupLine("[red]⚠ $MFT not found in filesystem — inode lookup failed[/]");
                return;
            }

            string icatCmd = $"icat -o {offset} \"{imagePath}\" {inode} > \"{mftPath}\"";
            RunCommand($"bash -c \"{icatCmd}\"", workingDir);

            if (!File.Exists(mftPath) || new FileInfo(mftPath).Length == 0)
            {
                AnsiConsole.MarkupLine("[red]⚠ Failed to extract $MFT — output file missing or empty[/]");
                return;
            }

            AnsiConsole.MarkupLine("[green]→ $MFT extracted successfully[/]");
            AnsiConsole.MarkupLine("[yellow]→ Parsing $MFT to CSV ...[/]");

            string analyzePath = "/home/forensync/venvs/analyzemft/analyzeMFT/analyzeMFT.py";
            string parseCmd = $"source /home/forensync/venvs/analyzemft/bin/activate && python3 \"{analyzePath}\" -f \"{mftPath}\" -o \"{csvPath}\" --recover";
            RunCommand($"bash -c \"{parseCmd}\"", workingDir);

            if (File.Exists(csvPath) && new FileInfo(csvPath).Length > 0)
            {
                AnsiConsole.MarkupLine($"[green]✅ CSV output: {Markup.Escape(csvPath)}[/]");
            }
            else
            {
                AnsiConsole.MarkupLine("[red]⚠ Failed to generate CSV — output missing or empty[/]");
            }
        }

        private static void RunCommand(string command, string workingDir)
        {
            Console.WriteLine($"Running: {command}");

            var psi = new ProcessStartInfo
            {
                FileName = "bash",
                Arguments = $"-c \"{command}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = workingDir
            };

            var process = Process.Start(psi);
            string stdout = process.StandardOutput.ReadToEnd();
            string stderr = process.StandardError.ReadToEnd();
            process.WaitForExit();

            if (!string.IsNullOrWhiteSpace(stdout))
                Console.WriteLine($"[stdout] {stdout}");
            if (!string.IsNullOrWhiteSpace(stderr))
                Console.WriteLine($"[stderr] {stderr}");
        }

        private static string RunCommandWithOutput(string command, string workingDir)
        {
            Console.WriteLine($"Running: {command}");

            var psi = new ProcessStartInfo
            {
                FileName = "bash",
                Arguments = $"-c \"{command}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = workingDir
            };

            var process = Process.Start(psi);
            string output = process.StandardOutput.ReadToEnd();
            string error = process.StandardError.ReadToEnd();
            process.WaitForExit();

            if (!string.IsNullOrWhiteSpace(error))
                Console.WriteLine($"[stderr] {error}");

            return output;
        }
    }
}