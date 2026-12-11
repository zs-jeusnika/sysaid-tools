using System.ComponentModel;
using Mediator;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using SysAid.Mcp.Contracts.Categories;
using SysAid.Mcp.Tools.Common;

namespace SysAid.Mcp.Tools.Tools;

[McpServerToolType]
public sealed class CategoryTools
{
    private readonly IMediator _mediator;

    public CategoryTools(IMediator mediator)
    {
        ArgumentNullException.ThrowIfNull(mediator);
        _mediator = mediator;
    }

    [McpServerTool(Name = "get_categories", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("Read the SysAid category tree (up to three levels) with the service record types each applies to.")]
    public async Task<CallToolResult> GetCategories(CancellationToken cancellationToken = default)
        => (await _mediator.Send(new GetCategoriesQuery(), cancellationToken).ConfigureAwait(false)).ToToolResult();

    [McpServerTool(Name = "create_category", Destructive = false, OpenWorld = true)]
    [Description("Create a SysAid category path; levels that already exist are reused. Requires a SysAid administrator.")]
    public async Task<CallToolResult> CreateCategory(
        [Description("Top-level category name, up to 64 characters.")] string name,
        [Description("Second-level category name.")] string? subcategory = null,
        [Description("Third-level category name; needs subcategory.")] string? thirdLevelCategory = null,
        [Description("Service record types, lowercase: incident, request, problem, change; at least one when sent. Omit for the SysAid default incident and request.")] string[]? srTypes = null,
        CancellationToken cancellationToken = default)
    {
        var request = new CreateCategoryCommand
        {
            Name = name,
            Subcategory = subcategory,
            ThirdLevelCategory = thirdLevelCategory,
            SrTypes = srTypes,
        };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }
}
