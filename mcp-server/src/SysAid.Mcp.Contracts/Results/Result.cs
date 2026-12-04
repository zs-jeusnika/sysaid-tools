using System.Diagnostics.CodeAnalysis;

namespace SysAid.Mcp.Contracts.Results;

/// <summary>
/// Factory helpers for <see cref="Result{T}"/>.
/// </summary>
public static class Result
{
    public static Result<T> Success<T>(T value) => Result<T>.Success(value);

    public static Result<T> Failure<T>(string code, string message, string? moreInformation = null)
        => Result<T>.Failure(new Error(code, message, moreInformation));
}

/// <summary>
/// The outcome of an operation: either a value or an <see cref="Error"/>.
/// </summary>
public sealed class Result<T> : IFailureResult<Result<T>>
{
    private readonly T? _value;

    private Result(T? value, Error? error)
    {
        _value = value;
        Error = error;
    }

    public Error? Error { get; }

    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    [MemberNotNullWhen(true, nameof(Error))]
    public bool IsFailed => Error is not null;

    public T Value => IsSuccess ? _value! : throw new InvalidOperationException($"Result failed with '{Error.Code}'; it has no value.");

    public static Result<T> Success(T value) => new(value, null);

    public static Result<T> Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result<T>(default, error);
    }
}
