using FluentValidation;
using SysAid.Mcp.Application.Common.Validation;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.Users;

namespace SysAid.Mcp.Application.Features.Users;

public sealed class SearchUsersQueryValidator : AbstractValidator<SearchUsersQuery>
{
    public SearchUsersQueryValidator()
    {
        RuleFor(x => x.Query).NotEmpty().WithMessage("'query' is required.")
            .MaximumLength(500).WithMessage("'query' must be at most 500 characters.");
        RuleFor(x => x.UserType).OneOf("userType", UserFields.UserTypes);
        RuleFor(x => x.Limit).ValidLimit(PagingLimits.MaxLimit);
        RuleFor(x => x.Offset).ValidOffset();
    }
}

public sealed class ListUsersQueryValidator : AbstractValidator<ListUsersQuery>
{
    public ListUsersQueryValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Expand).AllIn("expand", UserFields.Expand);
        RuleFor(x => x.Limit).ValidLimit(PagingLimits.MaxLimit);
        RuleFor(x => x.Offset).ValidOffset();
    }
}

public sealed class GetUserQueryValidator : AbstractValidator<GetUserQuery>
{
    public GetUserQueryValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Id).ValidId();
        RuleFor(x => x.Expand).AllIn("expand", UserFields.Expand);
    }
}

public sealed class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Fields).MatchFields("fields", UserFields.Creatable);
        RuleFor(x => x.Fields)
            .RequiresText("fields", "userName")
            .RequiresText("fields", "firstName");
    }
}

public sealed class UpdateUserCommandValidator : AbstractValidator<UpdateUserCommand>
{
    public UpdateUserCommandValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Id).ValidId();
        RuleFor(x => x.Version).ValidVersion();
        RuleFor(x => x.Fields).NotEmpty().WithMessage("'fields' must contain at least one field to change.");
        RuleFor(x => x.Fields).MatchFields("fields", UserFields.Editable);
    }
}
