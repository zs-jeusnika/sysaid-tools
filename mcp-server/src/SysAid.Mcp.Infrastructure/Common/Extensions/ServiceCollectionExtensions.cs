using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Infrastructure.Features;
using SysAid.Mcp.Infrastructure.SysAid;

namespace SysAid.Mcp.Infrastructure.Common.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the SysAid API clients, configured from the <c>SysAid</c> configuration section.
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddOptions<SysAidOptions>()
            .BindConfiguration(SysAidOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ISysAidAccessTokenProvider, SysAidAccessTokenProvider>();
        services.AddTransient<SysAidAuthorizationHandler>();

        services.AddHttpClient(SysAidAccessTokenProvider.HttpClientName, ConfigureClient);
        services.AddHttpClient<SysAidHttpClient>(ConfigureClient)
            .AddHttpMessageHandler<SysAidAuthorizationHandler>();

        services.AddTransient<IServiceRecordsApi, ServiceRecordsApi>();
        services.AddTransient<IUsersApi, UsersApi>();
        services.AddTransient<ICategoriesApi, CategoriesApi>();
        services.AddTransient<IKnowledgeBaseApi, KnowledgeBaseApi>();

        return services;
    }

    private static void ConfigureClient(IServiceProvider serviceProvider, HttpClient client)
    {
        SysAidOptions options = serviceProvider.GetRequiredService<IOptions<SysAidOptions>>().Value;
        client.BaseAddress = options.ResolveBaseUrl();
        client.Timeout = options.Timeout;
    }
}
