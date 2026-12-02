namespace EasyRedmineTool.Mobile;

using EasyRedmineTool.Core.Api;
using EasyRedmineTool.Core.Configuration;
using EasyRedmineTool.Core.Services;
using EasyRedmineTool.Core.Services.Interfaces;
using EasyRedmineTool.Core.ViewModels;
using EasyRedmineTool.Mobile.ViewModels;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

public static class MobileServiceCollectionExtensions
{
    public static IServiceCollection AddEasyRedmineToolMobile(this IServiceCollection services, IMobilePlatform platform)
    {
        // Warnings go to stdout: visible with `xcrun devicectl device process launch --console` or in Xcode.
        services.AddLogging(builder => builder
            .AddSimpleConsole(options => options.SingleLine = true)
            .SetMinimumLevel(LogLevel.Warning));
        services.AddSingleton(platform);

        // On iOS the native NSUrlSession handler is used by default; it follows network changes itself.
        services.AddHttpClient<EasyRedmineApiClient>(client => client.Timeout = TimeSpan.FromSeconds(30));
        // The built-in demo (App Store review, trying the app) answers on the device instead of a server.
        services.AddSingleton<DemoRedmineApiClient>();
        services.AddTransient<IEasyRedmineApiClient>(provider => new DemoAwareRedmineApiClient(
            provider.GetRequiredService<EasyRedmineApiClient>(),
            provider.GetRequiredService<DemoRedmineApiClient>()));

        services.AddSingleton<IConnectionTestService, ConnectionTestService>();
        services.AddSingleton<ITicketService, TicketService>();
        services.AddSingleton<ITimeEntryService, TimeEntryService>();
        services.AddSingleton<IAppSettingsService>(provider => new AppSettingsService(
            Path.Combine(platform.DataDirectory, AppConstants.SettingsFileName),
            provider.GetRequiredService<ILogger<AppSettingsService>>(),
            platform.SecretStore));

        services.AddTransient<SettingsViewModel>();
        services.AddTransient<TicketListViewModel>();
        services.AddTransient<TimeEntriesViewModel>();
        services.AddTransient<MobileShellViewModel>();

        return services;
    }
}
