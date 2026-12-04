namespace SysAid.Mcp.Contracts.Results;

/// <summary>
/// An expected failure: a machine-readable <see cref="Code"/> from <see cref="ErrorResponseCodes"/> and a human-readable message.
/// </summary>
public sealed record Error(string Code, string Message, string? MoreInformation = null);
