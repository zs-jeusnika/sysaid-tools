using System.Text.Json;
using Mediator;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SysAid.Mcp.Application.Common.Extensions;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Categories;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.KnowledgeBase;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Contracts.ServiceRecords;
using SysAid.Mcp.Contracts.Users;
using SysAid.Mcp.Infrastructure.Common.Extensions;
using SysAid.Mcp.Infrastructure.WebUi;
using SysAid.Mcp.IntegrationTests.Fakes;

namespace SysAid.Mcp.IntegrationTests;

/// <summary>
/// Sends requests through the application and infrastructure layers in WebUi mode to a fake SysAid web UI API.
/// </summary>
public sealed class WebUiApiTests : IAsyncLifetime
{
    private const string Cookie = "SESSION=s3cret-session; SERVERID=node1; TRACE=abc123def4";

    private readonly RecordingLoggerProvider _logs = new();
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
            })
            .Build();
        _services = new ServiceCollection()
            .AddSingleton(configuration)
            .AddLogging(logging => logging.AddProvider(_logs).SetMinimumLevel(LogLevel.Trace))
            .AddApplicationServices()
            .AddInfrastructureServices(SysAidMode.WebUi)
            .Replace(ServiceDescriptor.Singleton<IWebUiSessionProvider>(new FakeWebUiSessionProvider(Cookie)))
            .BuildServiceProvider();
    }

    public async Task DisposeAsync()
    {
        await _services.DisposeAsync();
        await _server.DisposeAsync();
    }

    [Fact]
    public async Task ListServiceRecords_ExpectSearchBodyStatusClassOverStatusAndFlattenedRows()
    {
        const string rows = """
            {"serviceRequests":[[{"field":"id","value":7},{"field":"status","value":5,"valueCaption":"In Progress"},{"field":"assignee","value":"DOMAIN\\jdoe","valueCaption":"DOMAIN\\jdoe"}]],
             "count":1,"countTotal":3}
            """;
        _server.Respond("POST", "sr/_search", 200, rows);

        Result<PageDto> result = await Mediator.Send(new ListServiceRecordsQuery
        {
            Query = "vpn",
            SrTypes = ["Incident", "10"],
            StatusClass = "open",
            Filters = new Dictionary<string, string> { ["assignee"] = "DOMAIN\\jdoe,none", ["status"] = "1" },
            Limit = 1,
        });

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.Total);
        Assert.Equal(1, result.Value.NextOffset);
        Assert.Equal("""[{"id":7,"status":5,"statusCaption":"In Progress","assignee":"DOMAIN\\jdoe"}]""", result.Value.Items.GetRawText());

        FakeSysAidServer.RecordedRequest request = Assert.Single(_server.RequestsTo("POST", "sr/_search"));
        Assert.Equal(Cookie, request.Cookie);
        Assert.Equal("admin-ui", request.OriginHeader);
        Assert.Empty(request.Authorization);
        using JsonDocument body = JsonDocument.Parse(request.Body);
        Assert.Equal(0, body.RootElement.GetProperty("from").GetInt32());
        Assert.Equal(5, body.RootElement.GetProperty("columnConfiguration").GetArrayLength());
        Assert.Equal("""[{"colId":"id","sort":"desc","sortIndex":0}]""", body.RootElement.GetProperty("sorts").GetRawText());
        Assert.Equal(
            """[{"type":"search","values":["vpn"]},{"type":"equals","values":["1","10"],"field":"srType"},"""
            + """{"type":"equals","values":[],"field":"status","fieldType":{"id":6,"typeName":"select"},"valueClasses":["0"],"customColumn":false},"""
            + """{"type":"equals","values":["DOMAIN\\jdoe","none"],"field":"assignee","fieldType":{"id":6,"typeName":"set"},"customColumn":false}]""",
            body.RootElement.GetProperty("filters").GetRawText());
    }

    [Fact]
    public async Task ListServiceRecords_UnknownFilter_ExpectNotSupportedAndNothingSent()
    {
        Result<PageDto> result = await Mediator.Send(new ListServiceRecordsQuery { Filters = new Dictionary<string, string> { ["priority"] = "1" } });

        Assert.Equal(ErrorResponseCodes.NotSupported, result.Error?.Code);
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task UpdateServiceRecord_ExpectPermissionLockPatchUnlock()
    {
        RespondEditable(version: 4);
        _server.Respond("PATCH", "sr", 200, """{"numOfFieldsChanged":2,"sr":{"id":42,"version":5}}""");

        Result<EntityDto> result = await Mediator.Send(new UpdateServiceRecordCommand
        {
            Id = 42,
            Version = 4,
            Fields = new Dictionary<string, JsonElement>
            {
                ["description"] = JsonSerializer.SerializeToElement("a < b\nnext"),
                ["assignee"] = JsonSerializer.SerializeToElement<string?>(null),
            },
        });

        Assert.True(result.IsSuccess);
        Assert.Equal(5, result.Value.Data.GetProperty("version").GetInt32());
        Assert.Equal(
            ["GET authentication/isAuthenticated", "GET permission/ticket/edit/42", "GET authentication/users/me", "POST lockTicket", "GET sr/42", "PATCH sr", "POST unlockTicket"],
            _server.Requests.Select(request => $"{request.Method} {request.Path}"));
        Assert.Equal(
            """{"id":42,"requestParams":{"description":"\u003Cp dir=\u0022ltr\u0022\u003Ea \u0026lt; b\u003Cbr\u003Enext\u003C/p\u003E","assignee":"none"}}""",
            Assert.Single(_server.RequestsTo("PATCH", "sr")).Body);
        Assert.Equal("""{"username":"DOMAIN\\jdoe","srId":42,"queueLocking":false}""", Assert.Single(_server.RequestsTo("POST", "unlockTicket")).Body);
    }

    [Fact]
    public async Task UpdateServiceRecord_NoEditPermission_ExpectPermissionDeniedAndNoLock()
    {
        _server.Respond("GET", "permission/ticket/edit/42", 200, "false");

        Result<EntityDto> result = await Mediator.Send(StatusUpdate(version: 4));

        Assert.Equal(ErrorResponseCodes.PermissionDenied, result.Error?.Code);
        Assert.Empty(_server.RequestsTo("POST", "lockTicket"));
    }

    [Fact]
    public async Task UpdateServiceRecord_StaleVersion_ExpectConflictNoPatchAndUnlock()
    {
        RespondEditable(version: 6);

        Result<EntityDto> result = await Mediator.Send(StatusUpdate(version: 4));

        Assert.Equal(ErrorResponseCodes.ResourceConflict, result.Error?.Code);
        Assert.Equal("The record changed since it was read. Read it again and retry with its current version.", result.Error?.Message);
        Assert.Empty(_server.RequestsTo("PATCH", "sr"));
        Assert.Single(_server.RequestsTo("POST", "unlockTicket"));
    }

    [Theory]
    [InlineData("\"4\"")]
    [InlineData("null")]
    [InlineData("4.5")]
    [InlineData("123456789012345678901234567890")]
    public async Task UpdateServiceRecord_MalformedVersion_ExpectFixedConflictAndUnlock(string version)
    {
        RespondEditable(version);

        Result<EntityDto> result = await Mediator.Send(StatusUpdate(version: 4));

        Assert.Equal(ErrorResponseCodes.ResourceConflict, result.Error?.Code);
        Assert.Equal("The record changed since it was read. Read it again and retry with its current version.", result.Error?.Message);
        Assert.Empty(_server.RequestsTo("PATCH", "sr"));
        Assert.Single(_server.RequestsTo("POST", "unlockTicket"));
    }

    [Fact]
    public async Task UpdateServiceRecord_LockedByOther_ExpectConflictNamingHolder()
    {
        _server.Respond("GET", "permission/ticket/edit/42", 200, "true")
            .Respond("GET", "authentication/users/me", 200, """{"sysaidUser":{"userName":"DOMAIN\\jdoe"}}""")
            .Respond("POST", "lockTicket", 200, """{"status":false,"lockingUsername":"DOMAIN\\other"}""");

        Result<EntityDto> result = await Mediator.Send(StatusUpdate(version: 4));

        Assert.Equal(ErrorResponseCodes.ResourceConflict, result.Error?.Code);
        Assert.Contains("DOMAIN\\other", result.Error?.Message, StringComparison.Ordinal);
        Assert.Empty(_server.RequestsTo("PATCH", "sr"));
        Assert.Empty(_server.RequestsTo("POST", "unlockTicket"));
    }

    [Fact]
    public async Task UpdateServiceRecord_NotIncident_ExpectNotSupported()
    {
        RespondEditable(version: 4, srType: 10);

        Result<EntityDto> result = await Mediator.Send(StatusUpdate(version: 4));

        Assert.Equal(ErrorResponseCodes.NotSupported, result.Error?.Code);
        Assert.Empty(_server.RequestsTo("PATCH", "sr"));
    }

    [Fact]
    public async Task AddNote_ExpectHtmlNoteWithRecordTypeAndUnlock()
    {
        RespondEditable(version: 4);
        _server.Respond("POST", "notes", 200, """{"note":{"id":9,"srId":42},"statusAfterNoteApplied":false}""");

        Result<EntityDto> result = await Mediator.Send(new AddServiceRecordNoteCommand { Id = 42, Body = "Done", ShareWithRequester = true });

        Assert.True(result.IsSuccess);
        Assert.Equal(9, result.Value.Data.GetProperty("id").GetInt32());
        using JsonDocument body = JsonDocument.Parse(Assert.Single(_server.RequestsTo("POST", "notes")).Body);
        Assert.Equal(1, body.RootElement.GetProperty("srType").GetInt32());
        Assert.Equal("<div><p dir=\"ltr\">Done</p></div>", body.RootElement.GetProperty("noteText").GetString());
        Assert.True(body.RootElement.GetProperty("shareWithReqUser").GetBoolean());
        Assert.Single(_server.RequestsTo("POST", "unlockTicket"));
    }

    [Fact]
    public async Task CreateServiceRecord_ExpectDefaultTemplateAndRichTextDescription()
    {
        _server.Respond("GET", "permission/ticket/create/1", 200, "true")
            .Respond("GET", "sr/incident/default_ticket_template", 200, """{"id":77,"name":"Default Incident Template"}""")
            .Respond("POST", "sr", 200, """{"sr":{"id":100}}""");

        Result<EntityDto> result = await Mediator.Send(new CreateServiceRecordCommand
        {
            Type = "incident",
            Data = new Dictionary<string, JsonElement>
            {
                ["title"] = JsonSerializer.SerializeToElement("VPN down"),
                ["description"] = JsonSerializer.SerializeToElement("No VPN"),
                ["primaryCategory"] = JsonSerializer.SerializeToElement(12),
                ["secondaryCategory"] = JsonSerializer.SerializeToElement(13),
                ["thirdLevelCategory"] = JsonSerializer.SerializeToElement(14),
                ["requestUser"] = JsonSerializer.SerializeToElement("DOMAIN\\jdoe"),
            },
        });

        Assert.True(result.IsSuccess);
        Assert.Equal(100, result.Value.Data.GetProperty("id").GetInt32());
        Assert.Equal("?source=ticket", Assert.Single(_server.RequestsTo("GET", "sr/incident/default_ticket_template")).Query);
        using JsonDocument body = JsonDocument.Parse(Assert.Single(_server.RequestsTo("POST", "sr")).Body);
        Assert.Equal(77, body.RootElement.GetProperty("ticketTemplateId").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("srType").GetInt32());
        Assert.Equal(12, body.RootElement.GetProperty("primaryCategory").GetInt32());
        Assert.Equal(14, body.RootElement.GetProperty("thirdLevelCategory").GetInt32());
        Assert.False(body.RootElement.TryGetProperty("description", out _));
        JsonElement richText = Assert.Single(body.RootElement.GetProperty("richTextFields").EnumerateArray());
        Assert.Equal("description", richText.GetProperty("columnName").GetString());
        Assert.Contains("No VPN", richText.GetProperty("jsonContent").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateServiceRecord_PrimaryCategoryOnly_ExpectValidationFailedAndNothingSent()
    {
        Result<EntityDto> result = await Mediator.Send(new CreateServiceRecordCommand
        {
            Type = "incident",
            Data = new Dictionary<string, JsonElement> { ["primaryCategory"] = JsonSerializer.SerializeToElement(12) },
        });

        Assert.Equal(ErrorResponseCodes.ValidationFailed, result.Error?.Code);
        Assert.Contains("secondaryCategory", result.Error?.Message, StringComparison.Ordinal);
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task CreateServiceRecord_Request_ExpectNotSupportedAndNothingSent()
    {
        Result<EntityDto> result = await Mediator.Send(new CreateServiceRecordCommand
        {
            Type = "request",
            Data = new Dictionary<string, JsonElement> { ["primaryCategory"] = JsonSerializer.SerializeToElement(12) },
        });

        Assert.Equal(ErrorResponseCodes.NotSupported, result.Error?.Code);
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task ListAgents_SecondWebUiPage_ExpectPageNumberSliceAndAgentFilter()
    {
        string users = JsonSerializer.Serialize(Enumerable.Range(50, 50).Select(id => new { id, isAdmin = "Y" }));
        _server.Respond("GET", "users/search", 200, $$"""{"searchResults":{{users}},"resultPageNumber":1,"totalPages":3,"lastPage":false}""");

        Result<PageDto> result = await Mediator.Send(new ListUsersQuery { Kind = UserKind.Agent, Query = "ann", Offset = 90, Limit = 20 });

        Assert.True(result.IsSuccess);
        Assert.Equal(10, result.Value.Items.GetArrayLength());
        Assert.Equal(90, result.Value.Items[0].GetProperty("id").GetInt32());
        Assert.Equal(100, result.Value.NextOffset);
        Assert.Equal("?calculatedUserName=ann&isAdmin=Y&resultPageNumber=1", Assert.Single(_server.RequestsTo("GET", "users/search")).Query);
    }

    [Fact]
    public async Task GetAgent_UserIsEndUser_ExpectNotFound()
    {
        _server.Respond("GET", "users/getUserById/5", 200, """{"id":5,"isAdmin":"N"}""");

        Result<EntityDto> result = await Mediator.Send(new GetUserQuery { Kind = UserKind.Agent, Id = 5 });

        Assert.Equal(ErrorResponseCodes.ResourceNotFound, result.Error?.Code);
    }

    [Fact]
    public async Task GetCategories_ExpectDictionaryPassedThrough()
    {
        _server.Respond("GET", "category/dictionary", 200, """{"values":[{"id":1,"value":"Hardware","types":[1,10]}]}""");

        Result<EntityDto> result = await Mediator.Send(new GetCategoriesQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal("Hardware", result.Value.Data.GetProperty("values")[0].GetProperty("value").GetString());
    }

    [Fact]
    public async Task UnsupportedOperations_ExpectNotSupportedAndNothingSent()
    {
        Assert.Equal(ErrorResponseCodes.NotSupported, (await Mediator.Send(new SuggestKbArticlesQuery { Query = "vpn" })).Error?.Code);
        Assert.Equal(ErrorResponseCodes.NotSupported, (await Mediator.Send(new CreateCategoryCommand { Name = "Hardware" })).Error?.Code);
        var updateAgent = new UpdateUserCommand
        {
            Kind = UserKind.Agent,
            Id = 5,
            Version = 1,
            Fields = new Dictionary<string, JsonElement> { ["jobTitle"] = JsonSerializer.SerializeToElement("Lead") },
        };
        Assert.Equal(ErrorResponseCodes.NotSupported, (await Mediator.Send(updateAgent)).Error?.Code);
        Assert.Empty(_server.Requests);
    }

    [Theory]
    [InlineData(500, """{"message":"Internal server error (reference 0f8fad5b-d9cb-469f-a165-70867728950e)","httpStatus":"INTERNAL_SERVER_ERROR"}""", "text/plain", ErrorResponseCodes.UpstreamUnavailable)]
    [InlineData(302, null, "text/plain", ErrorResponseCodes.SignInRequired)]
    [InlineData(401, null, "text/plain", ErrorResponseCodes.SignInRequired)]
    [InlineData(200, "<html>Sign in</html>", "text/html", ErrorResponseCodes.SignInRequired)]
    public async Task AnyCall_WebUiFailure_ExpectMappedErrorWithoutSessionDetails(int status, string? content, string contentType, string code)
    {
        _server.Respond("GET", "category/dictionary", status, content, contentType);

        Result<EntityDto> result = await Mediator.Send(new GetCategoriesQuery());

        Assert.Equal(code, result.Error?.Code);
        string text = $"{result.Error?.Message} {result.Error?.MoreInformation}";
        if (status == 500)
        {
            Assert.Contains("reference 0f8fad5b-d9cb-469f-a165-70867728950e", text, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("s3cret", text, StringComparison.Ordinal);
        Assert.DoesNotContain(_logs.Messages, message => message.Contains("s3cret", StringComparison.Ordinal));
        Assert.NotEmpty(_logs.Messages);
    }

    [Theory]
    [InlineData(400, "Required field 'title' is missing")]
    [InlineData(400, "Invalid server node1")]
    [InlineData(422, "Cannot use SESSION=s3cret-session; SERVERID=node1; TRACE=abc123def4")]
    public async Task AnyCall_Rejected_ExpectFixedMessageWithoutSysAidText(int status, string message)
    {
        _server.Respond("GET", "category/dictionary", status, JsonSerializer.Serialize(new { message }));

        Result<EntityDto> result = await Mediator.Send(new GetCategoriesQuery());

        Assert.Equal(ErrorResponseCodes.RequestRejected, result.Error?.Code);
        Assert.Equal($"SysAid returned {status}.", result.Error?.MoreInformation);
        Assert.DoesNotContain(message, result.Error?.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("node1", result.Error?.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnyCall_ReferenceOverlapsCookieValue_ExpectReferenceOmitted()
    {
        _server.Respond("GET", "category/dictionary", 500, """{"message":"Internal server error (reference abc123def4-0000)"}""");

        Result<EntityDto> result = await Mediator.Send(new GetCategoriesQuery());

        Assert.Equal(ErrorResponseCodes.UpstreamUnavailable, result.Error?.Code);
        Assert.Equal("SysAid returned 500.", result.Error?.MoreInformation);
    }

    [Fact]
    public async Task UpdateServiceRecord_LockHolderOverlapsCookie_ExpectHolderOmitted()
    {
        _server.Respond("GET", "permission/ticket/edit/42", 200, "true")
            .Respond("GET", "authentication/users/me", 200, """{"sysaidUser":{"userName":"DOMAIN\\jdoe"}}""")
            .Respond("POST", "lockTicket", 200, """{"status":false,"lockingUsername":"node1"}""");

        Result<EntityDto> result = await Mediator.Send(StatusUpdate(version: 4));

        Assert.Equal("Service record 42 is locked for editing. Retry when it is released.", result.Error?.Message);
    }

    private static UpdateServiceRecordCommand StatusUpdate(int version) => new()
    {
        Id = 42,
        Version = version,
        Fields = new Dictionary<string, JsonElement> { ["status"] = JsonSerializer.SerializeToElement(5) },
    };

    private void RespondEditable(int version, int srType = 1)
        => RespondEditable(version.ToString(System.Globalization.CultureInfo.InvariantCulture), srType);

    private void RespondEditable(string version, int srType = 1)
        => _server.Respond("GET", "permission/ticket/edit/42", 200, "true")
            .Respond("GET", "authentication/users/me", 200, """{"sysaidUser":{"id":3,"userName":"DOMAIN\\jdoe"}}""")
            .Respond("POST", "lockTicket", 200, """{"status":true,"lockingUsername":"DOMAIN\\jdoe"}""")
            .Respond("GET", "sr/42", 200, $$"""{"id":42,"srType":{{srType}},"version":{{version}}}""")
            .Respond("POST", "unlockTicket", 200, """{"status":true,"lockReleased":true}""");
}
