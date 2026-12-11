using System.Text.Json;
using Mediator;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SysAid.Mcp.Application.Common.Extensions;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Contracts.ServiceRecords;
using SysAid.Mcp.Contracts.Users;
using SysAid.Mcp.Infrastructure.Common.Extensions;
using SysAid.Mcp.IntegrationTests.Fakes;

namespace SysAid.Mcp.IntegrationTests;

/// <summary>
/// Sends requests through the application and infrastructure layers to a fake SysAid server.
/// </summary>
public sealed class SysAidApiTests : IAsyncLifetime
{
    private FakeSysAidServer _server = null!;
    private ServiceProvider _services = null!;

    private IMediator Mediator => _services.GetRequiredService<IMediator>();

    public async Task InitializeAsync()
    {
        _server = await FakeSysAidServer.StartAsync();
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SysAid:AccountId"] = "acme",
                ["SysAid:ClientId"] = "client",
                ["SysAid:ClientSecret"] = "secret",
                ["SysAid:BaseUrl"] = _server.BaseUrl.ToString(),
            })
            .Build();
        _services = new ServiceCollection()
            .AddSingleton(configuration)
            .AddLogging()
            .AddApplicationServices()
            .AddInfrastructureServices(SysAidMode.OfficialApi)
            .BuildServiceProvider();
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await _server.DisposeAsync();
    }

    [Fact]
    public async Task ListUsers_PagedEnvelope_ExpectPageWithNextOffsetAndQuery()
    {
        _server.Respond("GET", "end-users", 200, """{"limit":2,"offset":0,"total":5,"data":[{"id":1},{"id":2}]}""");

        Result<PageDto> result = await Mediator.Send(new ListUsersQuery { Kind = UserKind.EndUser, Query = "ann lee", Limit = 2 });

        Assert.True(result.IsSuccess);
        Assert.Equal(5, result.Value.Total);
        Assert.Equal(2, result.Value.NextOffset);
        FakeSysAidServer.RecordedRequest request = Assert.Single(_server.RequestsTo("GET", "end-users"));
        Assert.Equal("?query=ann%20lee&limit=2&offset=0", request.Query);
        Assert.Equal("Bearer token-1", request.Authorization);
        Assert.Equal("acme", Assert.Single(_server.RequestsTo("POST", "access-tokens")).AccountHeader);
    }

    [Fact]
    public async Task ListServiceRecords_BareArray_ExpectFiltersSentAndMoreAfterFullPage()
    {
        _server.Respond("GET", "service-records/search", 200, """[{"id":"1"},{"id":"2"}]""");

        Result<PageDto> result = await Mediator.Send(new ListServiceRecordsQuery
        {
            SrTypes = ["Incident", "10"],
            Filters = new Dictionary<string, string> { ["status"] = "1,2" },
            Limit = 2,
            Offset = 4,
        });

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.Total);
        Assert.Equal(6, result.Value.NextOffset);
        string query = Assert.Single(_server.RequestsTo("GET", "service-records/search")).Query;
        Assert.Equal("?srType=Incident%2C10&limit=2&offset=4&status=1%2C2", query);
    }

    [Fact]
    public async Task UpdateServiceRecord_ExpectPatchWithVersion()
    {
        _server.Respond("PATCH", "service-records/42", 200, """{"id":"42"}""");

        Result<EntityDto> result = await Mediator.Send(new UpdateServiceRecordCommand
        {
            Id = 42,
            Version = 7,
            Fields = new Dictionary<string, JsonElement> { ["status"] = JsonSerializer.SerializeToElement(3) },
        });

        Assert.True(result.IsSuccess);
        using JsonDocument body = JsonDocument.Parse(Assert.Single(_server.RequestsTo("PATCH", "service-records/42")).Body);
        Assert.Equal(7, body.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(3, body.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task CreateServiceRecord_RequestUserAndCategory_ExpectUsernameAndIdSent()
    {
        _server.Respond("POST", "service-records", 201, """{"id":"43"}""");

        Result<EntityDto> result = await Mediator.Send(new CreateServiceRecordCommand
        {
            Type = "incident",
            Data = new Dictionary<string, JsonElement>
            {
                ["title"] = JsonSerializer.SerializeToElement("Printer down"),
                ["requestUser"] = JsonSerializer.SerializeToElement("jdoe"),
                ["primaryCategory"] = JsonSerializer.SerializeToElement(12),
            },
        });

        Assert.True(result.IsSuccess);
        using JsonDocument body = JsonDocument.Parse(Assert.Single(_server.RequestsTo("POST", "service-records")).Body);
        Assert.Equal("incident", body.RootElement.GetProperty("type").GetString());
        Assert.Equal("jdoe", body.RootElement.GetProperty("data").GetProperty("requestUser").GetString());
        Assert.Equal(12, body.RootElement.GetProperty("data").GetProperty("primaryCategory").GetInt32());
    }

    [Fact]
    public async Task CreateServiceRecord_CategoryName_ExpectValidationFailedAndNothingSent()
    {
        Result<EntityDto> result = await Mediator.Send(new CreateServiceRecordCommand
        {
            Type = "incident",
            Data = new Dictionary<string, JsonElement> { ["primaryCategory"] = JsonSerializer.SerializeToElement("Hardware") },
        });

        Assert.Equal(ErrorResponseCodes.ValidationFailed, result.Error?.Code);
        Assert.Contains("primaryCategory", result.Error?.Message, StringComparison.Ordinal);
        Assert.Empty(_server.RequestsTo("POST", "service-records"));
    }

    [Fact]
    public async Task UpdateServiceRecord_AssigneeUsernameAndClearedGroup_ExpectStringAndNullSent()
    {
        _server.Respond("PATCH", "service-records/42", 200, """{"id":"42"}""");

        await Mediator.Send(new UpdateServiceRecordCommand
        {
            Id = 42,
            Version = 2,
            Fields = new Dictionary<string, JsonElement>
            {
                ["assignee"] = JsonSerializer.SerializeToElement("asmith"),
                ["assignedGroup"] = JsonSerializer.SerializeToElement<string?>(null),
            },
        });

        using JsonDocument body = JsonDocument.Parse(Assert.Single(_server.RequestsTo("PATCH", "service-records/42")).Body);
        Assert.Equal("asmith", body.RootElement.GetProperty("assignee").GetString());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("assignedGroup").ValueKind);
    }

    [Fact]
    public async Task GetUser_TokenRejectedOnce_ExpectRefreshAndRetry()
    {
        _server.Respond("GET", "agents/5", 401, """{"statusCode":401,"message":"Token expired"}""")
            .Respond("GET", "agents/5", 200, """{"id":5,"version":3}""");

        Result<EntityDto> result = await Mediator.Send(new GetUserQuery { Kind = UserKind.Agent, Id = 5 });

        Assert.True(result.IsSuccess);
        Assert.Equal(["Bearer token-1", "Bearer token-2"], _server.RequestsTo("GET", "agents/5").Select(request => request.Authorization));
    }

    [Fact]
    public async Task CallsInSequence_ExpectTokenReused()
    {
        _server.Respond("GET", "categories", 200, """{"data":[]}""");

        await Mediator.Send(new Contracts.Categories.GetCategoriesQuery());
        await Mediator.Send(new Contracts.Categories.GetCategoriesQuery());

        Assert.Single(_server.RequestsTo("POST", "access-tokens"));
    }

    [Theory]
    [InlineData(403, ErrorResponseCodes.PermissionDenied)]
    [InlineData(404, ErrorResponseCodes.ResourceNotFound)]
    [InlineData(409, ErrorResponseCodes.ResourceConflict)]
    [InlineData(429, ErrorResponseCodes.LimitReached)]
    [InlineData(503, ErrorResponseCodes.UpstreamUnavailable)]
    public async Task AddNote_SysAidError_ExpectMappedCodeWithSysAidMessage(int status, string code)
    {
        _server.Respond("POST", "service-records/9/note", status, $$"""{"statusCode":{{status}},"message":"SysAid says no"}""");

        Result<EntityDto> result = await Mediator.Send(new AddServiceRecordNoteCommand { Id = 9, Body = "Hello" });

        Assert.Equal(code, result.Error?.Code);
        Assert.Contains("SysAid says no", result.Error?.MoreInformation, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnyCall_CredentialsRejected_ExpectAuthenticationFailed()
    {
        _server.Respond("POST", "access-tokens", 401, """{"statusCode":401,"message":"Invalid credentials"}""");

        Result<EntityDto> result = await Mediator.Send(new GetServiceRecordQuery { Id = 1 });

        Assert.Equal(ErrorResponseCodes.AuthenticationFailed, result.Error?.Code);
        Assert.Empty(_server.RequestsTo("GET", "service-records/1"));
    }
}
