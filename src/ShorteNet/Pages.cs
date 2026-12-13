using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace ShorteNet;

public static class Pages
{
    // CSP source for the one inline <style>, so the policy needs no 'unsafe-inline'.
    public static readonly string StyleSource = $"'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Css)))}'";

    public static string Index(IReadOnlyList<Link> links, string baseUrl, string antiforgeryToken, string? error)
    {
        var token = TokenField(antiforgeryToken);
        var rows = string.Concat(links.Select(link => $"""
            <tr>
              <td><a href="/{E(link.Code)}">{E(baseUrl)}/{E(link.Code)}</a></td>
              <td class="url">{E(link.Url)}</td>
              <td>{Time(link.CreatedAt)}</td>
              <td><a href="/-/clicks/{E(link.Code)}">{link.ClickCount}</a></td>
              <td><form method="post" action="/-/delete">{token}<input type="hidden" name="code" value="{E(link.Code)}"><button class="danger">Delete</button></form></td>
            </tr>
            """));
        var list = links.Count == 0
            ? """<p class="muted">No links yet.</p>"""
            : $"""
              <table>
                <thead><tr><th>Short link</th><th>Target</th><th>Created</th><th>Clicks</th><th></th></tr></thead>
                <tbody>{rows}</tbody>
              </table>
              """;
        var errorLine = error is null ? "" : $"""<p class="error">{E(error)}</p>""";

        return Layout("Links", $"""
            <form class="create" method="post" action="/">
              {token}
              <input type="url" name="url" placeholder="https://example.com/a/very/long/link" required autofocus>
              <input type="text" name="code" placeholder="custom code (optional)" maxlength="64" pattern="[A-Za-z0-9][A-Za-z0-9_\-]*" title="Letters, digits, - or _, starting with a letter or digit">
              <button>Shorten</button>
            </form>
            {errorLine}
            {list}
            """);
    }

    public static string Clicks(Link link, IReadOnlyList<Click> clicks)
    {
        var rows = string.Concat(clicks.Select(click =>
            $"<tr><td>{Time(click.ClickedAt)}</td><td>{E(click.Ip ?? "unknown")}</td><td class=\"url\">{E(click.UserAgent ?? "unknown")}</td></tr>"));
        var list = clicks.Count == 0
            ? """<p class="muted">No clicks yet.</p>"""
            : $"<table><thead><tr><th>Clicked</th><th>IP address</th><th>User agent</th></tr></thead><tbody>{rows}</tbody></table>";

        return Layout($"Clicks for {link.Code}", $"""
            <p><a href="/">&larr; All links</a></p>
            <h1>/{E(link.Code)}</h1>
            <p class="url">{E(link.Url)}</p>
            {list}
            """);
    }

    static string Layout(string title, string body) => $$"""
        <!doctype html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{{E(title)}} - ShorteNet</title>
        <style>{{Css}}</style>
        </head>
        <body>
        <header><a href="/">ShorteNet</a></header>
        <main>{{body}}</main>
        </body>
        </html>
        """;

    const string Css = """
        :root { color-scheme: dark; --bg: #071330; --panel: #0c1f4a; --line: #1c3a7a; --text: #e8eeff; --muted: #93a8d8; --accent: #3b82f6; --link: #8ab4ff; --danger: #ff6b6b; }
        * { box-sizing: border-box; }
        body { margin: 0; font: 16px/1.5 system-ui, sans-serif; background: var(--bg); color: var(--text); }
        header { padding: 1rem 1.5rem; background: var(--panel); border-bottom: 1px solid var(--line); }
        header a { color: var(--text); font-weight: 700; text-decoration: none; }
        main { max-width: 960px; margin: 0 auto; padding: 1.5rem; }
        a { color: var(--link); }
        h1 { font-size: 1.4rem; }
        form.create { display: flex; gap: .5rem; margin-bottom: 1.5rem; }
        form.create input { padding: .6rem .8rem; border: 1px solid var(--line); border-radius: 6px; background: var(--panel); color: var(--text); }
        input[type=url] { flex: 1; }
        input[name=code] { width: 14rem; }
        button { padding: .6rem 1rem; border: 0; border-radius: 6px; background: var(--accent); color: #fff; cursor: pointer; }
        button.danger { padding: .3rem .7rem; background: transparent; color: var(--danger); border: 1px solid var(--danger); }
        table { width: 100%; border-collapse: collapse; }
        th, td { padding: .5rem; border-bottom: 1px solid var(--line); text-align: left; vertical-align: top; }
        th { color: var(--muted); font-weight: 600; }
        .url { overflow-wrap: anywhere; }
        .error { color: var(--danger); }
        .muted { color: var(--muted); }
        """;

    static string TokenField(string token) =>
        $"""<input type="hidden" name="__RequestVerificationToken" value="{E(token)}">""";

    static string Time(DateTimeOffset time) =>
        time.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);

    static string E(string text) => WebUtility.HtmlEncode(text);
}
