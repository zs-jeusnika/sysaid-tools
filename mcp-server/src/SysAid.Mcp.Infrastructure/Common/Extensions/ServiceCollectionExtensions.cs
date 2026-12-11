using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Infrastructure.Features;
using SysAid.Mcp.Infrastructure.SysAid;
using SysAid.Mcp.Infrastructure.WebUi;

namespace SysAid.Mcp.Infrastructure.Common.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the SysAid API clients of <paramref name="mode"/>, configured from the <c>SysAid</c> configuration section.
    /// Only the selected mode's options are bound and validated.
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, SysAidMode mode)
    {
        services.TryAddSingleton(TimeProvider.System);
        return mode switch
        {
            SysAidMode.OfficialApi => services.AddOfficialApi(),
            SysAidMode.WebUi => services.AddWebUiApi(),
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown SysAid mode."),
        };
    }

    private static IServiceCollection AddOfficialApi(this IServiceCollection services)
    {
        services.AddOptions<SysAidOptions>()
            .BindConfiguration(SysAidOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<ISysAidAccessTokenProvider, SysAidAccessTokenProvider>();
        services.AddTransient<SysAidAuthorizationHandler>();

        services.AddHttpClient(SysAidAccessTokenProvider.HttpClientName, ConfigureOfficialClient);
        services.AddHttpClient<SysAidHttpClient>(ConfigureOfficialClient)
            .AddHttpMessageHandler<SysAidAuthorizationHandler>();

        services.AddTransient<IServiceRecordsApi, ServiceRecordsApi>();
        services.AddTransient<IUsersApi, UsersApi>();
        services.AddTransient<ICategoriesApi, CategoriesApi>();
        services.AddTransient<IKnowledgeBaseApi, KnowledgeBaseApi>();
        return services;
    }

    private static IServiceCollection AddWebUiApi(this IServiceCollection services)
    {
        services.AddOptions<SysAidWebUiOptions>()
            .BindConfiguration(SysAidWebUiOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.TryAddSingleton<IWebUiSessionProvider, PlaywrightWebUiSessionProvider>();
        services.AddSingleton<WebUiSessionManager>();

        // Session cookies are sent as a header per request, never kept in a cookie container; redirects (e.g. to the login) are not followed.
        services.AddHttpClient(WebUiSessionManager.SessionCheckClientName, ConfigureWebUiClient)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false })
            .RedactLoggedHeaders(_ => true);
        services.AddHttpClient<SysAidWebUiHttpClient>(ConfigureWebUiClient)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false })
            .RedactLoggedHeaders(_ => true);

        services.AddTransient<IServiceRecordsApi, WebUiServiceRecordsApi>();
        services.AddTransient<IUsersApi, WebUiUsersApi>();
        services.AddTransient<ICategoriesApi, WebUiCategoriesApi>();
        services.AddTransient<IKnowledgeBaseApi, WebUiKnowledgeBaseApi>();
        return services;
    }

    private static void ConfigureWebUiClient(IServiceProvider serviceProvider, HttpClient client)
    {
        SysAidWebUiOptions options = serviceProvider.GetRequiredService<IOptions<SysAidWebUiOptions>>().Value;
        client.BaseAddress = options.ResolveBaseUrl();
        client.Timeout = options.Timeout;
        client.DefaultRequestHeaders.Add("X-Sysaid-Origin", "admin-ui");
    }

    private static void ConfigureOfficialClient(IServiceProvider serviceProvider, HttpClient client)
    {
        SysAidOptions options = serviceProvider.GetRequiredService<IOptions<SysAidOptions>>().Value;
        client.BaseAddress = options.ResolveBaseUrl();
        client.Timeout = options.Timeout;
    }
}
