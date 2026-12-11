using System.ComponentModel.DataAnnotations;

namespace SysAid.Mcp.Infrastructure.WebUi;

/// <summary>
/// The SysAid Spaces tenant and the browser used to sign in to it (configuration section <c>SysAid:WebUi</c>).
/// </summary>
public sealed class SysAidWebUiOptions : IValidatableObject
{
    public const string SectionName = "SysAid:WebUi";

    // Microsoft Entra ID sign-in hosts; other identity providers are added through SignInPages.
    private static readonly Uri[] EntraSignInPages =
    [
        new("https://login.microsoftonline.com/"),
        new("https://login.microsoft.com/"),
        new("https://login.live.com/"),
        new("https://login.windows.net/"),
    ];

    /// <summary>The tenant origin, e.g. <c>https://&lt;tenant&gt;.sysaidit.com</c>.</summary>
    [Required]
    public Uri? Origin { get; set; }

    /// <summary>The browser profile that keeps the sign-in (and live session cookies) between runs.</summary>
    [Required]
    public string ProfileDirectory { get; set; } = DefaultProfileDirectory();

    /// <summary>The Playwright browser channel, e.g. <c>chrome</c> or <c>msedge</c>; Playwright's own Chromium is the fallback.</summary>
    [Required]
    public string BrowserChannel { get; set; } = "chrome";

    [Range(typeof(TimeSpan), "00:00:01", "00:10:00")]
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>How long the hidden browser may take to sign in without the user.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:10:00")]
    public TimeSpan SilentSignInTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long a tool call waits for the user to sign in in the browser window before it returns "sign-in required".</summary>
    [Range(typeof(TimeSpan), "00:00:00.010", "00:10:00")]
    public TimeSpan SignInWait { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long the browser window stays open for the user to sign in.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan SignInTimeout { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Extra sign-in page URL prefixes, e.g. an ADFS or Okta sign-in URL. Microsoft Entra ID and SysAid's own sign-in page are built in.
    /// The hidden browser asks for a window when it stays on one of these pages.
    /// </summary>
    public List<Uri> SignInPages { get; set; } = [];

    public Uri ResolveBaseUrl() => new(Origin!, "/spaces/api/");

    /// <summary>Whether <paramref name="url"/> is a page where the user signs in.</summary>
    public bool IsSignInPage(Uri url)
    {
        IEnumerable<Uri> pages = EntraSignInPages.Concat(SignInPages);
        if (Origin is not null)
        {
            pages = pages.Append(new Uri(Origin, "/Login.jsp"));
        }

        return pages.Any(page => IsUnder(url, page));
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Origin is not null && !IsValidOrigin(Origin))
        {
            yield return new ValidationResult(
                "SysAid:WebUi:Origin must be an https origin without a path, e.g. https://<tenant>.sysaidit.com.",
                [nameof(Origin)]);
        }

        if (!string.IsNullOrEmpty(ProfileDirectory) && !Path.IsPathFullyQualified(ProfileDirectory))
        {
            yield return new ValidationResult("SysAid:WebUi:ProfileDirectory must be an absolute path.", [nameof(ProfileDirectory)]);
        }

        if (SignInPages.Any(page => !IsSecure(page)))
        {
            yield return new ValidationResult("SysAid:WebUi:SignInPages must be absolute https URLs.", [nameof(SignInPages)]);
        }
    }

    public override string ToString() => $"SysAid web UI at '{Origin}'";

    private static string DefaultProfileDirectory()
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "sysaid-mcp", "browser-profile");

    // Session cookies must not travel in clear text; plain http is accepted for loopback only (local test servers).
    private static bool IsValidOrigin(Uri origin)
        => IsSecure(origin) && origin.AbsolutePath == "/" && string.IsNullOrEmpty(origin.Query);

    private static bool IsSecure(Uri url)
        => url.IsAbsoluteUri && (url.Scheme == Uri.UriSchemeHttps || (url.Scheme == Uri.UriSchemeHttp && url.IsLoopback));

    private static bool IsUnder(Uri url, Uri page)
        => url.IsAbsoluteUri
            && page.IsAbsoluteUri
            && url.Scheme == page.Scheme
            && string.Equals(url.Host, page.Host, StringComparison.OrdinalIgnoreCase)
            && url.Port == page.Port
            && url.AbsolutePath.StartsWith(page.AbsolutePath, StringComparison.OrdinalIgnoreCase);
}
