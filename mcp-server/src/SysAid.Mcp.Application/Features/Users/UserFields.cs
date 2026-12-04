using SysAid.Mcp.Application.Common.Validation;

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
    public static readonly IReadOnlyDictionary<string, FieldSpec> Editable = new Dictionary<string, FieldSpec>(StringComparer.Ordinal)
    {
        ["firstName"] = FieldSpec.Text(maxLength: 64),
        ["lastName"] = FieldSpec.Text(maxLength: 64),
        ["displayName"] = FieldSpec.Text(),
        ["userEmail"] = FieldSpec.Text(),
        ["isDisabled"] = FieldSpec.Boolean(),
        ["companyId"] = FieldSpec.Number(nullable: true),
        ["departmentId"] = FieldSpec.Number(nullable: true),
        ["locationId"] = FieldSpec.Number(nullable: true),
        ["timezone"] = FieldSpec.Text(),
        ["language"] = FieldSpec.Text(),
        ["workPhone"] = FieldSpec.Text(),
        ["mobile"] = FieldSpec.Text(),
        ["receiveSRNotifications"] = FieldSpec.Boolean(),
        ["enablePortalLogin"] = FieldSpec.Boolean(),
        ["managerId"] = FieldSpec.Integer(),
        ["supervisorLevel"] = FieldSpec.OneOf("none", "department", "company"),
        ["jobTitle"] = FieldSpec.Text(nullable: true),
        ["customColumnsFields"] = FieldSpec.Object(),
    };

    /// <summary>Fields of the create body.</summary>
    public static readonly IReadOnlyDictionary<string, FieldSpec> Creatable =
        new Dictionary<string, FieldSpec>(Editable, StringComparer.Ordinal) { ["userName"] = FieldSpec.Text() };
}
