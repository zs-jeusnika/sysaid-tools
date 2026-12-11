using Mediator;

namespace SysAid.Mcp.Contracts.Results;

/// <summary>
/// A request whose handler returns <see cref="Result{T}"/>.
/// </summary>
public interface IResultRequest<T> : IRequest<Result<T>>;
