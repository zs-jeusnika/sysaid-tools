using FluentValidation;
using SysAid.Mcp.Application.Common.Validation;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.KnowledgeBase;

namespace SysAid.Mcp.Application.Features.KnowledgeBase;

public sealed class ListKbArticlesQueryValidator : AbstractValidator<ListKbArticlesQuery>
{
    public ListKbArticlesQueryValidator()
    {
        RuleFor(x => x.Query).MaximumLength(100).WithMessage("'query' must be at most 100 characters.");
        RuleFor(x => x.Limit).ValidLimit(PagingLimits.MaxLimit);
        RuleFor(x => x.Offset).ValidOffset();
    }
}

public sealed class GetKbArticleQueryValidator : AbstractValidator<GetKbArticleQuery>
{
    public GetKbArticleQueryValidator()
    {
        RuleFor(x => x.Id).ValidId();
    }
}

public sealed class SuggestKbArticlesQueryValidator : AbstractValidator<SuggestKbArticlesQuery>
{
    public SuggestKbArticlesQueryValidator()
    {
        RuleFor(x => x.Query).NotEmpty().WithMessage("'query' is required.");
        RuleFor(x => x.Limit).InclusiveBetween(1, PagingLimits.MaxSuggestLimit).When(x => x.Limit is not null)
            .WithMessage($"'limit' must be between 1 and {PagingLimits.MaxSuggestLimit}.");
    }
}

public sealed class CreateKbArticleCommandValidator : AbstractValidator<CreateKbArticleCommand>
{
    private const int MaxCategoryLength = 64;

    private const int MaxKeywordsLength = 255;

    public CreateKbArticleCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().WithMessage("'title' is required.")
            .MaximumLength(255).WithMessage("'title' must be at most 255 characters.");
        RuleFor(x => x.Answer).NotEmpty().WithMessage("'answer' is required.")
            .MaximumLength(50000).WithMessage("'answer' must be at most 50000 characters.");
        RuleFor(x => x.Question).MaximumLength(10000).WithMessage("'question' must be at most 10000 characters.");
        RuleFor(x => x.Category).MaximumLength(MaxCategoryLength).WithMessage($"'category' must be at most {MaxCategoryLength} characters.");
        RuleFor(x => x.SubCategory).MaximumLength(MaxCategoryLength).WithMessage($"'subCategory' must be at most {MaxCategoryLength} characters.");
        RuleFor(x => x.ThirdLevelCategory).MaximumLength(MaxCategoryLength).WithMessage($"'thirdLevelCategory' must be at most {MaxCategoryLength} characters.");
        RuleFor(x => x.Keywords)
            .Must(keywords => keywords is null || keywords.All(keyword => keyword.Length > 0 && !keyword.Contains(',', StringComparison.Ordinal)))
            .WithMessage("'keywords' must be non-empty and cannot contain commas.")
            .Must(keywords => keywords is null || string.Join(',', keywords).Length <= MaxKeywordsLength)
            .WithMessage($"'keywords' joined with commas must be at most {MaxKeywordsLength} characters.");
        RuleFor(x => x.ExpireDate).NotNull().When(x => x.EnableExpire == true)
            .WithMessage("'expireDate' is required when 'enableExpire' is true.");
    }
}
