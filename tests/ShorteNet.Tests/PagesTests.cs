using System.Text.RegularExpressions;

namespace ShorteNet.Tests;

public sealed class PagesTests
{
    static readonly DateTimeOffset Created = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Fact]
    public void LinksEscapesUserContent()
    {
        var link = new Link("abc2345", "https://x.test/?q=<script>&a='b'", Created, 0);

        var html = Pages.Links([link], "token");

        Assert.DoesNotContain("<script>&", html);
        Assert.Contains("https://x.test/?q=&lt;script&gt;&amp;a=&#39;b&#39;", html);
    }

    [Fact]
    public void LinksShowsEmptyState() =>
        Assert.Contains("No links yet.", Pages.Links([], "token"));

    [Fact]
    public void LinksShowsShortLinkClickCountAndClicksLink()
    {
        var html = Pages.Links([new Link("abc2345", "https://example.com/", Created, 42)], "token");

        Assert.Contains("""href="/abc2345">/abc2345</a>""", html);
        Assert.Contains("""<a href="/-/clicks/abc2345">42</a>""", html);
        Assert.Contains("2026-01-02 03:04:05 UTC", html);
    }

    [Fact]
    public void EveryFormCarriesTheAntiforgeryToken()
    {
        Link[] links = [new("abc2345", "https://example.com/1", Created, 0), new("def6789", "https://example.com/2", Created, 0)];

        var html = Pages.Links(links, "tok-123") + Pages.Home("https://s.test", "tok-123", made: null, error: null);

        Assert.Equal(Regex.Matches(html, "<form").Count, Regex.Matches(html, "value=\"tok-123\"").Count);
        Assert.Equal(links.Length + 1, Regex.Matches(html, "<form").Count);
    }

    [Fact]
    public void HomeShowsEncodedError() =>
        Assert.Contains("""<p class="error" role="alert">Bad &lt;url&gt;</p>""", Pages.Home("https://s.test", "t", made: null, "Bad <url>"));

    [Fact]
    public void PagesUseTheDeepBlueTheme() =>
        Assert.Contains("--bg: #071330", Pages.Home("https://s.test", "t", made: null, error: null));

    [Fact]
    public void ClicksPageShowsTimesInUtcAndIps()
    {
        var link = new Link("abc2345", "https://example.com/", Created, 2);
        // 03:04:05 at -05:00 is 08:04:05 UTC (Wolfram).
        Click[] clicks = [new(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(-5)), "203.0.113.9", "curl/8.0"), new(Created, null, null)];

        var html = Pages.Clicks(link, clicks);

        Assert.Contains("""<td><time datetime="2026-01-02T08:04:05Z">2026-01-02 08:04:05 UTC</time></td><td>203.0.113.9</td>""", html);
        Assert.Contains("<td>unknown</td>", html);
    }

    [Fact]
    public void ClicksPageShowsEmptyState() =>
        Assert.Contains("No clicks yet.", Pages.Clicks(new Link("abc2345", "https://example.com/", Created, 0), []));
}
