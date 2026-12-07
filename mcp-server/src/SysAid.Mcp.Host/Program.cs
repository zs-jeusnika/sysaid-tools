using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SysAid.Mcp.Application.Common.Extensions;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Infrastructure.Common.Configuration;
using SysAid.Mcp.Infrastructure.Common.Extensions;
using SysAid.Mcp.Tools.Common;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

// Credentials come from user secrets or SysAid__* environment variables, whatever the environment name.
builder.Configuration.AddUserSecrets<Program>(optional: true);
builder.Configuration.AddEnvironmentVariables();

// stdout carries the MCP protocol, so all logs go to stderr.
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

SysAidMode mode = SysAidModeSetting.Read(builder.Configuration);

builder.Services
    .AddApplicationServices()
    .AddInfrastructureServices(mode);

builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithSysAidTools(mode);

await builder.Build().RunAsync().ConfigureAwait(false);
