namespace SysAid.Mcp.Application.Features.Users;

/// <summary>
/// End User and Agent values accepted by SysAid, per the API reference.
/// Passwords, permission types, group membership and the company-by-name field are left out on purpose; <c>companyId</c> is supported.
/// </summary>
public static class UserFields
{
    public static readonly string[] Expand = ["groups", "company"];

    public static readonly string[] UserTypes = ["agent", "end-user"];

    /// <summary>Fields of the update body (<c>version</c> is sent separately).</summary>
    public static readonly IReadOnlySet<string> Editable = new HashSet<string>(StringComparer.Ordinal)
    {
        "firstName", "lastName", "displayName", "userEmail", "isDisabled", "companyId", "departmentId", "locationId",
        "timezone", "language", "workPhone", "mobile", "receiveSRNotifications", "enablePortalLogin", "managerId",
        "supervisorLevel", "jobTitle", "customColumnsFields",
    };

    /// <summary>Fields of the create body.</summary>
    public static readonly IReadOnlySet<string> Creatable = new HashSet<string>(Editable.Append("userName"), StringComparer.Ordinal);
}
