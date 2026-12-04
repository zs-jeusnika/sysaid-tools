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

    private readonly WebApplication _app;
    private readonly ConcurrentDictionary<string, ConcurrentQueue<FakeResponse>> _responses = new();
    private int _tokenCount;

    private FakeSysAidServer(WebApplication app)
    {
        _app = app;
        _app.Run(HandleAsync);
    }

    public ConcurrentQueue<RecordedRequest> Requests { get; } = new();

    public Uri BaseUrl { get; private set; } = null!;

    public static async Task<FakeSysAidServer> StartAsync()
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var server = new FakeSysAidServer(builder.Build());
        await server._app.StartAsync();
        string address = server._app.Services.GetRequiredService<IServer>().Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.First();
        server.BaseUrl = new Uri(address + ApiPrefix);
        return server;
    }

    /// <summary>
    /// Queues a response for <paramref name="method"/> and <paramref name="path"/> (relative to the API prefix). The last one repeats.
    /// </summary>
    public FakeSysAidServer Respond(string method, string path, int status, string? json = null)
    {
        _responses.GetOrAdd(Key(method, path), _ => new ConcurrentQueue<FakeResponse>()).Enqueue(new FakeResponse(status, json));
        return this;
    }

    public RecordedRequest[] RequestsTo(string method, string path)
        => Requests.Where(request => request.Method == method && request.Path == path).ToArray();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static string Key(string method, string path) => $"{method} {path}";

    private async Task HandleAsync(HttpContext context)
    {
        string path = context.Request.Path.Value!.Substring(ApiPrefix.Length);
        using var reader = new StreamReader(context.Request.Body);
        string body = await reader.ReadToEndAsync();
        Requests.Enqueue(new RecordedRequest(
            context.Request.Method,
            path,
            context.Request.QueryString.Value ?? string.Empty,
            body,
            context.Request.Headers.Authorization.ToString(),
            context.Request.Headers["x-sysaid-accountid"].ToString()));

        FakeResponse response = NextResponse(context.Request.Method, path)
            ?? (path == "access-tokens"
                ? new FakeResponse(200, $$"""{"token":"token-{{Interlocked.Increment(ref _tokenCount)}}","tokenType":"Bearer","expiresIn":3600}""")
                : new FakeResponse(404, """{"statusCode":404,"message":"Not found"}"""));

        context.Response.StatusCode = response.Status;
        if (response.Json is not null)
        {
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(response.Json);
        }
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

    public sealed record RecordedRequest(string Method, string Path, string Query, string Body, string Authorization, string AccountHeader);

    private sealed record FakeResponse(int Status, string? Json);
}
