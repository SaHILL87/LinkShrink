using LinkShrink.Domain.Services;
using LinkShrink.Domain.ValueObjects;
using Xunit;

namespace LinkShrink.Tests.Domain;

public sealed class UrlNormalizerAndOriginalUrlTests
{
    [Fact]
    public void NormalizeAndHash_NormalizesSchemeHostDefaultPortsAndFragment_WhilePreservingPathAndQuery()
    {
        var input = "HTTPS://Example.COM:443/Docs/Page?b=2&a=1#top";

        var url = OriginalUrl.Create(input);

        Assert.Equal("https://example.com/Docs/Page?b=2&a=1", url.Value);
        Assert.Equal(32, url.Hash.Length);
    }

    [Fact]
    public void NormalizeAndHash_DropsHttpDefaultPort80_AndPreservesNonDefaultPort()
    {
        var defaultPort = OriginalUrl.Create("HTTP://Example.COM:80/Path/Sub/");
        var customPort = OriginalUrl.Create("http://Example.COM:8080/Path/Sub?x=1&y=2");

        Assert.Equal("http://example.com/Path/Sub/", defaultPort.Value);
        Assert.Equal("http://example.com:8080/Path/Sub?x=1&y=2", customPort.Value);
    }

    [Fact]
    public void NormalizeAndHash_ProducesIdenticalDeterministicHash_ForEquivalentNormalizedUrls()
    {
        var first = OriginalUrl.Create("HTTPS://EXAMPLE.COM:443/Docs/Page?b=2&a=1#frag1");
        var second = OriginalUrl.Create("https://example.com/Docs/Page?b=2&a=1#frag2");

        Assert.Equal(first.Value, second.Value);
        Assert.Equal(first.Hash, second.Hash);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" https://example.com")]
    [InlineData("https://example.com\n")]
    [InlineData("https://example.com\t/path")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<h1>hi</h1>")]
    [InlineData("file:///etc/passwd")]
    [InlineData("ftp://example.com/file")]
    [InlineData("/relative/path")]
    public void TryCreate_RejectsInvalidOrDisallowedUrls(string? rawUrl)
    {
        var success = OriginalUrl.TryCreate(rawUrl, "localhost", [], out var result, out var error);

        Assert.False(success);
        Assert.Null(result);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void TryCreate_RejectsUrlsExceeding2048Characters()
    {
        var tooLong = "https://example.com/" + new string('a', UrlNormalizer.MaxUrlLength);

        var success = OriginalUrl.TryCreate(tooLong, null, null, out var result, out var error);

        Assert.False(success);
        Assert.Null(result);
        Assert.Contains("2048", error);
    }

    [Theory]
    [InlineData("https://LOCALHOST/abc")]
    [InlineData("http://sho.rt:8080/abc")]
    [InlineData("https://blocked.example.com/path")]
    public void TryCreate_RejectsSelfHostAndBlockedHostsCaseInsensitively(string rawUrl)
    {
        var success = OriginalUrl.TryCreate(
            rawUrl,
            publicBaseHost: "localhost",
            blockedHosts: ["SHO.RT", "Blocked.Example.Com"],
            out var result,
            out var error);

        Assert.False(success);
        Assert.Null(result);
        Assert.NotNull(error);
    }
}
