using System.Net;
using System.Text.RegularExpressions;

namespace ShorteNet.Tests;

public sealed class EndpointTests
{
    [Fact]
    public async Task HealthCheckIsPublic()
    {
        using var factory = new ShortenetFactory();

        var response = await factory.CreateAnonymousClient().GetAsync("/-/healthz");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ok", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ShortLinkRedirectsAnonymousVisitorsTemporarily()
    {
        using var factory = new ShortenetFactory();
        var link = factory.Store.Create("https://example.com/target").Link!;

        var response = await factory.CreateAnonymousClient().GetAsync($"/{link.Code}");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("https://example.com/target", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task VisitRecordsClickWithClientIp()
    {
        using var factory = new ShortenetFactory();
        var link = factory.Store.Create("https://example.com/").Link!;

        await factory.CreateAnonymousClient().GetAsync($"/{link.Code}");

        Assert.Equal("192.0.2.10", Assert.Single(factory.Store.Clicks(link.Code)).Ip);
    }

    [Fact]
    public async Task UppercaseVisitRedirectsAndCountsAgainstLowercaseCode()
    {
        using var factory = new ShortenetFactory();
        factory.Store.Create("https://example.com/target", "my-repo");

        var response = await factory.CreateAnonymousClient().GetAsync("/MY-REPO");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("https://example.com/target", response.Headers.Location!.ToString());
        Assert.Single(factory.Store.Clicks("my-repo"));
    }

    [Fact]
    public async Task UnknownCodeReturns404()
    {
        using var factory = new ShortenetFactory();

        var response = await factory.CreateAnonymousClient().GetAsync("/zzzzzzz");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task IndexRequiresSignIn()
    {
        using var factory = new ShortenetFactory();

        var response = await factory.CreateAnonymousClient().GetAsync("/");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateRequiresSignIn()
    {
        using var factory = new ShortenetFactory();

        var response = await factory.CreateAnonymousClient().PostAsync("/", Form(("url", "https://example.com/")));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(factory.Store.List());
    }

    [Fact]
    public async Task IndexListsLinksWithClickCounts()
    {
        using var factory = new ShortenetFactory();
        var link = factory.Store.Create("https://example.com/listed").Link!;
        factory.Store.RecordClick(link.Code, "203.0.113.1", null);

        var html = await factory.CreateSignedInClient().GetStringAsync("/-/links");

        Assert.Contains("https://example.com/listed", html);
        Assert.Contains($"""href="/{link.Code}">/{link.Code}</a>""", html);
        Assert.Contains($"""<a href="/-/clicks/{link.Code}">1</a>""", html);
    }

    [Fact]
    public async Task CreateStoresLinkAndRedirectsHome()
    {
        using var factory = new ShortenetFactory();

        var response = await PostFormAsync(factory.CreateSignedInClient(), "/", ("url", "https://example.com/new"));

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        var link = Assert.Single(factory.Store.List());
        Assert.Equal($"/?made={link.Code}", response.Headers.Location!.ToString());
        Assert.Equal("https://example.com/new", link.Url);
    }

    [Fact]
    public async Task CreateRejectsInvalidUrlWithMessage()
    {
        using var factory = new ShortenetFactory();

        var response = await PostFormAsync(factory.CreateSignedInClient(), "/", ("url", "javascript:alert(1)"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Enter a full http:// or https:// URL.", await response.Content.ReadAsStringAsync());
        Assert.Empty(factory.Store.List());
    }

    [Fact]
    public async Task CreateRejectsMissingAntiforgeryToken()
    {
        using var factory = new ShortenetFactory();

        var response = await factory.CreateSignedInClient().PostAsync("/", Form(("url", "https://example.com/")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(factory.Store.List());
    }

    [Fact]
    public async Task ClicksPageRequiresSignIn()
    {
        using var factory = new ShortenetFactory();
        var link = factory.Store.Create("https://example.com/").Link!;

        var response = await factory.CreateAnonymousClient().GetAsync($"/-/clicks/{link.Code}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DeleteRemovesLinkSoItNoLongerRedirects()
    {
        using var factory = new ShortenetFactory();
        var link = factory.Store.Create("https://example.com/").Link!;
        var client = factory.CreateSignedInClient();

        var response = await PostFormAsync(client, "/-/delete", ("code", link.Code));

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Null(factory.Store.Find(link.Code));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/{link.Code}")).StatusCode);
    }

    [Fact]
    public async Task DeleteUnknownCodeReturns404()
    {
        using var factory = new ShortenetFactory();

        var response = await PostFormAsync(factory.CreateSignedInClient(), "/-/delete", ("code", "zzzzzzz"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DeleteRequiresSignIn()
    {
        using var factory = new ShortenetFactory();
        var link = factory.Store.Create("https://example.com/").Link!;

        var response = await factory.CreateAnonymousClient().PostAsync("/-/delete", Form(("code", link.Code)));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.NotNull(factory.Store.Find(link.Code));
    }

    [Fact]
    public async Task DeleteRejectsMissingAntiforgeryToken()
    {
        using var factory = new ShortenetFactory();
        var link = factory.Store.Create("https://example.com/").Link!;

        var response = await factory.CreateSignedInClient().PostAsync("/-/delete", Form(("code", link.Code)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(factory.Store.Find(link.Code));
    }

    [Fact]
    public async Task ClicksPageListsVisitorIps()
    {
        using var factory = new ShortenetFactory();
        var link = factory.Store.Create("https://example.com/").Link!;
        await factory.CreateAnonymousClient().GetAsync($"/{link.Code}");

        var html = await factory.CreateSignedInClient().GetStringAsync($"/-/clicks/{link.Code}");

        Assert.Contains("<td>192.0.2.10</td>", html);
        Assert.Contains("UTC</time></td>", html);
    }

    [Fact]
    public async Task ClicksPageForUnknownCodeReturns404()
    {
        using var factory = new ShortenetFactory();

        var response = await factory.CreateSignedInClient().GetAsync("/-/clicks/zzzzzzz");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task TrustedProxyChainYieldsRealClientIp()
    {
        using var factory = new ShortenetFactory { RemoteIp = "10.42.1.5" };
        var link = factory.Store.Create("https://example.com/").Link!;
        var client = factory.CreateAnonymousClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.7, 10.42.3.3");

        await client.GetAsync($"/{link.Code}");

        Assert.Equal("203.0.113.7", Assert.Single(factory.Store.Clicks(link.Code)).Ip);
    }

    [Fact]
    public async Task ForwardedForFromUntrustedPeerIsIgnored()
    {
        using var factory = new ShortenetFactory();
        var link = factory.Store.Create("https://example.com/").Link!;
        var client = factory.CreateAnonymousClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.7");

        await client.GetAsync($"/{link.Code}");

        Assert.Equal("192.0.2.10", Assert.Single(factory.Store.Clicks(link.Code)).Ip);
    }

    [Fact]
    public async Task SignedOutVisitorIsSentToSso()
    {
        using var factory = new ShortenetFactory { UseOidc = true };

        var response = await factory.CreateAnonymousClient().GetAsync("/");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        var location = response.Headers.Location!.ToString();
        Assert.StartsWith(ShortenetFactory.AuthorizationEndpoint + "?", location);
        Assert.Contains("client_id=shortenet", location);
        Assert.Contains("redirect_uri=http%3A%2F%2Flocalhost%2Fsignin-oidc", location);
    }

    [Fact]
    public async Task SsoRedirectUsesHttpsBehindTrustedProxy()
    {
        using var factory = new ShortenetFactory { UseOidc = true, RemoteIp = "10.42.1.5" };
        var client = factory.CreateAnonymousClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.7");
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var response = await client.GetAsync("/");

        Assert.Contains("redirect_uri=https%3A%2F%2Flocalhost%2Fsignin-oidc", response.Headers.Location!.ToString());
    }

    // GET / first so the client holds the antiforgery cookie, then post the matching form token.
    static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string path, params (string Name, string Value)[] fields)
    {
        var page = await client.GetStringAsync("/");
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\" value=\"([^\"]+)\"").Groups[1].Value;
        return await client.PostAsync(path, Form([.. fields, ("__RequestVerificationToken", token)]));
    }

    static FormUrlEncodedContent Form(params (string Name, string Value)[] fields) =>
        new(fields.Select(field => KeyValuePair.Create(field.Name, field.Value)));
}
