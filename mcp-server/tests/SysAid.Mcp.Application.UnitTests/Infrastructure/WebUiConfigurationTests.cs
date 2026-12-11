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
    [InlineData("https://tenant.example.com", true)]
    [InlineData("http://localhost:5000", true)]
    [InlineData("http://tenant.example.com", false)]
    [InlineData("https://tenant.example.com/spaces", false)]
    [InlineData("https://tenant.example.com/?a=b", false)]
    public void ValidateOptions_ExpectOnlyHttpsOrLoopbackOriginsWithoutPath(string origin, bool valid)
    {
        Assert.Equal(valid, IsValid(new SysAidWebUiOptions { Origin = new Uri(origin) }));
    }

    [Fact]
    public void ValidateOptions_RelativeProfileDirectory_ExpectInvalid()
    {
        Assert.False(IsValid(new SysAidWebUiOptions { Origin = new Uri("https://tenant.example.com"), ProfileDirectory = "profile" }));
    }

    [Theory]
    [InlineData("https://login.microsoftonline.com/tenant-id/saml2", true)]
    [InlineData("https://LOGIN.live.com/login.srf", true)]
    [InlineData("https://tenant.example.com/Login.jsp?x=1", true)]
    [InlineData("https://idp.example.com/adfs/ls/?SAMLRequest=x", true)]
    [InlineData("https://idp.example.com/other", false)]
    [InlineData("http://login.microsoftonline.com/", false)]
    [InlineData("https://tenant.example.com/spaces/home", false)]
    [InlineData("https://login.microsoftonline.com.example.com/", false)]
    public void IsSignInPage_ExpectEntraSysAidAndConfiguredPagesOnly(string url, bool expected)
    {
        var options = new SysAidWebUiOptions
        {
            Origin = new Uri("https://tenant.example.com"),
            SignInPages = [new Uri("https://idp.example.com/adfs/")],
        };

        Assert.Equal(expected, options.IsSignInPage(new Uri(url)));
    }

    [Theory]
    [InlineData("https://idp.example.com/adfs/", true)]
    [InlineData("http://localhost:5000/idp/", true)]
    [InlineData("http://idp.example.com/adfs/", false)]
    [InlineData("/adfs/", false)]
    public void ValidateOptions_ExpectOnlyHttpsOrLoopbackSignInPages(string page, bool valid)
    {
        var options = new SysAidWebUiOptions
        {
            Origin = new Uri("https://tenant.example.com"),
            SignInPages = [new Uri(page, UriKind.RelativeOrAbsolute)],
        };

        Assert.Equal(valid, IsValid(options));
    }

    [Fact]
    public void Html_ExpectEscapedParagraphWithLineBreaks()
    {
        Assert.Equal("<p dir=\"ltr\">a &lt;b&gt; &amp; c<br>d</p>", WebUiResults.Html("a <b> & c\r\nd"));
    }

    private static bool IsValid(SysAidWebUiOptions options)
        => Validator.TryValidateObject(options, new ValidationContext(options), [], validateAllProperties: true);

    private static IConfiguration Configuration(string? mode) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["SysAid:Mode"] = mode })
        .Build();
}
