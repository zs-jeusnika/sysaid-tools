using SysAid.Mcp.Application.Common.Validation;

namespace SysAid.Mcp.Application.Features.ServiceRecords;

/// <summary>
/// Service record values accepted by SysAid on create and update, per the API reference.
/// </summary>
public static class ServiceRecordFields
{
    public static readonly string[] Types = ["incident", "request", "problem", "change"];

    /// <summary>Values of the search <c>srType</c> filter: type names in any letter case or their numeric ids.</summary>
    public static readonly string[] SearchTypes = [.. Types, "1", "10", "6", "4"];

    public static readonly string[] Expand = ["company", "requestUser", "ci", "asset", "category"];

    public static readonly string[] StatusClasses = ["open", "closed", "ignore"];

    public static readonly string[] SortDirections = ["asc", "desc"];

    /// <summary>Query parameters with their own meaning, so they cannot be used as filters.</summary>
    public static readonly IReadOnlySet<string> ReservedQueryNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "fields", "query", "offset", "limit", "sort_by", "sort_dir", "expand", "srType", "statusClass",
    };

    /// <summary>
    /// Fields of <c>data</c> on create and of the body on update (<c>version</c> is sent separately).
    /// On writes, user fields take usernames, <c>assignedGroup</c> a group name and categories integer ids.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, FieldSpec> Editable = new Dictionary<string, FieldSpec>(StringComparer.Ordinal)
    {
        ["title"] = FieldSpec.Text(),
        ["description"] = FieldSpec.Text(nullable: true),
        ["status"] = FieldSpec.Integer(nullable: true),
        ["priority"] = FieldSpec.Integer(nullable: true),
        ["urgency"] = FieldSpec.Integer(nullable: true),
        ["impact"] = FieldSpec.Integer(nullable: true),
        ["changeCategory"] = FieldSpec.Integer(nullable: true),
        ["weight"] = FieldSpec.Integer(nullable: true),
        ["srSubType"] = FieldSpec.Integer(nullable: true),
        ["location"] = FieldSpec.Integer(nullable: true),
        ["agreement"] = FieldSpec.Integer(nullable: true),
        ["ciId"] = FieldSpec.Integer(nullable: true),
        ["assetId"] = FieldSpec.Text(nullable: true),
        ["dueDate"] = FieldSpec.DateTime(nullable: true),
        ["primaryCategory"] = FieldSpec.Integer(nullable: true),
        ["secondaryCategory"] = FieldSpec.Integer(nullable: true),
        ["thirdLevelCategory"] = FieldSpec.Integer(nullable: true),
        ["assignedGroup"] = FieldSpec.Text(nullable: true),
        ["assignee"] = FieldSpec.Text(nullable: true),
        ["requestUser"] = FieldSpec.Text(nullable: true),
        ["followupUser"] = FieldSpec.Text(nullable: true),
        ["responsibleManager"] = FieldSpec.Text(nullable: true),
        ["cc"] = FieldSpec.Text(nullable: true),
        ["custInt1"] = FieldSpec.Integer(nullable: true),
        ["custInt2"] = FieldSpec.Integer(nullable: true),
        ["custDate1"] = FieldSpec.DateTime(nullable: true),
        ["custDate2"] = FieldSpec.DateTime(nullable: true),
        ["custNotes"] = FieldSpec.Text(nullable: true),
        ["custText1"] = FieldSpec.Text(nullable: true),
        ["custText2"] = FieldSpec.Text(nullable: true),
        ["custList1"] = FieldSpec.Integer(nullable: true),
        ["custList2"] = FieldSpec.Integer(nullable: true),
        ["parentLink"] = FieldSpec.Integer(nullable: true),
        ["workaround"] = FieldSpec.Text(nullable: true),
        ["taskId"] = FieldSpec.Integer(nullable: true),
        ["projectId"] = FieldSpec.Integer(nullable: true),
        ["successRating"] = FieldSpec.Integer(nullable: true),
        ["followupText"] = FieldSpec.Text(nullable: true),
        ["followupActualDate"] = FieldSpec.DateTime(nullable: true),
        ["followupPlannedDate"] = FieldSpec.DateTime(nullable: true),
        ["customColumnsFields"] = FieldSpec.Object(),
    };
}
