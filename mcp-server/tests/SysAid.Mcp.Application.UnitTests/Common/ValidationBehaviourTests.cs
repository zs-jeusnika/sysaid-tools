using FluentValidation;
using SysAid.Mcp.Application.Common.Behaviours;
using SysAid.Mcp.Application.Features.KnowledgeBase;
using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Contracts.KnowledgeBase;
using SysAid.Mcp.Contracts.Results;

namespace SysAid.Mcp.Application.UnitTests.Common;

public sealed class ValidationBehaviourTests
{
    [Fact]
    public async Task Handle_InvalidRequest_ExpectValidationFailedWithoutCallingHandler()
    {
        var behaviour = new ValidationBehaviour<GetKbArticleQuery, Result<EntityDto>>([new GetKbArticleQueryValidator()]);
        bool handlerCalled = false;

        Result<EntityDto> result = await behaviour.Handle(
            new GetKbArticleQuery { Id = 0 },
            (_, _) =>
            {
                handlerCalled = true;
                return ValueTask.FromResult(Result.Success(new EntityDto(default)));
            },
            CancellationToken.None);

        Assert.False(handlerCalled);
        Assert.Equal(ErrorResponseCodes.ValidationFailed, result.Error?.Code);
        Assert.Contains("'id'", result.Error?.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Handle_ValidRequest_ExpectHandlerResult()
    {
        IValidator<GetKbArticleQuery>[] validators = [new GetKbArticleQueryValidator()];
        var behaviour = new ValidationBehaviour<GetKbArticleQuery, Result<EntityDto>>(validators);
        Result<EntityDto> expected = Result.Success(new EntityDto(default));

        Result<EntityDto> result = await behaviour.Handle(new GetKbArticleQuery { Id = 7 }, (_, _) => ValueTask.FromResult(expected), CancellationToken.None);

        Assert.Same(expected, result);
    }
}
