namespace EasyRedmineTool.Mobile.Tests;

using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Mobile.ViewModels;
using EasyRedmineTool.Mobile.Views;

public sealed class MobileShellTests
{
    [AvaloniaFact]
    public void Without_api_key_the_app_opens_settings()
    {
        var (shell, _, _) = ShellFactory.Create(configured: false);
        using (shell)
        {
            Assert.True(shell.IsSettingsTab);
            Assert.Equal("Einstellungen", shell.PageTitle);
            Assert.Contains("Schlüsselbund", shell.Settings.ApiKeyStorageWarning, StringComparison.Ordinal);
        }
    }

    [AvaloniaFact]
    public async Task Favorite_can_be_booked_from_the_pushed_booking_page()
    {
        var (shell, timeEntries, _) = ShellFactory.Create();
        using (shell)
        {
            Assert.True(shell.IsBookTab);
            Assert.Equal(3, shell.TimeEntries.FilteredFavoriteRows.Count);

            var row = shell.TimeEntries.FilteredFavoriteRows.Single(item => item.Ticket.Id == 4802);
            shell.OpenRowCommand.Execute(row);
            await SettleAsync();
            Assert.True(shell.IsDetailOpen);
            Assert.False(shell.IsListPageVisible);
            Assert.Same(row, shell.TimeEntries.SelectedRow);
            Assert.Contains(4802, timeEntries.ActivityRequests);
            Assert.NotNull(row.SelectedActivity);

            row.SetHoursCommand.Execute("0,5");
            await row.CreateTimeEntryCommand.ExecuteAsync(null);
            await SettleAsync();

            var created = Assert.Single(timeEntries.Created);
            Assert.Equal(4802, created.IssueId);
            Assert.Equal(0.5, created.Hours);
            Assert.Equal(0.5, shell.TimeEntries.TodayBookedHours);
            Assert.Contains("0,5 h von 8 h", shell.TodayProgressLabel, StringComparison.Ordinal);

            shell.CloseDetailCommand.Execute(null);
            Assert.False(shell.IsDetailOpen);
        }
    }

    [AvaloniaFact]
    public async Task Today_progress_label_follows_the_active_language_immediately()
    {
        UiLanguages.Use("de");
        var (shell, timeEntries, _) = ShellFactory.Create();
        timeEntries.Today.Add(new TimeEntryDto
        {
            Id = 1, Issue_Id = 4802, Hours = 0.5, Spent_On = RedmineDates.TodayKey(),
            Activity = new() { Id = 9, Name = "Entwicklung" }
        });

        using (shell)
        {
            var view = new MainView { DataContext = shell };
            var window = new Window { Width = 393, Height = 852, Content = view };
            window.Show();
            try
            {
                await shell.TimeEntries.ReloadTodayBookedHoursAsync();
                await SettleAsync(window);
                Assert.Equal("0,5 h von 8 h", shell.TodayProgressLabel);
                Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == "0,5 h von 8 h");

                UiLanguages.Use("en");
                await SettleAsync(window);
                Assert.Equal("0.5 h of 8 h", shell.TodayProgressLabel);
                Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == "0.5 h of 8 h");

                UiLanguages.Use("de");
                await SettleAsync(window);
                Assert.Equal("0,5 h von 8 h", shell.TodayProgressLabel);
            }
            finally
            {
                UiLanguages.Use("de");
                window.Close();
            }
        }
    }

    [AvaloniaFact]
    public async Task Hours_placeholder_on_booking_page_follows_the_active_language()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        var uiCulture = System.Globalization.CultureInfo.CurrentUICulture;
        UiLanguages.Use("de");
        var (shell, _, _) = ShellFactory.Create();
        using (shell)
        {
            var view = new MainView { DataContext = shell };
            var window = new Window { Width = 393, Height = 852, Content = view };
            window.Show();
            try
            {
                shell.OpenRowCommand.Execute(shell.TimeEntries.FilteredFavoriteRows[0]);
                await SettleAsync(window);
                var hoursBox = view.GetVisualDescendants().OfType<TextBox>()
                    .Single(box => box.IsEffectivelyVisible && Avalonia.Automation.AutomationProperties.GetName(box) == UiText.Instance[TextKeys.BookingHours]);
                Assert.Equal("z. B. 1,5", hoursBox.PlaceholderText);

                var deChips = view.GetVisualDescendants().OfType<Button>()
                    .Where(button => button.IsEffectivelyVisible && button.Classes.Contains("chip"))
                    .ToList();
                Assert.Equal(["0,25 h", "0,5 h", "1 h", "2 h", "4 h", "8 h"], deChips.Select(button => button.Content?.ToString()));
                Assert.Equal(["0.25", "0.5", "1", "2", "4", "8"], deChips.Select(button => button.CommandParameter?.ToString()));

                UiLanguages.Use("en");
                await SettleAsync(window);
                Assert.Equal("e.g. 1.5", hoursBox.PlaceholderText);

                var enChips = view.GetVisualDescendants().OfType<Button>()
                    .Where(button => button.IsEffectivelyVisible && button.Classes.Contains("chip"))
                    .ToList();
                Assert.Equal(["0.25 h", "0.5 h", "1 h", "2 h", "4 h", "8 h"], enChips.Select(button => button.Content?.ToString()));
                Assert.Equal(["0.25", "0.5", "1", "2", "4", "8"], enChips.Select(button => button.CommandParameter?.ToString()));

                enChips[0].Command!.Execute(enChips[0].CommandParameter);
                await SettleAsync(window);
                Assert.Equal("0.25", shell.TimeEntries.SelectedRow!.Hours);
                Assert.Contains("active", enChips[0].Classes);
            }
            finally
            {
                UiLanguages.Use("de");
                System.Globalization.CultureInfo.CurrentCulture = culture;
                System.Globalization.CultureInfo.CurrentUICulture = uiCulture;
                window.Close();
            }
        }
    }

    [AvaloniaFact]
    public async Task Without_favorites_the_ticket_list_opens_and_booking_a_ticket_pushes_the_form()
    {
        var (shell, _, settings) = ShellFactory.Create(withFavorites: false);
        using (shell)
        {
            Assert.True(shell.IsTicketsTab);
            await shell.Tickets.LoadTicketsCommand.ExecuteAsync(null);
            var ticket = shell.Tickets.FilteredTickets.Single(item => item.Ticket.Id == 4920);

            shell.Tickets.ToggleFavoriteForTicketCommand.Execute(ticket);
            Assert.Contains(4920, settings.Load().FavoriteTicketIds);

            shell.Tickets.BookTicketCommand.Execute(ticket);
            await SettleAsync();
            Assert.True(shell.IsBookTab);
            Assert.True(shell.IsDetailOpen);
            Assert.Equal(4920, shell.TimeEntries.SelectedRow?.Ticket.Id);
        }
    }

    [AvaloniaFact]
    public void Issue_links_use_the_platform_opener()
    {
        var opened = new List<string>();
        var previous = RedmineLinks.UrlOpener;
        RedmineLinks.UrlOpener = opened.Add;
        try
        {
            RedmineLinks.OpenIssueInBrowser("https://redmine.example.com/", 42);
            Assert.Equal(["https://redmine.example.com/issues/42"], opened);
        }
        finally { RedmineLinks.UrlOpener = previous; }
    }

    [AvaloniaFact]
    public async Task Every_tab_renders_at_phone_size()
    {
        var (shell, timeEntries, _) = ShellFactory.Create();
        timeEntries.Today.Add(new TimeEntryDto
        {
            Id = 1, Issue_Id = 4711, Hours = 2.5, Spent_On = RedmineDates.TodayKey(),
            Activity = new() { Id = 9, Name = "Entwicklung" }, Comments = "SSO-Callback umgebaut"
        });
        timeEntries.Today.Add(new TimeEntryDto
        {
            Id = 2, Issue_Id = 4802, Hours = 1, Spent_On = RedmineDates.TodayKey(),
            Activity = new() { Id = 10, Name = "Besprechung" }
        });

        using (shell)
        {
            var view = new MainView { DataContext = shell };
            var window = CreatePhoneWindow(view);
            window.Show();
            try
            {
                await shell.TimeEntries.ReloadTodayBookedHoursAsync();
                await SettleAsync(window);
                Capture(window, "1-buchen");
                AssertVisible<BookView>(view);

                shell.OpenRowCommand.Execute(shell.TimeEntries.FilteredFavoriteRows[0]);
                await SettleAsync(window);
                Capture(window, "2-zeit-buchen");
                Assert.Contains(view.GetVisualDescendants().OfType<CalendarDatePicker>(), picker => picker.IsEffectivelyVisible);

                shell.ShowTodayCommand.Execute(null);
                await SettleAsync(window);
                Capture(window, "3-heute");
                AssertVisible<TodayView>(view);

                shell.ShowTicketsCommand.Execute(null);
                await shell.Tickets.LoadTicketsCommand.ExecuteAsync(null);
                await SettleAsync(window);
                Capture(window, "4-tickets");
                AssertVisible<TicketsView>(view);

                shell.ShowSettingsCommand.Execute(null);
                await SettleAsync(window);
                Capture(window, "5-einstellungen");
                AssertVisible<SettingsView>(view);
            }
            finally { window.Close(); }
        }
    }

    [AvaloniaFact]
    public async Task Tapping_outside_a_text_field_ends_text_input()
    {
        var (shell, _, _) = ShellFactory.Create(configured: false);
        using (shell)
        {
            var view = new MainView { DataContext = shell };
            var window = new Window { Width = 393, Height = 852, Content = view };
            window.Show();
            try
            {
                await SettleAsync(window);
                var urlBox = view.GetVisualDescendants().OfType<TextBox>().First(box => box.IsEffectivelyVisible);
                urlBox.Focus();
                Assert.True(urlBox.IsFocused);

                // Tap on the page header, away from any text field.
                window.MouseDown(new Avalonia.Point(150, 25), Avalonia.Input.MouseButton.Left);
                window.MouseUp(new Avalonia.Point(150, 25), Avalonia.Input.MouseButton.Left);
                await SettleAsync(window);
                Assert.False(urlBox.IsFocused);
            }
            finally { window.Close(); }
        }
    }

    [AvaloniaFact]
    public async Task Switching_tabs_shows_only_the_selected_page()
    {
        var (shell, _, _) = ShellFactory.Create(configured: false);
        using (shell)
        {
            var view = new MainView { DataContext = shell };
            var window = new Window { Width = 393, Height = 852, Content = view };
            window.Show();
            try
            {
                await SettleAsync(window);
                AssertOnlyVisible<SettingsView>(view);
                shell.ShowBookCommand.Execute(null);
                await SettleAsync(window);
                AssertOnlyVisible<BookView>(view);
                shell.ShowTodayCommand.Execute(null);
                await SettleAsync(window);
                AssertOnlyVisible<TodayView>(view);
                shell.ShowTicketsCommand.Execute(null);
                await SettleAsync(window);
                AssertOnlyVisible<TicketsView>(view);
            }
            finally { window.Close(); }
        }
    }

    private static void AssertOnlyVisible<TView>(MainView view) where TView : Control
    {
        Control[] pages = [.. view.GetVisualDescendants().OfType<UserControl>().Where(c => c is BookView or TodayView or TicketsView or SettingsView)];
        // Only the selected page is in the visual tree, so no other page can be drawn on top of it.
        var page = Assert.Single(pages);
        Assert.IsType<TView>(page);
        Assert.True(page.IsEffectivelyVisible);
    }

    private static void AssertVisible<TView>(MainView view) where TView : Control =>
        Assert.Single(view.GetVisualDescendants().OfType<TView>(), control => control.IsEffectivelyVisible);

    /// <summary>
    /// iPhone 15 logical size in points. With MOBILE_SCREENSHOT_APPSTORE=1 the window instead has the App Store's
    /// 6.9" screenshot size (1320 x 2868 px): an iPhone Pro Max screen of 440 x 956 points rendered at 3x.
    /// </summary>
    private static Window CreatePhoneWindow(MainView view)
    {
        if (Environment.GetEnvironmentVariable("MOBILE_SCREENSHOT_APPSTORE") != "1")
            return new Window { Width = 393, Height = 852, Content = view };

        const double scale = 3;
        view.Width = 440;
        view.Height = 956;
        var scaled = new LayoutTransformControl { LayoutTransform = new ScaleTransform(scale, scale), Child = view };
        return new Window { Width = 440 * scale, Height = 956 * scale, Content = scaled };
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

    private static async Task SettleAsync(Window? window = null)
    {
        for (var pass = 0; pass < 10; pass++)
        {
            window?.UpdateLayout();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            await Task.Delay(5);
        }
    }
}
