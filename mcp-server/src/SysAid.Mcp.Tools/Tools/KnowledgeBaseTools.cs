using System.ComponentModel;
using Mediator;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.KnowledgeBase;
using SysAid.Mcp.Tools.Common;

namespace SysAid.Mcp.Tools.Tools;

[McpServerToolType]
public sealed class KnowledgeBaseTools
{
    private readonly IMediator _mediator;

    public KnowledgeBaseTools(IMediator mediator)
    {
        ArgumentNullException.ThrowIfNull(mediator);
        _mediator = mediator;
    }

    [McpServerTool(Name = "list_kb_articles", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("List SysAid knowledge base articles. SysAid allows this for administrators only. Returns one page; use nextOffset for the next page.")]
    public async Task<CallToolResult> ListKbArticles(
        [Description("Text to search for, up to 100 characters.")] string? query = null,
        [Description("Only published (true) or unpublished (false) articles.")] bool? publish = null,
        [Description("Top-level category name.")] string? category = null,
        [Description("Second-level category name.")] string? subCategory = null,
        [Description("Third-level category name.")] string? thirdLevelCategory = null,
        [Description("Page size, 1-500.")] int limit = PagingLimits.DefaultLimit,
        [Description("Number of articles to skip.")] int offset = 0,
        CancellationToken cancellationToken = default)
    {
        var request = new ListKbArticlesQuery
        {
            Query = query,
            Publish = publish,
            Category = category,
            SubCategory = subCategory,
            ThirdLevelCategory = thirdLevelCategory,
            Limit = limit,
            Offset = offset,
        };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }

    [McpServerTool(Name = "get_kb_article", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("Read one SysAid knowledge base article.")]
    public async Task<CallToolResult> GetKbArticle(
        [Description("Article id.")] long id,
        CancellationToken cancellationToken = default)
        => (await _mediator.Send(new GetKbArticleQuery { Id = id }, cancellationToken).ConfigureAwait(false)).ToToolResult();

    [McpServerTool(Name = "suggest_kb_articles", ReadOnly = true, Idempotent = true, OpenWorld = true)]
    [Description("Suggest SysAid knowledge base articles whose title or category matches the text.")]
    public async Task<CallToolResult> SuggestKbArticles(
        [Description("Text to match.")] string query,
        [Description("Top-level category name.")] string? category = null,
        [Description("Maximum number of suggestions, 1-50; SysAid default 10.")] int? limit = null,
        CancellationToken cancellationToken = default)
    {
        var request = new SuggestKbArticlesQuery { Query = query, Category = category, Limit = limit };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }

    [McpServerTool(Name = "create_kb_article", Destructive = false, OpenWorld = true)]
    [Description("Create a SysAid knowledge base article. If SysAid answers 502, the article may exist already: check before retrying.")]
    public async Task<CallToolResult> CreateKbArticle(
        [Description("Title, up to 255 characters.")] string title,
        [Description("Answer as HTML, up to 50000 characters.")] string answer,
        [Description("The question the article answers; the title when omitted.")] string? question = null,
        [Description("Top-level category name.")] string? category = null,
        [Description("Second-level category name.")] string? subCategory = null,
        [Description("Third-level category name.")] string? thirdLevelCategory = null,
        [Description("Search keywords, without commas.")] string[]? keywords = null,
        [Description("Publish the article to End Users.")] bool? publish = null,
        [Description("Whether the article expires; needs expireDate.")] bool? enableExpire = null,
        [Description("Expiry timestamp, ISO 8601.")] DateTimeOffset? expireDate = null,
        CancellationToken cancellationToken = default)
    {
        var request = new CreateKbArticleCommand
        {
            Title = title,
            Answer = answer,
            Question = question,
            Category = category,
            SubCategory = subCategory,
            ThirdLevelCategory = thirdLevelCategory,
            Keywords = keywords,
            Publish = publish,
            EnableExpire = enableExpire,
            ExpireDate = expireDate,
        };
        return (await _mediator.Send(request, cancellationToken).ConfigureAwait(false)).ToToolResult();
    }
}
