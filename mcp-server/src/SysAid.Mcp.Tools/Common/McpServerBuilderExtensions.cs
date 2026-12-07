using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Tools.Tools;

namespace SysAid.Mcp.Tools.Common;

public static class McpServerBuilderExtensions
{
    /// <summary>
    /// Adds the SysAid tools to an MCP server, independent of its transport. In WebUi mode only the tools the web UI supports are offered.
    /// </summary>
    public static IMcpServerBuilder WithSysAidTools(this IMcpServerBuilder builder, SysAidMode mode = SysAidMode.OfficialApi)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder
            .WithTools<ServiceRecordTools>()
            .WithTools<UserTools>()
            .WithTools<CategoryTools>()
            .WithTools<KnowledgeBaseTools>();

        if (mode == SysAidMode.WebUi)
        {
            builder.Services.PostConfigure<McpServerOptions>(options => WebUiToolSet.Apply(options.ToolCollection ??= []));
        }

        return builder;
    }
}
