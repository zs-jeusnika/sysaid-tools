using Microsoft.Extensions.Configuration;
using SysAid.Mcp.Contracts.Common;

namespace SysAid.Mcp.Infrastructure.Common.Configuration;

/// <summary>
/// Reads <c>SysAid:Mode</c>: <c>OfficialApi</c> (default) or <c>WebUi</c>.
/// </summary>
public static class SysAidModeSetting
{
    public const string Key = "SysAid:Mode";

    public static SysAidMode Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        string? value = configuration[Key];
        if (string.IsNullOrWhiteSpace(value))
        {
            return SysAidMode.OfficialApi;
        }

        // Names only: Enum.TryParse would also accept numbers.
        string? name = Enum.GetNames<SysAidMode>().FirstOrDefault(name => string.Equals(name, value.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is null
            ? throw new InvalidOperationException($"{Key} must be one of: {string.Join(", ", Enum.GetNames<SysAidMode>())}.")
            : Enum.Parse<SysAidMode>(name);
    }
}
