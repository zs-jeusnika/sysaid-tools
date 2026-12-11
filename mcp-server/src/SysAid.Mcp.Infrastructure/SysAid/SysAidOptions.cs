using System.ComponentModel.DataAnnotations;

namespace SysAid.Mcp.Infrastructure.SysAid;

/// <summary>
/// The SysAid account and API credentials of the user running the server (configuration section <c>SysAid</c>).
/// </summary>
public sealed class SysAidOptions
{
    public const string SectionName = "SysAid";

    /// <summary>The account id, the first part of <c>{accountId}.sysaidit.com</c>.</summary>
    [Required]
    [RegularExpression("^[A-Za-z0-9-]+$", ErrorMessage = "SysAid:AccountId must contain only letters, digits and '-'.")]
    public string AccountId { get; set; } = string.Empty;

    [Required]
    public string ClientId { get; set; } = string.Empty;

    [Required]
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>Overrides <c>https://{accountId}.sysaidit.com/connect/v1/</c>, e.g. for tests.</summary>
    public Uri? BaseUrl { get; set; }

    [Range(typeof(TimeSpan), "00:00:01", "00:10:00")]
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(60);

    public Uri ResolveBaseUrl()
    {
        string url = BaseUrl?.ToString() ?? $"https://{AccountId}.sysaidit.com/connect/v1/";
        return new Uri(url.EndsWith('/') ? url : url + "/");
    }

    public override string ToString() => $"SysAid account '{AccountId}'";
}
