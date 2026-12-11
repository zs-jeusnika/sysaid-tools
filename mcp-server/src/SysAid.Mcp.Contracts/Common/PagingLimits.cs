namespace SysAid.Mcp.Contracts.Common;

/// <summary>
/// Page sizes from the SysAid API reference.
/// </summary>
public static class PagingLimits
{
    /// <summary>Page size the tools use when the caller sends none.</summary>
    public const int DefaultLimit = 20;

    /// <summary>Maximum page size of most SysAid list endpoints.</summary>
    public const int MaxLimit = 500;

    /// <summary>Maximum page size of the service record search.</summary>
    public const int MaxServiceRecordLimit = 100;

    /// <summary>Maximum number of suggested knowledge base articles.</summary>
    public const int MaxSuggestLimit = 50;
}
