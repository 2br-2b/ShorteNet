using System.Text.RegularExpressions;

namespace ShorteNet.Tests;

public sealed class PagesTests
{
    static readonly DateTimeOffset Created = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Fact]
    public void IndexEscapesUserContent()
    {
        var link = new Link("abc2345", "https://x.test/?q=<script>&a='b'", Created, 0);

        var html = Pages.Index([link], "https://s.test", "token", error: null);

        Assert.DoesNotContain("<script>", html);
        Assert.Contains("https://x.test/?q=&lt;script&gt;&amp;a=&#39;b&#39;", html);
    }

    [Fact]
    public void IndexShowsEmptyState() =>
        Assert.Contains("No links yet.", Pages.Index([], "https://s.test", "token", error: null));

    [Fact]
    public void IndexShowsShortUrlClickCountAndClicksLink()
    {
        var html = Pages.Index([new Link("abc2345", "https://example.com/", Created, 42)], "https://s.test", "token", null);

        Assert.Contains("https://s.test/abc2345", html);
        Assert.Contains("""<a href="/-/clicks/abc2345">42</a>""", html);
        Assert.Contains("2026-01-02 03:04:05 UTC", html);
    }

    [Fact]
    public void EveryFormCarriesTheAntiforgeryToken()
    {
        Link[] links = [new("abc2345", "https://example.com/1", Created, 0), new("def6789", "https://example.com/2", Created, 0)];

        var html = Pages.Index(links, "https://s.test", "tok-123", null);

        Assert.Equal(Regex.Matches(html, "<form").Count, Regex.Matches(html, "value=\"tok-123\"").Count);
        Assert.Equal(links.Length + 1, Regex.Matches(html, "<form").Count);
    }

    [Fact]
    public void IndexShowsEncodedError() =>
        Assert.Contains("""<p class="error">Bad &lt;url&gt;</p>""", Pages.Index([], "https://s.test", "t", "Bad <url>"));

    [Fact]
    public void PagesUseTheDeepBlueTheme() =>
        Assert.Contains("--bg: #071330", Pages.Index([], "https://s.test", "t", null));

    [Fact]
    public void ClicksPageShowsTimesInUtcAndIps()
    {
        var link = new Link("abc2345", "https://example.com/", Created, 2);
        // 03:04:05 at -05:00 is 08:04:05 UTC (Wolfram).
        Click[] clicks = [new(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(-5)), "203.0.113.9", "curl/8.0"), new(Created, null, null)];

        var html = Pages.Clicks(link, clicks);

        Assert.Contains("<td>2026-01-02 08:04:05 UTC</td><td>203.0.113.9</td>", html);
        Assert.Contains("<td>unknown</td>", html);
    }

    [Fact]
    public void ClicksPageShowsEmptyState() =>
        Assert.Contains("No clicks yet.", Pages.Clicks(new Link("abc2345", "https://example.com/", Created, 0), []));
}
