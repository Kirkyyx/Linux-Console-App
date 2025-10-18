using Spectre.Console;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace ForenSync_Console_App.UI.MainMenuOptions.DeviceInfo_SubMenu
{
    public static class ViewDiskLayout
    {
        public static void Show()
        {
            AnsiConsole.Clear();
            Console.CursorVisible = false;
            AsciiTitle.Render("ForenSync");

            bool isLinux = OperatingSystem.IsLinux();

            var diskTable = new Table()
                .RoundedBorder()
                .Title("[bold yellow]Physical Disk Overview[/]")
                .AddColumn("[blue]Model[/]")
                .AddColumn("[green]Interface[/]")
                .AddColumn("[yellow]Size[/]")
                .AddColumn("[cyan]Serial[/]");

            var volumeTable = new Table()
                .RoundedBorder()
                .Title("[bold yellow]Logical Volumes[/]")
                .AddColumn("[blue]Drive[/]")
                .AddColumn("[green]Label[/]")
                .AddColumn("[yellow]File System[/]")
                .AddColumn("[cyan]Free Space[/]")
                .AddColumn("[magenta]Total Size[/]");

            var breakdownItems = new List<(string Label, double Value, Color Color)>();
            var colors = new[] { Color.Green, Color.Blue, Color.Yellow, Color.Orange1, Color.Magenta1, Color.Cyan1 };
            int colorIndex = 0;

            try
            {
                if (isLinux)
                {
                    var lsblk = Run("lsblk", "-d -o NAME,MODEL,SIZE,TYPE");
                    foreach (var line in lsblk.Split('\n'))
                    {
                        if (line.Contains("disk"))
                        {
                            var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length >= 4)
                            {
                                string model = parts[1];
                                string iface = "N/A";
                                string size = parts[2];
                                string serial = "N/A";
                                diskTable.AddRow(model, iface, size, serial);
                            }
                        }
                    }

                    var df = Run("df", "-h --output=source,fstype,size,used,avail,target");
                    foreach (var line in df.Split('\n').Skip(1))
                    {
                        var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 6)
                        {
                            string name = parts[0];
                            string fs = parts[1];
                            string totalStr = parts[2];
                            string usedStr = parts[3];
                            string freeStr = parts[4];
                            string label = parts[5];

                            volumeTable.AddRow(name, label, fs, freeStr, totalStr);

                            if (double.TryParse(usedStr.Replace("G", "").Replace("Gi", ""), out double usedGb))
                            {
                                breakdownItems.Add((label, usedGb, colors[colorIndex % colors.Length]));
                                colorIndex++;
                            }
                        }
                    }
                }
                else
                {
                    LoadWindowsDiskInfo(diskTable, volumeTable, breakdownItems, colors, ref colorIndex);
                }

                AnsiConsole.Write(new Panel(diskTable)
                    .Header("[bold green]Physical Disks[/]")
                    .Border(BoxBorder.Double)
                    .Padding(1, 1)
                    .BorderStyle(new Style(Color.Blue)));

                AnsiConsole.Write(new Panel(volumeTable)
                    .Header("[bold green]Logical Volumes[/]")
                    .Border(BoxBorder.Double)
                    .Padding(1, 1)
                    .BorderStyle(new Style(Color.Green)));

                AnsiConsole.Write(new BreakdownChart()
                    .Width(60)
                    .ShowPercentage()
                    .UseValueFormatter(v => $"{v:F1} GB")
                    .AddItems(breakdownItems, item => new BreakdownChartItem(item.Label, item.Value, item.Color)));
            }
            catch (Exception ex)
            {
                AnsiConsole.MarkupLine($"[red]❌ Failed to retrieve disk layout: {ex.Message}[/]");
            }

            AnsiConsole.MarkupLine("\n[grey]Press any key to return to Device Info menu...[/]");
            Console.ReadKey(true);
        }

        private static void LoadWindowsDiskInfo(
    Table diskTable,
    Table volumeTable,
    List<(string Label, double Value, Color Color)> breakdownItems,
    Color[] colors,
    ref int colorIndex)
        {
            try
            {
                var diskSearcher = new System.Management.ManagementObjectSearcher("SELECT * FROM Win32_DiskDrive");
                foreach (var disk in diskSearcher.Get())
                {
                    string model = disk["Model"]?.ToString() ?? "N/A";
                    string iface = disk["InterfaceType"]?.ToString() ?? "N/A";
                    string size = FormatBytes(disk["Size"]?.ToString());
                    string serial = disk["SerialNumber"]?.ToString() ?? "N/A";
                    diskTable.AddRow(model, iface, size, serial);
                }

                var volSearcher = new System.Management.ManagementObjectSearcher("SELECT * FROM Win32_LogicalDisk WHERE DriveType=3");
                foreach (var vol in volSearcher.Get())
                {
                    string name = vol["DeviceID"]?.ToString() ?? "N/A";
                    string label = vol["VolumeName"]?.ToString() ?? "N/A";
                    string fs = vol["FileSystem"]?.ToString() ?? "N/A";
                    string free = FormatBytes(vol["FreeSpace"]?.ToString());
                    string total = FormatBytes(vol["Size"]?.ToString());
                    volumeTable.AddRow(name, label, fs, free, total);

                    string totalRaw = vol["Size"]?.ToString();
                    string freeRaw = vol["FreeSpace"]?.ToString();

                    if (ulong.TryParse(totalRaw, out ulong totalWin) && ulong.TryParse(freeRaw, out ulong freeWin))
                    {
                        double used = (totalWin - freeWin) / (1024.0 * 1024 * 1024);
                        string tag = string.IsNullOrWhiteSpace(label) ? name : $"{name} ({label})";
                        breakdownItems.Add((tag, used, colors[colorIndex % colors.Length]));
                        colorIndex++;
                    }
                }
            }
            catch (Exception ex)
            {
                AnsiConsole.MarkupLine($"[red]❌ Windows disk info error: {ex.Message}[/]");
            }
        }

        private static string FormatBytes(string rawBytes)
        {
            if (ulong.TryParse(rawBytes, out ulong bytes))
            {
                double gb = bytes / (1024.0 * 1024 * 1024);
                return $"{gb:F2} GB";
            }
            return "N/A";
        }

        private static string Run(string command, string args)
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = command,
                    Arguments = args,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return output;
        }
    }
}