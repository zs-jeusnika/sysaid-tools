namespace SysAid.Mcp.Contracts.Results;

/// <summary>
/// Lets generic pipeline code create a failed result without knowing its value type.
/// </summary>
public interface IFailureResult<out TSelf>
    where TSelf : IFailureResult<TSelf>
{
    static abstract TSelf Failure(Error error);
}
