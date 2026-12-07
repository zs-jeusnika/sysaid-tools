using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using SysAid.Mcp.Contracts.Common;
using SysAid.Mcp.Infrastructure.Common.Configuration;
using SysAid.Mcp.Infrastructure.WebUi;

namespace SysAid.Mcp.Application.UnitTests.Infrastructure;

public sealed class WebUiConfigurationTests
{
    [Theory]
    [InlineData(null, SysAidMode.OfficialApi)]
    [InlineData("officialapi", SysAidMode.OfficialApi)]
    [InlineData("WEBUI", SysAidMode.WebUi)]
    public void ReadMode_KnownOrMissing_ExpectMode(string? value, SysAidMode expected)
    {
        Assert.Equal(expected, SysAidModeSetting.Read(Configuration(value)));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("Spaces")]
    public void ReadMode_Unknown_ExpectErrorListingModes(string value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => SysAidModeSetting.Read(Configuration(value)));

        Assert.Contains("OfficialApi, WebUi", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://tenant.example.com", "SESSION=a", true)]
    [InlineData("http://localhost:5000", "SESSION=a", true)]
    [InlineData("http://tenant.example.com", "SESSION=a", false)]
    [InlineData("https://tenant.example.com/spaces", "SESSION=a", false)]
    [InlineData("https://tenant.example.com", "SESSION=a\r\nX-Other: b", false)]
    [InlineData("https://tenant.example.com", "", false)]
    public void ValidateOptions_ExpectOnlySafeOriginsAndSingleLineCookies(string origin, string cookie, bool valid)
    {
        var options = new SysAidWebUiOptions { Origin = new Uri(origin), SessionCookie = cookie };

        bool isValid = Validator.TryValidateObject(options, new ValidationContext(options), [], validateAllProperties: true);

        Assert.Equal(valid, isValid);
        Assert.DoesNotContain(cookie.Length > 0 ? cookie : "\0", options.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Html_ExpectEscapedParagraphWithLineBreaks()
    {
        Assert.Equal("<p dir=\"ltr\">a &lt;b&gt; &amp; c<br>d</p>", WebUiResults.Html("a <b> & c\r\nd"));
    }

    private static IConfiguration Configuration(string? mode) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["SysAid:Mode"] = mode })
        .Build();
}
