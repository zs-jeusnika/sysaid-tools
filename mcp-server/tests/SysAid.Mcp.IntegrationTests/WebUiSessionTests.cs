using Mediator;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SysAid.Mcp.Application.Common.Extensions;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Categories;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Infrastructure.Common.Extensions;
using SysAid.Mcp.Infrastructure.WebUi;
using SysAid.Mcp.IntegrationTests.Fakes;

namespace SysAid.Mcp.IntegrationTests;

/// <summary>
/// The WebUi session flow with a fake browser: silent sign-in, renewal, interactive sign-in and its timeout.
/// </summary>
public sealed class WebUiSessionTests : IAsyncLifetime
{
    private const string Categories = """{"values":[]}""";

    private readonly FakeWebUiSessionProvider _browser = new("SESSION=first");
    private FakeSysAidServer _server = null!;
    private ServiceProvider _services = null!;

    private IMediator Mediator => _services.GetRequiredService<IMediator>();

    public async Task InitializeAsync()
    {
        _server = await FakeSysAidServer.StartAsync(FakeSysAidServer.WebUiPrefix);
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SysAid:WebUi:Origin"] = _server.Origin.ToString(),
                ["SysAid:WebUi:SignInWait"] = "00:00:00.200",
            })
            .Build();
        _services = new ServiceCollection()
            .AddSingleton(configuration)
            .AddLogging()
            .AddApplicationServices()
            .AddInfrastructureServices(SysAidMode.WebUi)
            .Replace(ServiceDescriptor.Singleton<IWebUiSessionProvider>(_browser))
            .BuildServiceProvider();
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await _server.DisposeAsync();
    }

    [Fact]
    public async Task NoSession_ExpectSilentSignInCheckedOnceThenReused()
    {
        _server.Respond("GET", "category/dictionary", 200, Categories);

        Assert.True((await Mediator.Send(new GetCategoriesQuery())).IsSuccess);
        Assert.True((await Mediator.Send(new GetCategoriesQuery())).IsSuccess);

        Assert.Equal(1, _browser.SilentCalls);
        Assert.Single(_server.RequestsTo("GET", "authentication/isAuthenticated"));
        Assert.All(_server.RequestsTo("GET", "category/dictionary"), request => Assert.Equal("SESSION=first", request.Cookie));
        Assert.All(_server.Requests, request => Assert.Equal("admin-ui", request.OriginHeader));
    }

    [Fact]
    public async Task SessionExpired_ExpectSilentRenewalAndRetry()
    {
        _browser.ClearSilent().SilentlyReturn("SESSION=first").SilentlyReturn("SESSION=second");
        _server.Respond("GET", "category/dictionary", 401).Respond("GET", "category/dictionary", 200, Categories);

        Result<EntityDto> result = await Mediator.Send(new GetCategoriesQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(2, _browser.SilentCalls);
        Assert.Equal(["SESSION=first", "SESSION=second"], _server.RequestsTo("GET", "category/dictionary").Select(request => request.Cookie));
    }

    [Fact]
    public async Task SessionRejectedAfterRenewal_ExpectSignInRequiredAfterOneRetry()
    {
        _server.Respond("GET", "category/dictionary", 302);

        Result<EntityDto> result = await Mediator.Send(new GetCategoriesQuery());

        Assert.Equal(ErrorResponseCodes.SignInRequired, result.Error?.Code);
        Assert.Equal(2, _server.RequestsTo("GET", "category/dictionary").Length);
    }

    [Fact]
    public async Task InteractiveNeeded_ExpectSignInRequiredWithinWaitThenSessionOnceUserSignedIn()
    {
        _browser.ClearSilent().SilentlyReturn(FakeWebUiSessionProvider.SignInRequired());
        _server.Respond("GET", "category/dictionary", 200, Categories);

        Result<EntityDto> pending = await Mediator.Send(new GetCategoriesQuery());
        Result<EntityDto> stillPending = await Mediator.Send(new GetCategoriesQuery());
        _browser.Interactive.SetResult(Result.Success(new WebUiSession("SESSION=interactive")));
        Result<EntityDto> signedIn = await Mediator.Send(new GetCategoriesQuery());

        Assert.Equal(ErrorResponseCodes.SignInRequired, pending.Error?.Code);
        Assert.Contains("browser window", pending.Error?.Message, StringComparison.Ordinal);
        Assert.Equal(ErrorResponseCodes.SignInRequired, stillPending.Error?.Code);
        Assert.True(signedIn.IsSuccess);
        Assert.Equal(1, _browser.SilentCalls);
        Assert.Equal(1, _browser.InteractiveCalls);
        Assert.Equal("SESSION=interactive", Assert.Single(_server.RequestsTo("GET", "category/dictionary")).Cookie);
    }

    [Fact]
    public async Task ExpiredThenInteractiveNeeded_ExpectSignInRequired()
    {
        _browser.ClearSilent().SilentlyReturn("SESSION=first").SilentlyReturn(FakeWebUiSessionProvider.SignInRequired());
        _server.Respond("GET", "category/dictionary", 401);

        Result<EntityDto> result = await Mediator.Send(new GetCategoriesQuery());

        Assert.Equal(ErrorResponseCodes.SignInRequired, result.Error?.Code);
        Assert.Contains("browser window", result.Error?.Message, StringComparison.Ordinal);
        Assert.Equal(1, _browser.InteractiveCalls);
    }

    [Fact]
    public async Task InteractiveTimedOut_ExpectItsMessageThenNewAttempt()
    {
        _browser.ClearSilent().SilentlyReturn(FakeWebUiSessionProvider.SignInRequired());
        _browser.Interactive.SetResult(Result.Failure<WebUiSession>(ErrorResponseCodes.SignInRequired, "The SysAid sign-in was not completed in time."));

        Result<EntityDto> timedOut = await Mediator.Send(new GetCategoriesQuery());
        _browser.ResetInteractive();
        Result<EntityDto> next = await Mediator.Send(new GetCategoriesQuery());

        Assert.Equal("The SysAid sign-in was not completed in time.", timedOut.Error?.Message);
        Assert.Equal(ErrorResponseCodes.SignInRequired, next.Error?.Code);
        Assert.Equal(2, _browser.SilentCalls);
        Assert.Equal(2, _browser.InteractiveCalls);
    }

    [Fact]
    public async Task SilentSessionNotAuthenticated_ExpectInteractiveSignIn()
    {
        _server.Respond("GET", "authentication/isAuthenticated", 200, "false");

        Result<EntityDto> result = await Mediator.Send(new GetCategoriesQuery());

        Assert.Equal(ErrorResponseCodes.SignInRequired, result.Error?.Code);
        Assert.Equal(1, _browser.InteractiveCalls);
        Assert.Empty(_server.RequestsTo("GET", "category/dictionary"));
    }

    [Fact]
    public async Task ConcurrentCalls_ExpectOneSignIn()
    {
        var release = new TaskCompletionSource();
        _browser.ClearSilent().SilentlyReturn(async () =>
        {
            await release.Task;
            return Result.Success(new WebUiSession("SESSION=first"));
        });
        _server.Respond("GET", "category/dictionary", 200, Categories);

        Task<Result<EntityDto>>[] calls = [.. Enumerable.Range(0, 3).Select(_ => Mediator.Send(new GetCategoriesQuery()).AsTask())];
        await Task.Delay(100);
        release.SetResult();
        Result<EntityDto>[] results = await Task.WhenAll(calls);

        Assert.All(results, result => Assert.True(result.IsSuccess));
        Assert.Equal(1, _browser.SilentCalls);
    }

    [Fact]
    public async Task NoBrowser_ExpectBrowserUnavailable()
    {
        _browser.ClearSilent().SilentlyReturn(Result.Failure<WebUiSession>(ErrorResponseCodes.BrowserUnavailable, "No browser could be started."));

        Result<EntityDto> result = await Mediator.Send(new GetCategoriesQuery());

        Assert.Equal(ErrorResponseCodes.BrowserUnavailable, result.Error?.Code);
        Assert.Equal(0, _browser.InteractiveCalls);
    }
}
