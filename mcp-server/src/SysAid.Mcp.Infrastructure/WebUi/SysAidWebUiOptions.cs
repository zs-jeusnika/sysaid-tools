using System.ComponentModel.DataAnnotations;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// The SysAid Spaces tenant and the signed-in user's session cookie (configuration section <c>SysAid:WebUi</c>).
/// </summary>
public sealed class SysAidWebUiOptions : IValidatableObject
{
    public const string SectionName = "SysAid:WebUi";

    /// <summary>The tenant origin, e.g. <c>https://&lt;tenant&gt;.sysaidit.com</c>.</summary>
    [Required]
    public Uri? Origin { get; set; }

    /// <summary>The <c>Cookie</c> header value of a signed-in browser session. A secret.</summary>
    [Required]
    public string SessionCookie { get; set; } = string.Empty;

    [Range(typeof(TimeSpan), "00:00:01", "00:10:00")]
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(60);

    public Uri ResolveBaseUrl() => new(Origin!, "/spaces/api/");

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Origin is not null && !IsValidOrigin(Origin))
        {
            yield return new ValidationResult(
                "SysAid:WebUi:Origin must be an https origin without a path, e.g. https://<tenant>.sysaidit.com.",
                [nameof(Origin)]);
        }

        if (SessionCookie.Contains('\r', StringComparison.Ordinal) || SessionCookie.Contains('\n', StringComparison.Ordinal))
        {
            yield return new ValidationResult("SysAid:WebUi:SessionCookie must be a single line.", [nameof(SessionCookie)]);
        }
    }

    public override string ToString() => $"SysAid web UI at '{Origin}'";

    // The session cookie must not travel in clear text; plain http is accepted for loopback only (local test servers).
    private static bool IsValidOrigin(Uri origin)
        => origin.IsAbsoluteUri
            && (origin.Scheme == Uri.UriSchemeHttps || (origin.Scheme == Uri.UriSchemeHttp && origin.IsLoopback))
            && origin.AbsolutePath == "/"
            && string.IsNullOrEmpty(origin.Query);
}
