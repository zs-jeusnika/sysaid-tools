using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moq;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Infrastructure.SysAid;

namespace SysAid.Mcp.Application.UnitTests.Infrastructure;

public sealed class SysAidAccessTokenProviderTests : IDisposable
{
    private const string ClientSecret = "secret-value-123";

    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2025-01-01T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
    private readonly StubHandler _handler = new();
    private readonly RecordingLogger _logger = new();
    private readonly SysAidAccessTokenProvider _provider;

    public SysAidAccessTokenProviderTests()
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(SysAidAccessTokenProvider.HttpClientName)).Returns(() => new HttpClient(_handler, disposeHandler: false));
        var options = Options.Create(new SysAidOptions { AccountId = "acme", ClientId = "client", ClientSecret = ClientSecret });
        _provider = new SysAidAccessTokenProvider(factory.Object, options, _time, _logger);
    }

    [Fact]
    public async Task GetTokenAsync_CalledTwice_ExpectOneTokenRequest()
    {
        string first = await _provider.GetTokenAsync(CancellationToken.None);
        string second = await _provider.GetTokenAsync(CancellationToken.None);

        Assert.Equal(first, second);
        Assert.Equal(1, _handler.Calls);
        Assert.Equal("https://acme.sysaidit.com/connect/v1/access-tokens", _handler.LastRequestUri);
        Assert.Contains(ClientSecret, _handler.LastBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetTokenAsync_NearExpiry_ExpectNewToken()
    {
        string first = await _provider.GetTokenAsync(CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(3600 - 59));
        string second = await _provider.GetTokenAsync(CancellationToken.None);

        Assert.NotEqual(first, second);
        Assert.Equal(2, _handler.Calls);
    }

    [Fact]
    public async Task GetTokenAsync_AfterInvalidate_ExpectNewToken()
    {
        string first = await _provider.GetTokenAsync(CancellationToken.None);
        _provider.Invalidate(first);
        string second = await _provider.GetTokenAsync(CancellationToken.None);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task GetTokenAsync_CredentialsRejected_ExpectAuthenticationFailedWithoutSecret()
    {
        _handler.Status = HttpStatusCode.Unauthorized;

        SysAidAccessTokenException exception = await Assert.ThrowsAsync<SysAidAccessTokenException>(() => _provider.GetTokenAsync(CancellationToken.None).AsTask());

        Assert.Equal(ErrorResponseCodes.AuthenticationFailed, exception.Code);
        Assert.DoesNotContain(ClientSecret, exception.Message, StringComparison.Ordinal);
        Assert.NotEmpty(_logger.Messages);
        Assert.All(_logger.Messages, message => Assert.DoesNotContain(ClientSecret, message, StringComparison.Ordinal));
    }

    public void Dispose()
    {
        _provider.Dispose();
        _handler.Dispose();
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public int Calls { get; private set; }

        public string? LastRequestUri { get; private set; }

        public string LastBody { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            LastRequestUri = request.RequestUri?.ToString();
            LastBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            string body = Status == HttpStatusCode.OK
                ? $$"""{"token":"token-{{Calls}}","tokenType":"Bearer","expiresIn":3600}"""
                : """{"statusCode":401,"message":"Invalid client credentials"}""";
            return new HttpResponseMessage(Status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class RecordingLogger : ILogger<SysAidAccessTokenProvider>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }
}
