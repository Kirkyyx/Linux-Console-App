using ForenSync_Console_App;
using ForenSync_Console_App.UI;
using ForenSync_Console_App.UI.MainMenuOptions.Help_SubMenu;
using Spectre.Console;
using System;
using System.IO;
using System.Text;

class Program
{
    private static readonly string TermsFilePath = "/mnt/forensync/terms.accepted";

    static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        ShowBanner();

        if (!HasAcceptedTerms())
        {
            ShowTermsAndPromptUser();
        }

        if (!IsRunningAsRoot())
        {
            AnsiConsole.MarkupLine("[red]⚠ ForenSyncCLI should be run with elevated privileges (sudo) for full functionality.[/]");
        }

        LoginPage.PromptCredentials();
    }

    static void ShowBanner()
    {
        AnsiConsole.MarkupLine("[bold cyan]ForenSync Console App[/] [grey](v1.0.0)[/]");
        AnsiConsole.MarkupLine($"[grey]Started at:[/] {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        AnsiConsole.WriteLine();
    }

    static bool HasAcceptedTerms()
    {
        return File.Exists(TermsFilePath);
    }

    static void ShowTermsAndPromptUser()
    {
        TermsOfUse.Show();

        var selection = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold yellow]Do you accept these Terms of Use?[/]")
                .PageSize(3)
                .AddChoices(new[]
                {
                    "[green]1[/] = Yes, I accept",
                    "[red]2[/] = No, exit"
                }));

        if (selection.StartsWith("2"))
        {
            AnsiConsole.MarkupLine("[red]❌ You must accept the Terms to use ForenSyncCLI.[/]");
            Environment.Exit(0);
        }

        SaveTermsAcceptance();
    }

    static void SaveTermsAcceptance()
    {
        File.WriteAllText(TermsFilePath, $"Accepted: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
    }

    static bool IsRunningAsRoot()
    {
        return Environment.UserName == "root" || Environment.GetEnvironmentVariable("USER") == "root";
    }
}