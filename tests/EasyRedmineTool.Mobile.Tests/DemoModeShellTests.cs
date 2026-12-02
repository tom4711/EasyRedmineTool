namespace EasyRedmineTool.Mobile.Tests;

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Mobile.ViewModels;
using EasyRedmineTool.Mobile.Views;

using Microsoft.Extensions.DependencyInjection;

/// <summary>The demo path App Store review takes: fresh install → "Demo starten" → tickets → book time.</summary>
public sealed class DemoModeShellTests
{
    [AvaloniaFact]
    public async Task Demo_button_connects_shows_tickets_and_allows_booking()
    {
        var settings = new MemorySettings(new AppSettings { WeeklyTargetHours = 40 });
        var services = new ServiceCollection()
            .AddEasyRedmineToolMobile(new FallbackMobilePlatform())
            .AddSingleton<IAppSettingsService>(settings);
        await using var provider = services.BuildServiceProvider();
        using var shell = provider.GetRequiredService<MobileShellViewModel>();
        var window = new Window { Width = 393, Height = 852, Content = new MainView { DataContext = shell } };
        window.Show();
        try
        {
            await RunDemoAsync(shell, settings, window);
        }
        finally { window.Close(); }
    }

    private static async Task RunDemoAsync(MobileShellViewModel shell, MemorySettings settings, Window window)
    {
        await SettleUntilAsync(() => true, window);
        Capture(window, "demo-1-einstellungen");
        Assert.True(shell.IsSettingsTab);
        Assert.False(shell.Settings.IsDemoActive);

        await shell.Settings.UseDemoCommand.ExecuteAsync(null);
        await SettleUntilAsync(() => shell.Tickets.FilteredTickets.Count > 0);

        Assert.True(shell.Settings.IsDemoActive);
        Assert.True(shell.Settings.IsConnectionOk);
        Assert.Equal(DemoMode.BaseUrl, settings.Load().BaseUrl);
        Assert.True(shell.IsTicketsTab);
        Assert.Contains(shell.Tickets.FilteredTickets, item => item.Ticket.Id == 2018);
        await SettleUntilAsync(() => true, window);
        Capture(window, "demo-2-tickets");

        await SettleUntilAsync(() => shell.TimeEntries.TodayBookedHours > 0);
        var bookedBefore = shell.TimeEntries.TodayBookedHours;
        Assert.Equal(2.5, bookedBefore);

        var ticket = shell.Tickets.FilteredTickets.Single(item => item.Ticket.Id == 2018);
        shell.Tickets.BookTicketCommand.Execute(ticket);
        await SettleUntilAsync(() => shell.TimeEntries.SelectedRow?.SelectedActivity is not null);
        Assert.True(shell.IsDetailOpen);

        var row = shell.TimeEntries.SelectedRow!;
        row.SetHoursCommand.Execute("1");
        await row.CreateTimeEntryCommand.ExecuteAsync(null);
        await SettleUntilAsync(() => shell.TimeEntries.TodayBookedHours > bookedBefore);

        Assert.Equal(3.5, shell.TimeEntries.TodayBookedHours);
        shell.ShowTodayCommand.Execute(null);
        await SettleUntilAsync(() => true, window);
        Capture(window, "demo-3-heute");
    }

    /// <summary>Set MOBILE_SCREENSHOT_DIR to save the rendered phone screens (used for PR previews).</summary>
    private static void Capture(Window window, string name)
    {
        var directory = Environment.GetEnvironmentVariable("MOBILE_SCREENSHOT_DIR");
        if (string.IsNullOrWhiteSpace(directory)) return;
        Directory.CreateDirectory(directory);
#pragma warning disable CS0618 // The default PNG encoding is all that is needed here.
        window.CaptureRenderedFrame()?.Save(Path.Combine(directory, name + ".png"));
#pragma warning restore CS0618
    }

    private static async Task SettleUntilAsync(Func<bool> condition, Window? window = null)
    {
        for (var pass = 0; pass < 200 && (pass < 10 || !condition()); pass++)
        {
            window?.UpdateLayout();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            await Task.Delay(5);
        }

        Assert.True(condition());
    }
}
