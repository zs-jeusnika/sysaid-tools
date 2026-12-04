namespace SysAid.Mcp.Application.Features.ServiceRecords;

/// <summary>
/// Service record values accepted by SysAid on create and update, per the API reference.
/// </summary>
public static class ServiceRecordFields
{
    public static readonly string[] Types = ["incident", "request", "problem", "change"];

    public static readonly string[] Expand = ["company", "requestUser", "ci", "asset", "category"];

    public static readonly string[] StatusClasses = ["open", "closed", "ignore"];

    public static readonly string[] SortDirections = ["asc", "desc"];

    /// <summary>Query parameters with their own meaning, so they cannot be used as filters.</summary>
    public static readonly IReadOnlySet<string> ReservedQueryNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "fields", "query", "offset", "limit", "sort_by", "sort_dir", "expand", "srType", "statusClass",
    };

    /// <summary>Fields SysAid takes on writes as a username (or group name) string, or null to clear; reads return ids.</summary>
    public static readonly string[] NameFields = ["requestUser", "assignee", "followupUser", "responsibleManager", "assignedGroup"];

    /// <summary>Fields of <c>data</c> on create and of the body on update (<c>version</c> is sent separately).</summary>
    public static readonly IReadOnlySet<string> Editable = new HashSet<string>(StringComparer.Ordinal)
    {
        "changeCategory", "description", "dueDate", "impact", "assetId", "ciId", "priority", "status", "title",
        "urgency", "weight", "srSubType", "location", "agreement", "custInt1", "custInt2", "custDate1", "custDate2",
        "custNotes", "custText1", "custText2", "custList1", "custList2", "parentLink", "workaround", "taskId",
        "projectId", "successRating", "followupText", "followupActualDate", "followupPlannedDate", "cc",
        "primaryCategory", "secondaryCategory", "thirdLevelCategory", "assignedGroup", "assignee", "requestUser",
        "followupUser", "responsibleManager", "customColumnsFields",
    };
}
