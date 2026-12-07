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
