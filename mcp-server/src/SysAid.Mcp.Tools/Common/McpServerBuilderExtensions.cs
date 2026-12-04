using Microsoft.Extensions.DependencyInjection;
using SysAid.Mcp.Tools.Tools;

namespace SysAid.Mcp.Tools.Common;

public static class McpServerBuilderExtensions
{
    /// <summary>
    /// Adds the SysAid tools to an MCP server, independent of its transport.
    /// </summary>
    public static IMcpServerBuilder WithSysAidTools(this IMcpServerBuilder builder)
        => builder
            .WithTools<ServiceRecordTools>()
            .WithTools<UserTools>()
            .WithTools<CategoryTools>()
            .WithTools<KnowledgeBaseTools>();
}
