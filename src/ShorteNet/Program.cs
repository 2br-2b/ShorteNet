using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using ShorteNet;

var builder = WebApplication.CreateBuilder(args);

// Settings are read from the DI IConfiguration (not builder.Configuration) so WebApplicationFactory overrides apply.
builder.Services.AddSingleton(services =>
    new LinkStore(Path.Combine(DataDir(services.GetRequiredService<IConfiguration>()), "shortenet.db")));
builder.Services.AddDataProtection();
builder.Services.AddOptions<KeyManagementOptions>()
    .Configure<IConfiguration, ILoggerFactory>((options, config, loggers) =>
        options.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(Path.Combine(DataDir(config), "keys")), loggers));
builder.Services.AddOptions<ForwardedHeadersOptions>()
    .Configure<IConfiguration>((options, config) =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        // Cloudflare -> cloudflared -> Traefik adds more than one hop; walk back to the first untrusted address.
        options.ForwardLimit = null;
        foreach (var cidr in (config["TrustedProxies"] ?? "10.42.0.0/16").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr));
    });
// Secure whenever the request is HTTPS, which behind the trusted proxy means always in production.
builder.Services.AddAntiforgery(options => options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);
builder.Services.AddAuthorization();
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
    })
    .AddCookie(options =>
    {
        options.Cookie.Name = "shortenet";
        // Lax, not Strict: the browser must send the cookie on the redirect back from Authentik.
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    })
    .AddOpenIdConnect();
builder.Services.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
    .Configure<IConfiguration>((options, config) =>
    {
        options.Authority = config["Oidc:Authority"];
        options.ClientId = config["Oidc:ClientId"];
        options.ClientSecret = config["Oidc:ClientSecret"];
        options.ResponseType = "code";
        options.MapInboundClaims = false;
        options.TokenValidationParameters.NameClaimType = "preferred_username";
    });

var app = builder.Build();
app.Services.GetRequiredService<LinkStore>().EnsureCreated();

app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.Use((context, next) =>
{
    var headers = context.Response.Headers;
    headers.ContentSecurityPolicy = $"default-src 'none'; style-src {Pages.StyleSource}; script-src {Pages.ScriptSource}; frame-ancestors 'none'; base-uri 'none'";
    headers.XFrameOptions = "DENY";
    headers.XContentTypeOptions = "nosniff";
    // Also applies to the redirect, so link targets don't learn which page the short link was clicked on.
    headers["Referrer-Policy"] = "no-referrer";
    // Admin pages show visitor IPs, and a cached redirect would skip click counting.
    // Exactly what antiforgery sets, which otherwise logs a warning on every page it overrides.
    headers.CacheControl = "no-cache, no-store";
    return next(context);
});
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapGet("/-/healthz", () => "ok");

// 302, not 301: browsers cache permanent redirects, and later clicks would never reach us to be counted.
app.MapGet("/{code}", (string code, HttpContext context, LinkStore store) =>
{
    var link = store.Find(code);
    if (link is null) return Results.NotFound();
    store.RecordClick(link.Code, ClientIp(context), context.Request.Headers.UserAgent.ToString() is { Length: > 0 } agent ? agent : null);
    return Results.Redirect(link.Url);
});

var signedIn = app.MapGroup("").RequireAuthorization();

// ?made= names the link just created, so the home page can show it with a Copy button.
signedIn.MapGet("/", ([FromQuery] string? made, HttpContext context, LinkStore store, IAntiforgery antiforgery) =>
    Html(Pages.Home(BaseUrl(context), Token(context, antiforgery), made is null ? null : store.Find(made), error: null)));

signedIn.MapPost("/", ([FromForm] string? url, [FromForm] string? code, HttpContext context, LinkStore store, IAntiforgery antiforgery) =>
{
    var (link, error) = store.Create(url, code);
    if (link is not null) return Results.Redirect($"/?made={Uri.EscapeDataString(link.Code)}");

    var (message, status) = error switch
    {
        CreateError.CodeTaken => ("That short code is already taken.", StatusCodes.Status409Conflict),
        CreateError.InvalidCode => ("Custom codes are up to 64 letters, digits, - or _, starting with a letter or digit.", StatusCodes.Status400BadRequest),
        _ => ("Enter a full http:// or https:// URL.", StatusCodes.Status400BadRequest),
    };
    // The typed values go back into the form so a taken code is one edit away from working.
    return Html(Pages.Home(BaseUrl(context), Token(context, antiforgery), made: null, message, url, code), status);
});

signedIn.MapGet("/-/links", (HttpContext context, LinkStore store, IAntiforgery antiforgery) =>
    Html(Pages.Links(store.List(), Token(context, antiforgery))));

signedIn.MapPost("/-/delete", ([FromForm] string code, LinkStore store) =>
    store.Delete(code) ? Results.Redirect("/-/links") : Results.NotFound());

signedIn.MapGet("/-/clicks/{code}", (string code, LinkStore store) =>
    store.Find(code) is { } link ? Html(Pages.Clicks(link, store.Clicks(code))) : Results.NotFound());

app.Run();

static string DataDir(IConfiguration config) => config["DataDir"] ?? "/data";

static string BaseUrl(HttpContext context) => $"{context.Request.Scheme}://{context.Request.Host}";

static string Token(HttpContext context, IAntiforgery antiforgery) => antiforgery.GetAndStoreTokens(context).RequestToken!;

static IResult Html(string html, int status = StatusCodes.Status200OK) =>
    Results.Content(html, "text/html; charset=utf-8", statusCode: status);

static string? ClientIp(HttpContext context)
{
    var ip = context.Connection.RemoteIpAddress;
    return ip is { IsIPv4MappedToIPv6: true } ? ip.MapToIPv4().ToString() : ip?.ToString();
}

public partial class Program;
