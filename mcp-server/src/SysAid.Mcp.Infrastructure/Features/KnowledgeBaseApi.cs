using System.Globalization;
using SysAid.Mcp.Application.Abstractions.Interfaces;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.KnowledgeBase;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Infrastructure.SysAid;

namespace SysAid.Mcp.Infrastructure.Features;

public sealed class KnowledgeBaseApi : IKnowledgeBaseApi
{
    private readonly SysAidHttpClient _client;

    public KnowledgeBaseApi(SysAidHttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
    }

    public Task<Result<PageDto>> ListAsync(ListKbArticlesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        QueryString queryString = new QueryString()
            .Add("query", query.Query)
            .Add("publish", query.Publish)
            .Add("category", query.Category)
            .Add("subCategory", query.SubCategory)
            .Add("thirdLevelCategory", query.ThirdLevelCategory)
            .Add("limit", query.Limit)
            .Add("offset", query.Offset);
        return _client.GetPageAsync("kb-articles", queryString, query.Offset, query.Limit, cancellationToken);
    }

    public Task<Result<EntityDto>> GetAsync(GetKbArticleQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return _client.GetEntityAsync($"kb-articles/{query.Id.ToString(CultureInfo.InvariantCulture)}", query: null, cancellationToken);
    }

    public Task<Result<EntityDto>> SuggestAsync(SuggestKbArticlesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        QueryString queryString = new QueryString()
            .Add("query", query.Query)
            .Add("category", query.Category)
            .Add("limit", query.Limit);
        return _client.GetEntityAsync("kb-articles/suggest", queryString, cancellationToken);
    }

    public Task<Result<EntityDto>> CreateAsync(CreateKbArticleCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var body = new
        {
            title = command.Title,
            question = command.Question,
            answer = command.Answer,
            category = command.Category,
            subCategory = command.SubCategory,
            thirdLevelCategory = command.ThirdLevelCategory,
            keywords = command.Keywords,
            publish = command.Publish,
            enableExpire = command.EnableExpire,
            expireDate = command.ExpireDate,
        };
        return _client.SendEntityAsync(HttpMethod.Post, "kb-articles", query: null, body, cancellationToken);
    }
}
