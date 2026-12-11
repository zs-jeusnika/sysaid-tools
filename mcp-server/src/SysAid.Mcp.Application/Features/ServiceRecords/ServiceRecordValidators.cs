using System.Text.RegularExpressions;
using FluentValidation;
using SysAid.Mcp.Application.Common.Validation;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.ServiceRecords;

namespace SysAid.Mcp.Application.Features.ServiceRecords;

public sealed partial class ListServiceRecordsQueryValidator : AbstractValidator<ListServiceRecordsQuery>
{
    public ListServiceRecordsQueryValidator()
    {
        RuleFor(x => x.Limit).ValidLimit(PagingLimits.MaxServiceRecordLimit);
        RuleFor(x => x.Offset).ValidOffset();
        RuleFor(x => x.SrTypes)
            .Must(types => types is null || types.All(type => ServiceRecordFields.SearchTypes.Contains(type, StringComparer.OrdinalIgnoreCase)))
            .WithMessage($"'srTypes' accepts only: {string.Join(", ", ServiceRecordFields.SearchTypes)} (names in any letter case).");
        RuleFor(x => x.Expand).AllIn("expand", ServiceRecordFields.Expand);
        RuleFor(x => x.StatusClass).OneOf("statusClass", ServiceRecordFields.StatusClasses);
        RuleFor(x => x.SortDirection).OneOf("sortDirection", ServiceRecordFields.SortDirections);
        RuleFor(x => x.Filters)
            .Must(filters => filters is null || filters.Keys.All(key => FilterName().IsMatch(key) && !ServiceRecordFields.ReservedQueryNames.Contains(key)))
            .WithMessage("'filters' keys must be SysAid field names (letters, digits, '_') other than the named search parameters.");
    }

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_]*$")]
    private static partial Regex FilterName();
}

public sealed class GetServiceRecordQueryValidator : AbstractValidator<GetServiceRecordQuery>
{
    public GetServiceRecordQueryValidator()
    {
        RuleFor(x => x.Id).ValidId();
        RuleFor(x => x.Expand).AllIn("expand", ServiceRecordFields.Expand);
    }
}

public sealed class CreateServiceRecordCommandValidator : AbstractValidator<CreateServiceRecordCommand>
{
    public CreateServiceRecordCommandValidator()
    {
        RuleFor(x => x.Type).NotEmpty().WithMessage("'type' is required.")
            .Must(type => ServiceRecordFields.Types.Contains(type)).WithMessage($"'type' must be one of: {string.Join(", ", ServiceRecordFields.Types)}.");
        RuleFor(x => x.TemplateId).GreaterThan(0).When(x => x.TemplateId is not null).WithMessage("'templateId' must be a positive number.");
        RuleFor(x => x.Data).MatchFields("data", ServiceRecordFields.Editable);
    }
}

public sealed class UpdateServiceRecordCommandValidator : AbstractValidator<UpdateServiceRecordCommand>
{
    public UpdateServiceRecordCommandValidator()
    {
        RuleFor(x => x.Id).ValidId();
        RuleFor(x => x.Version).ValidVersion();
        RuleFor(x => x.Fields).NotEmpty().WithMessage("'fields' must contain at least one field to change.");
        RuleFor(x => x.Fields).MatchFields("fields", ServiceRecordFields.Editable);
    }
}

public sealed class ListServiceRecordNotesQueryValidator : AbstractValidator<ListServiceRecordNotesQuery>
{
    public ListServiceRecordNotesQueryValidator()
    {
        RuleFor(x => x.Id).ValidId();
        RuleFor(x => x.Limit).ValidLimit(PagingLimits.MaxLimit);
        RuleFor(x => x.Offset).ValidOffset();
    }
}

public sealed class AddServiceRecordNoteCommandValidator : AbstractValidator<AddServiceRecordNoteCommand>
{
    public AddServiceRecordNoteCommandValidator()
    {
        RuleFor(x => x.Id).ValidId();
        RuleFor(x => x.Body).NotEmpty().WithMessage("'body' is required.")
            .MaximumLength(5000).WithMessage("'body' must be at most 5000 characters.");
    }
}
