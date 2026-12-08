using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace SysAid.Mcp.IntegrationTests.Fakes;

/// <summary>
/// A local stand-in for the SysAid API that records requests and answers with queued responses.
/// </summary>
public sealed class FakeSysAidServer : IAsyncDisposable
{
    public const string ApiPrefix = "/connect/v1/";

    public const string WebUiPrefix = "/spaces/api/";

    private readonly WebApplication _app;
    private readonly string _prefix;
    private readonly ConcurrentDictionary<string, ConcurrentQueue<FakeResponse>> _responses = new();
    private readonly CancellationTokenSource _stopping = new();
    private readonly ConcurrentDictionary<string, (string Html, bool SetsCookie, int Status)> _pages = new();
    private int _tokenCount;

    private FakeSysAidServer(WebApplication app, string prefix)
    {
        _app = app;
        _prefix = prefix;
        _app.Run(HandleAsync);
    }

    public ConcurrentQueue<RecordedRequest> Requests { get; } = new();

    public Uri BaseUrl { get; private set; } = null!;

    public Uri Origin { get; private set; } = null!;

    /// <summary>The page served outside the API prefix; by default it sets a session cookie as if signed in.</summary>
    public string SignInPage { get; set; } = "<html><body>Signed in</body></html>";

    public bool SignInPageSetsCookie { get; set; } = true;

    public bool StallSignInPage { get; set; }

    /// <summary>
    /// Starts the fake on a free local port, answering under <paramref name="prefix"/>: the official API's or the web UI API's.
    /// </summary>
    public static async Task<FakeSysAidServer> StartAsync(string prefix = ApiPrefix)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var server = new FakeSysAidServer(builder.Build(), prefix);
        await server._app.StartAsync();
        string address = server._app.Services.GetRequiredService<IServer>().Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.First();
        server.Origin = new Uri(address);
        server.BaseUrl = new Uri(address + prefix);
        return server;
    }

    /// <summary>
    /// Serves <paramref name="html"/> at <paramref name="path"/> outside the API, e.g. an identity provider page.
    /// </summary>
    public FakeSysAidServer ServePage(string path, string html, bool setsCookie = false, int status = 200)
    {
        _pages[path] = (html, setsCookie, status);
        return this;
    }

    /// <summary>
    /// Queues a response for <paramref name="method"/> and <paramref name="path"/> (relative to the API prefix). The last one repeats.
    /// </summary>
    public FakeSysAidServer Respond(string method, string path, int status, string? json = null, string contentType = "application/json")
    {
        _responses.GetOrAdd(Key(method, path), _ => new ConcurrentQueue<FakeResponse>()).Enqueue(new FakeResponse(status, json, contentType));
        return this;
    }

    /// <summary>
    /// Never answers <paramref name="method"/> <paramref name="path"/>, like a hung server.
    /// </summary>
    public FakeSysAidServer Stall(string method, string path)
    {
        _responses.GetOrAdd(Key(method, path), _ => new ConcurrentQueue<FakeResponse>()).Enqueue(new FakeResponse(0, null, string.Empty, Stall: true));
        return this;
    }

    public RecordedRequest[] RequestsTo(string method, string path)
        => Requests.Where(request => request.Method == method && request.Path == path).ToArray();

    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync();
        await _app.DisposeAsync();
        _stopping.Dispose();
    }

    private static string Key(string method, string path) => $"{method} {path}";

    private async Task HandleAsync(HttpContext context)
    {
        // Outside the API: a stand-in sign-in page, for the opt-in browser tests.
        if (!context.Request.Path.StartsWithSegments(_prefix.TrimEnd('/'), StringComparison.Ordinal))
        {
            if (StallSignInPage)
            {
                await StallAsync(context);
                return;
            }

            (string html, bool setsCookie, int status) = _pages.TryGetValue(context.Request.Path.Value!, out var page) ? page : (SignInPage, SignInPageSetsCookie, 200);
            context.Response.StatusCode = status;
            if (setsCookie)
            {
                context.Response.Headers.SetCookie = "SESSION=browser-test; Path=/; HttpOnly";
            }

            context.Response.ContentType = "text/html";
            await context.Response.WriteAsync(html);
            return;
        }

        string path = context.Request.Path.Value!.Substring(_prefix.Length);
        using var reader = new StreamReader(context.Request.Body);
        string body = await reader.ReadToEndAsync();
        Requests.Enqueue(new RecordedRequest(
            context.Request.Method,
            path,
            context.Request.QueryString.Value ?? string.Empty,
            body,
            context.Request.Headers.Authorization.ToString(),
            context.Request.Headers["x-sysaid-accountid"].ToString(),
            context.Request.Headers.Cookie.ToString(),
            context.Request.Headers["X-Sysaid-Origin"].ToString()));

        FakeResponse response = NextResponse(context.Request.Method, path)
            ?? path switch
            {
                "access-tokens" => new FakeResponse(200, $$"""{"token":"token-{{Interlocked.Increment(ref _tokenCount)}}","tokenType":"Bearer","expiresIn":3600}""", "application/json"),
                "authentication/isAuthenticated" => new FakeResponse(200, "true", "application/json"),
                _ => new FakeResponse(404, """{"statusCode":404,"message":"Not found"}""", "application/json"),
            };

        if (response.Stall)
        {
            await StallAsync(context);
            return;
        }

        context.Response.StatusCode = response.Status;
        if (response.Json is not null)
        {
            context.Response.ContentType = response.ContentType;
            await context.Response.WriteAsync(response.Json);
        }
    }

    private async Task StallAsync(HttpContext context)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, _stopping.Token);
        await Task.Delay(Timeout.Infinite, stop.Token).ContinueWith(_ => { }, TaskScheduler.Default);
    }

    private FakeResponse? NextResponse(string method, string path)
    {
        if (!_responses.TryGetValue(Key(method, path), out ConcurrentQueue<FakeResponse>? queue))
        {
            return null;
        }

        if (queue.Count > 1 && queue.TryDequeue(out FakeResponse? next))
        {
            return next;
        }

        return queue.TryPeek(out FakeResponse? last) ? last : null;
    }

    public sealed record RecordedRequest(string Method, string Path, string Query, string Body, string Authorization, string AccountHeader, string Cookie, string OriginHeader);

    private sealed record FakeResponse(int Status, string? Json, string ContentType, bool Stall = false);
}
