using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Spectre.Console;
using System.Runtime.InteropServices;

namespace ForenSync_Console_App.UI.MainMenuOptions.Tools_SubMenu
{
    public static class ViewUsbDevices
    {
        public static void Show(string currentCasePath, string userId)
        {
            AnsiConsole.Clear();
            Console.CursorVisible = false;
            AnsiConsole.MarkupLine("[grey]Entered ViewUsbDevices.Show()[/]");
            AsciiTitle.Render("USB Devices / Removable Media");

            bool isLinux = OperatingSystem.IsLinux();
            var devices = new List<(string Name, string Description, string PnpId)>();

            try
            {
                if (isLinux)
                {
                    var lsusb = Run("lsusb");
                    foreach (var line in lsusb.Split('\n'))
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        string desc = line.Trim();
                        string name = desc.Split(':').LastOrDefault()?.Trim() ?? "Unknown";
                        string pnpId = line.Split(' ').FirstOrDefault() ?? "N/A";
                        devices.Add((name, desc, pnpId));
                    }
                }
                else
                {
                    var searcher = new System.Management.ManagementObjectSearcher("SELECT * FROM Win32_PnPEntity WHERE Description LIKE '%USB%'");
                    foreach (System.Management.ManagementObject device in searcher.Get())
                    {
                        string name = device["Name"]?.ToString() ?? "Unknown";
                        string desc = device["Description"]?.ToString() ?? "N/A";
                        string pnpId = device["PNPDeviceID"]?.ToString() ?? "N/A";
                        devices.Add((name, desc, pnpId));
                    }
                }
            }
            catch (Exception ex)
            {
                AnsiConsole.MarkupLine($"[red]❌ Failed to query USB devices: {ex.Message}[/]");
                Tools.Show(currentCasePath ?? "", userId, false);
                return;
            }

            var typeGroups = devices
                .GroupBy(d => d.Description)
                .Select(g => new BarChartItem(g.Key, g.Count(), Color.Green))
                .ToList();

            AnsiConsole.Write(new BarChart()
                .Width(60)
                .Label("[bold underline green]USB Device Types[/]")
                .CenterLabel()
                .AddItems(typeGroups));

            var root = new Tree("[bold yellow]Connected USB Devices[/]").Guide(TreeGuide.BoldLine);

            foreach (var device in devices.Take(5))
            {
                var node = root.AddNode($"[green]{Markup.Escape(device.Name)}[/]");
                node.AddNode($"Description: {Markup.Escape(device.Description)}");
                node.AddNode($"PNP ID: {Markup.Escape(device.PnpId)}");
            }

            AnsiConsole.Write(root);

            var table = new Table()
                .RoundedBorder()
                .AddColumn("[blue]Device Name[/]")
                .AddColumn("[green]Description[/]")
                .AddColumn("[yellow]PNP ID[/]");

            foreach (var device in devices)
            {
                table.AddRow(
                    Markup.Escape(device.Name),
                    Markup.Escape(device.Description),
                    Markup.Escape(device.PnpId));
            }

            AnsiConsole.Write(new Panel(table)
                .Header("[bold green]USB Device Snapshot[/]")
                .Border(BoxBorder.Double)
                .Padding(1, 1)
                .BorderStyle(new Style(Color.Blue)));

            AnsiConsole.MarkupLine("\n[grey]Press any key to return to Tools menu...[/]");
            Console.ReadKey(true);
            Tools.Show(currentCasePath ?? "", userId, false);
        }

        private static string Run(string command)
        {
            var process = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "/bin/bash",
                    Arguments = $"-c \"{command}\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return output.Trim();
        }
    }
}