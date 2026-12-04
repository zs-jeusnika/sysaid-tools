using ModelContextProtocol.Protocol;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Tools.Common;

namespace SysAid.Mcp.Application.UnitTests.Tools;

public sealed class ToolResultsTests
{
    [Fact]
    public void ToToolResult_Failure_ExpectErrorWithCodeAndDetail()
    {
        Result<string> result = Contracts.Results.Result.Failure<string>(ErrorResponseCodes.PermissionDenied, "Not allowed.", "SysAid returned 403: No access");

        CallToolResult toolResult = result.ToToolResult();

        Assert.True(toolResult.IsError);
        string text = Assert.IsType<TextContentBlock>(Assert.Single(toolResult.Content)).Text;
        Assert.Equal("permission.denied: Not allowed. SysAid returned 403: No access", text);
    }
}
