using ModelContextProtocol.Server;

namespace SysAid.Mcp.Tools.Common;

/// <summary>
/// The tools offered in WebUi mode, each with a note on where it differs from the official API.
/// Tools without a known web UI call are not offered.
/// </summary>
public static class WebUiToolSet
{
    public const string ExperimentalNote =
        "[WebUi mode: experimental. Uses the undocumented SysAid Spaces web UI API, which SysAid does not support and any SysAid release may break. "
        + "Acts with the permissions of the signed-in user.]";

    public static readonly IReadOnlyList<string> UnsupportedTools =
    [
        "create_category",
        "list_kb_articles", "get_kb_article", "suggest_kb_articles", "create_kb_article",
        "create_end_user", "update_end_user", "create_agent", "update_agent",
    ];

    private const string UserNote = "Pages hold at most 50 users; isDisabled and expand are not supported. Users have the web UI shape (isAdmin \"Y\" for agents, userName DOMAIN\\user).";

    private static readonly Dictionary<string, string> Notes = new(StringComparer.Ordinal)
    {
        ["list_service_records"] = "fields and sortBy take only id, status, title, assignee and assignedGroup; rows hold those columns, "
            + "with display values in {field}Caption, and may also hold insertTime and srType, which SysAid adds. filters take only status (ids), assignee (DOMAIN\\user, or none for unassigned), "
            + "assignedGroup (group name) and requestUser (user id). statusClass ignore and expand are not supported. Sorted by id descending by default.",
        ["get_service_record"] = "Returns the web UI record, which has a different shape from the official API and includes version; expand is not supported.",
        ["create_service_record"] = "Only type incident. data takes title, description, requestUser, primaryCategory, secondaryCategory and thirdLevelCategory (all three category level ids required), "
            + "assignedGroup, assignee, status, priority, urgency, impact and customColumnsFields. Without assignedGroup the template's default group is set, "
            + "which may leave you unable to edit the record.",
        ["update_service_record"] = "Only incidents, and only status, description, assignedGroup and assignee (null for none). "
            + "The version is compared with the current record, and the record is locked for editing during the update.",
        ["list_service_record_notes"] = "Returns web UI note objects.",
        ["add_service_record_note"] = "sendNotification is not supported; shareWithRequester shows the note to the requester, who may be notified. "
            + "The record is locked for editing while the note is added.",
        ["search_users"] = UserNote,
        ["list_end_users"] = UserNote,
        ["list_agents"] = UserNote,
        ["get_end_user"] = "Returns the web UI user object; expand is not supported.",
        ["get_agent"] = "Returns the web UI user object; expand is not supported.",
        ["get_categories"] = "Returns the web UI category tree: values[].values[].values[], each node with id, value and types (service record type ids).",
    };

    /// <summary>
    /// Removes the unsupported tools and puts the WebUi notes in front of the remaining tool descriptions.
    /// </summary>
    public static void Apply(McpServerPrimitiveCollection<McpServerTool> tools)
    {
        ArgumentNullException.ThrowIfNull(tools);
        foreach (McpServerTool tool in tools.ToList())
        {
            string name = tool.ProtocolTool.Name;
            if (UnsupportedTools.Contains(name))
            {
                tools.Remove(tool);
                continue;
            }

            string note = Notes.TryGetValue(name, out string? specific) ? $"{ExperimentalNote} {specific}" : ExperimentalNote;
            tool.ProtocolTool.Description = $"{note}\n{tool.ProtocolTool.Description}";
        }
    }
}
