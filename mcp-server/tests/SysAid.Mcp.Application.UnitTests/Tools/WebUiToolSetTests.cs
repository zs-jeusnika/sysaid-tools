using ModelContextProtocol.Server;
using SysAid.Mcp.Tools.Common;

namespace SysAid.Mcp.Application.UnitTests.Tools;

public sealed class WebUiToolSetTests
{
    [Fact]
    public void Apply_ExpectUnsupportedRemovedAndNotePrefixed()
    {
        McpServerPrimitiveCollection<McpServerTool> tools = [Tool("get_categories"), Tool("create_category"), Tool("suggest_kb_articles")];

        WebUiToolSet.Apply(tools);

        McpServerTool remaining = Assert.Single(tools);
        Assert.Equal("get_categories", remaining.ProtocolTool.Name);
        Assert.StartsWith(WebUiToolSet.ExperimentalNote, remaining.ProtocolTool.Description, StringComparison.Ordinal);
        Assert.EndsWith("Original description.", remaining.ProtocolTool.Description, StringComparison.Ordinal);
    }

    private static McpServerTool Tool(string name)
        => McpServerTool.Create(() => string.Empty, new McpServerToolCreateOptions { Name = name, Description = "Original description." });
}
