using FluentValidation;
using SysAid.Mcp.Application.Common.Validation;
using SysAid.Mcp.Application.Features.ServiceRecords;
using SysAid.Mcp.Contracts.Categories;

namespace SysAid.Mcp.Application.Features.Categories;

public sealed class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
{
    private const int MaxNameLength = 64;

    public CreateCategoryCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("'name' is required.")
            .MaximumLength(MaxNameLength).WithMessage($"'name' must be at most {MaxNameLength} characters.");
        RuleFor(x => x.Subcategory).MaximumLength(MaxNameLength).WithMessage($"'subcategory' must be at most {MaxNameLength} characters.");
        RuleFor(x => x.ThirdLevelCategory).MaximumLength(MaxNameLength).WithMessage($"'thirdLevelCategory' must be at most {MaxNameLength} characters.");
        RuleFor(x => x.Subcategory).NotEmpty().When(x => !string.IsNullOrEmpty(x.ThirdLevelCategory))
            .WithMessage("'subcategory' is required when 'thirdLevelCategory' is set.");
        RuleFor(x => x.SrTypes).NotEmpty().When(x => x.SrTypes is not null).WithMessage("'srTypes' must list at least one type when sent.")
            .AllIn("srTypes", ServiceRecordFields.Types);
    }
}
