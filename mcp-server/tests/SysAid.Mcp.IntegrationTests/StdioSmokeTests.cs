using System.Reflection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using SysAid.Mcp.IntegrationTests.Fakes;

namespace SysAid.Mcp.IntegrationTests;

/// <summary>
/// Starts the built server as a child process and talks MCP to it over stdio.
/// </summary>
public sealed class StdioSmokeTests
{
    [Fact]
    public async Task Server_ListToolsAndCallOne_ExpectSysAidTools()
    {
        await using FakeSysAidServer sysAid = await FakeSysAidServer.StartAsync();
        sysAid.Respond("GET", "kb-articles/suggest", 200, """{"total":1,"data":[{"articleId":3,"title":"Reset a password"}]}""");

        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "sysaid-mcp",
            Command = "dotnet",
            Arguments = [HostAssemblyPath()],
            EnvironmentVariables = new Dictionary<string, string?>
            {
                ["SysAid__AccountId"] = "acme",
                ["SysAid__ClientId"] = "client",
                ["SysAid__ClientSecret"] = "secret",
                ["SysAid__BaseUrl"] = sysAid.BaseUrl.ToString(),
            },
        });
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using McpClient client = await McpClient.CreateAsync(transport, cancellationToken: timeout.Token);

        IList<McpClientTool> tools = await client.ListToolsAsync(cancellationToken: timeout.Token);
        CallToolResult result = await client.CallToolAsync(
            "suggest_kb_articles",
            new Dictionary<string, object?> { ["query"] = "password" },
            cancellationToken: timeout.Token);

        Assert.Contains(tools, tool => tool.Name == "update_service_record");
        Assert.DoesNotContain(tools, tool => tool.Name.StartsWith("delete", StringComparison.Ordinal));
        Assert.NotEqual(true, result.IsError);
        Assert.Contains("Reset a password", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text, StringComparison.Ordinal);
        Assert.Equal("?query=password", Assert.Single(sysAid.RequestsTo("GET", "kb-articles/suggest")).Query);
    }

    [Fact]
    public async Task Server_WebUiMode_ExpectExperimentalSubsetAndCallAnsweredWithoutBrowser()
    {
        await using FakeSysAidServer sysAid = await FakeSysAidServer.StartAsync(FakeSysAidServer.WebUiPrefix);
        string profile = Path.Combine(Path.GetTempPath(), $"sysaid-mcp-smoke-{Guid.NewGuid():N}");

        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "sysaid-mcp",
            Command = "dotnet",
            Arguments = [HostAssemblyPath()],
            EnvironmentVariables = new Dictionary<string, string?>
            {
                ["SysAid__Mode"] = "WebUi",
                ["SysAid__WebUi__Origin"] = sysAid.Origin.ToString(),
                ["SysAid__WebUi__ProfileDirectory"] = profile,
            },
        });
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using McpClient client = await McpClient.CreateAsync(transport, cancellationToken: timeout.Token);

        IList<McpClientTool> tools = await client.ListToolsAsync(cancellationToken: timeout.Token);
        var arguments = new Dictionary<string, object?> { ["expand"] = new[] { "category" } };
        CallToolResult result = await client.CallToolAsync("list_service_records", arguments, cancellationToken: timeout.Token);

        Assert.Equal(12, tools.Count);
        Assert.DoesNotContain(tools, tool => tool.Name.Contains("kb", StringComparison.Ordinal) || tool.Name == "create_category");
        Assert.All(tools, tool => Assert.StartsWith("[WebUi mode: experimental.", tool.Description, StringComparison.Ordinal));
        Assert.True(result.IsError);
        Assert.Contains("not supported in WebUi mode", Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text, StringComparison.Ordinal);
        Assert.Empty(sysAid.Requests);
        Assert.False(Directory.Exists(profile));
    }

    private static string HostAssemblyPath()
    {
        string path = typeof(StdioSmokeTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "HostAssemblyPath").Value!;
        return Path.GetFullPath(path.Replace('\\', Path.DirectorySeparatorChar));
    }
}
