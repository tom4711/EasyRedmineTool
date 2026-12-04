namespace EasyRedmineTool.Tests;

using EasyRedmineTool.Core;
using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Localization;
using EasyRedmineTool.Core.Models.TimeEntries;
using EasyRedmineTool.Core.Models.Tickets;

using System.Net;

public sealed class DemoModeTests
{
    // A Wednesday, so the seeded working days span two weekends.
    private static readonly DateTime Today = new(2026, 12, 2);

    [Theory]
    [InlineData("https://demo.invalid", true)]
    [InlineData("https://demo.invalid/", true)]
    [InlineData("  HTTPS://DEMO.INVALID  ", true)]
    [InlineData("demo", true)]
    [InlineData("Demo", true)]
    [InlineData("https://demo.redmine.org", false)]
    [InlineData("https://redmine.example.com", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Recognizes_only_the_demo_address(string? baseUrl, bool expected) =>
        Assert.Equal(expected, DemoMode.IsDemo(baseUrl));

    [Fact]
    public async Task Connection_test_succeeds_without_network()
    {
        var demo = new DemoRedmineApiClient(Today);

        using var response = await demo.GetCurrentUserAsync(DemoMode.BaseUrl, DemoMode.ApiKey, CancellationToken.None);

        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal(DemoRedmineApiClient.DemoUserId, await demo.GetCurrentUserIdAsync(DemoMode.BaseUrl, DemoMode.ApiKey, CancellationToken.None));
    }

    [Fact]
    public async Task Ticket_filters_apply_to_the_sample_tickets()
    {
        var demo = new DemoRedmineApiClient(Today);
        var ct = CancellationToken.None;

        var myOpen = await demo.GetIssuesAsync(DemoMode.BaseUrl, DemoMode.ApiKey, TicketAssigneeFilter.Me, TicketStatusFilterKind.Open, cancellationToken: ct);
        var unassigned = await demo.GetIssuesAsync(DemoMode.BaseUrl, DemoMode.ApiKey, TicketAssigneeFilter.Unassigned, TicketStatusFilterKind.All, cancellationToken: ct);
        var closed = await demo.GetIssuesAsync(DemoMode.BaseUrl, DemoMode.ApiKey, TicketAssigneeFilter.All, TicketStatusFilterKind.Closed, cancellationToken: ct);

        Assert.True(myOpen.Count >= 5);
        Assert.All(myOpen, issue => Assert.Equal(DemoRedmineApiClient.DemoUserId, issue.Assigned_To?.Id));
        Assert.All(myOpen, issue => Assert.False(issue.Status?.Is_Closed));
        Assert.All(unassigned, issue => Assert.Null(issue.Assigned_To));
        Assert.NotEmpty(unassigned);
        Assert.All(closed, issue => Assert.True(issue.Status?.Is_Closed));
        Assert.NotEmpty(closed);
    }

    [Fact]
    public async Task Sample_time_entries_cover_past_working_days_and_part_of_today()
    {
        var demo = new DemoRedmineApiClient(Today);

        var entries = await demo.GetAllMyTimeEntriesAsync(DemoMode.BaseUrl, DemoMode.ApiKey, Today.AddDays(-30), Today, CancellationToken.None);

        var days = entries.Select(e => RedmineDates.TryParseSpentOn(e.Spent_On)!.Value).Distinct().ToList();
        Assert.Equal(11, days.Count);
        Assert.DoesNotContain(days, d => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
        Assert.Equal(2.5, entries.Where(e => e.Spent_On == RedmineDates.FormatSpentOn(Today)).Sum(e => e.Hours));
        Assert.All(entries, e => Assert.False(string.IsNullOrEmpty(e.Issue?.Subject)));
        Assert.All(entries, e => Assert.False(string.IsNullOrEmpty(e.Activity?.Name)));
    }

    [Fact]
    public async Task Bookings_can_be_created_changed_and_deleted()
    {
        var demo = new DemoRedmineApiClient(Today);
        var ct = CancellationToken.None;
        var activity = (await demo.GetTimeEntryActivitiesAsync(DemoMode.BaseUrl, DemoMode.ApiKey, cancellationToken: ct))[0];
        var day = RedmineDates.FormatSpentOn(Today);

        using (var created = await demo.CreateTimeEntryAsync(DemoMode.BaseUrl, DemoMode.ApiKey, new TimeEntryCreateRequest
        {
            IssueId = 2018,
            Hours = 1.25,
            SpentOn = day,
            ActivityId = activity.Id,
            Comments = "Test",
        }, ct))
        {
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }

        var entry = (await demo.GetAllMyTimeEntriesAsync(DemoMode.BaseUrl, DemoMode.ApiKey, Today, Today, ct)).Single(e => e.Comments == "Test");
        Assert.Equal(2018, entry.GetIssueId());
        Assert.Equal(1.25, entry.Hours);

        using (var updated = await demo.UpdateTimeEntryAsync(DemoMode.BaseUrl, DemoMode.ApiKey, entry.Id, new TimeEntryUpdateRequest
        {
            IssueId = 2018,
            Hours = 2,
            SpentOn = day,
            ActivityId = activity.Id,
            Comments = "Test",
        }, ct))
        {
            Assert.True(updated.IsSuccessStatusCode);
        }

        Assert.Equal(2, (await demo.GetAllMyTimeEntriesAsync(DemoMode.BaseUrl, DemoMode.ApiKey, Today, Today, ct)).Single(e => e.Id == entry.Id).Hours);

        using (var deleted = await demo.DeleteTimeEntryAsync(DemoMode.BaseUrl, DemoMode.ApiKey, entry.Id, ct))
        {
            Assert.True(deleted.IsSuccessStatusCode);
        }

        Assert.DoesNotContain(await demo.GetAllMyTimeEntriesAsync(DemoMode.BaseUrl, DemoMode.ApiKey, Today, Today, ct), e => e.Id == entry.Id);
    }

    [Fact]
    public async Task Invalid_bookings_are_rejected_like_redmine_does()
    {
        var demo = new DemoRedmineApiClient(Today);

        using var response = await demo.CreateTimeEntryAsync(DemoMode.BaseUrl, DemoMode.ApiKey, new TimeEntryCreateRequest
        {
            IssueId = 999999,
            Hours = 0,
            SpentOn = RedmineDates.FormatSpentOn(Today),
            ActivityId = 9,
        }, CancellationToken.None);

        Assert.Equal(422, (int)response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(CancellationToken.None);
        Assert.Equal(
            "{\"errors\":[\"" + TextKeys.DemoValidationTicket + "\",\"" + TextKeys.DemoValidationHours + "\"]}",
            body);
    }

    [Fact]
    public async Task Demo_address_never_reaches_the_server_client()
    {
        var server = new DemoRedmineApiClient(Today);
        var demo = new DemoRedmineApiClient(Today);
        var client = new DemoAwareRedmineApiClient(server, demo);
        var ct = CancellationToken.None;

        using var response = await client.CreateTimeEntryAsync("demo", DemoMode.ApiKey, new TimeEntryCreateRequest
        {
            IssueId = 1041,
            Hours = 1,
            SpentOn = RedmineDates.FormatSpentOn(Today),
            ActivityId = 9,
            Comments = "nur Demo",
        }, ct);

        Assert.Contains(await demo.GetAllMyTimeEntriesAsync("demo", "demo", Today, Today, ct), e => e.Comments == "nur Demo");
        Assert.DoesNotContain(await server.GetAllMyTimeEntriesAsync("x", "x", Today, Today, ct), e => e.Comments == "nur Demo");
    }

    [Fact]
    public void Demo_tickets_have_no_web_link() =>
        Assert.Equal(string.Empty, RedmineLinks.BuildIssueUrl(DemoMode.BaseUrl, 1041));
}
