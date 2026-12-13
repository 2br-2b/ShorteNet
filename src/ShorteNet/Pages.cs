using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace ShorteNet;

public static class Pages
{
    // CSP sources for the one inline <style> and <script>, so the policy needs no 'unsafe-inline'.
    public static readonly string StyleSource = HashSource(Css);
    public static readonly string ScriptSource = HashSource(Js);

    public static string Home(string baseUrl, string antiforgeryToken, Link? made, string? error, string? url = null, string? code = null)
    {
        var errorLine = error is null ? "" : $"""<p class="error" role="alert">{E(error)}</p>""";
        var madeBlock = made is null ? "" : $"""
            <section class="made" aria-label="New short link">
              <div>
                <a href="/{E(made.Code)}" target="_blank" rel="noopener">{E(baseUrl)}/{E(made.Code)}</a>
                <p title="{E(made.Url)}">{E(made.Url)}</p>
              </div>
              <button class="copy" type="button" data-copy="{E(baseUrl)}/{E(made.Code)}" hidden>Copy</button>
            </section>
            """;

        return Layout("New link", showBrand: false, $"""
            <div class="home">
              <h1>ShorteNet</h1>
              <form class="create" method="post" action="/">
                {TokenField(antiforgeryToken)}
                <div class="fields">
                  <label class="pill url"><input type="url" name="url" value="{E(url ?? "")}" placeholder="https://…" aria-label="Long link" required autofocus></label>
                  <label class="pill code"><span aria-hidden="true">/</span><input type="text" name="code" value="{E(code ?? "")}" placeholder="code" aria-label="Short code (optional)" maxlength="64" pattern="[A-Za-z0-9][A-Za-z0-9_\-]*" title="Letters, digits, - or _, starting with a letter or digit" autocapitalize="none" autocomplete="off" spellcheck="false"></label>
                </div>
                {errorLine}
                <button class="primary">Shorten et!</button>
                <p class="hint">Leave the code blank for a random one.</p>
              </form>
              {madeBlock}
            </div>
            """);
    }

    public static string Links(IReadOnlyList<Link> links, string antiforgeryToken)
    {
        var token = TokenField(antiforgeryToken);
        var rows = string.Concat(links.Select(link => $"""
            <tr>
              <td><a class="short" href="/{E(link.Code)}">/{E(link.Code)}</a></td>
              <td class="url clip" title="{E(link.Url)}">{E(link.Url)}</td>
              <td class="time">{Time(link.CreatedAt)}</td>
              <td class="num"><a href="/-/clicks/{E(link.Code)}">{link.ClickCount}</a></td>
              <td class="num"><form method="post" action="/-/delete">{token}<input type="hidden" name="code" value="{E(link.Code)}"><button class="danger">Delete</button></form></td>
            </tr>
            """));
        var list = links.Count == 0
            ? """<p class="muted">No links yet. <a href="/">Make one</a>.</p>"""
            : $"""
              <table>
                <thead><tr><th>Short link</th><th>Target</th><th class="time">Created</th><th class="num">Clicks</th><th><span class="sr">Delete</span></th></tr></thead>
                <tbody>{rows}</tbody>
              </table>
              """;

        return Layout("All links", showBrand: true, $"""
            <div class="page">
              <h1>All links</h1>
              {list}
            </div>
            """);
    }

    public static string Clicks(Link link, IReadOnlyList<Click> clicks)
    {
        var rows = string.Concat(clicks.Select(click =>
            $"<tr><td>{Time(click.ClickedAt)}</td><td>{E(click.Ip ?? "unknown")}</td><td class=\"url\">{E(click.UserAgent ?? "unknown")}</td></tr>"));
        var list = clicks.Count == 0
            ? """<p class="muted">No clicks yet.</p>"""
            : $"<table class=\"clicks\"><thead><tr><th>Clicked</th><th>IP address</th><th>User agent</th></tr></thead><tbody>{rows}</tbody></table>";

        return Layout($"Clicks for {link.Code}", showBrand: true, $"""
            <div class="page">
              <h1>/{E(link.Code)}</h1>
              <p class="target">{E(link.Url)}</p>
              {list}
            </div>
            """);
    }

    // The home page is the wordmark itself, so its bar carries only the way to the list.
    static string Layout(string title, bool showBrand, string body) => $$"""
        <!doctype html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{{E(title)}} - ShorteNet</title>
        <style>{{Css}}</style>
        </head>
        <body>
        <nav>{{(showBrand ? """<a class="brand" href="/">ShorteNet</a>""" : "")}}<a href="/-/links">All links</a></nav>
        <main>{{body}}</main>
        <script>{{Js}}</script>
        </body>
        </html>
        """;

    const string Css = """
        :root { color-scheme: dark; --bg: #071330; --panel: #0c1f4a; --raised: #13295c; --line: #1c3a7a; --field-line: #3d62b0; --text: #e8eeff; --muted: #93a8d8; --accent: #2563eb; --accent-hover: #1d4ed8; --link: #8ab4ff; --danger: #ff8a8a; }
        * { box-sizing: border-box; }
        ::selection { background: var(--accent); color: #fff; }
        body { margin: 0; font: 16px/1.5 system-ui, sans-serif; background: var(--bg); color: var(--text); caret-color: var(--link); }
        a { color: var(--link); text-underline-offset: .2em; }
        :focus-visible { outline: 2px solid var(--link); outline-offset: 2px; }
        button { font: inherit; border-radius: 8px; cursor: pointer; transition: background-color .15s ease-out, border-color .15s ease-out; }
        nav { display: flex; justify-content: flex-end; align-items: center; gap: 1.25rem; padding: 1rem 1.5rem; font-size: .9375rem; }
        nav a { color: var(--muted); text-decoration: none; }
        nav a:hover { color: var(--text); text-decoration: underline; }
        nav .brand { margin-right: auto; color: var(--text); font-weight: 700; font-size: 1.0625rem; }
        .sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }

        .home { display: flex; flex-direction: column; align-items: center; padding: 16vh 1rem 3rem; }
        .home h1 { margin: 0 0 1.75rem; font-size: 3.5rem; line-height: 1.1; letter-spacing: -.02em; }
        form.create { width: 100%; max-width: 40rem; display: flex; flex-direction: column; align-items: center; }
        .fields { width: 100%; display: flex; gap: .625rem; }
        .pill { display: flex; align-items: center; border: 1px solid var(--field-line); border-radius: 999px; background: var(--panel); transition: border-color .15s ease-out, box-shadow .15s ease-out; }
        .pill:hover { border-color: var(--muted); }
        .pill:focus-within { border-color: var(--accent); box-shadow: 0 0 0 3px rgb(37 99 235 / .35); }
        .pill input { flex: 1; width: 100%; min-width: 0; padding: .8rem 1.25rem; border: 0; background: transparent; color: var(--text); font: inherit; outline: none; }
        .pill input::placeholder { color: var(--muted); opacity: 1; }
        .pill.url { flex: 1; min-width: 0; }
        .pill.code { flex: 0 0 9.5rem; }
        .pill.code span { padding-left: 1.1rem; }
        .pill.code input { padding-left: .1rem; }
        .primary { margin-top: 1.5rem; padding: .65rem 1.5rem; border: 0; background: var(--accent); color: #fff; font-weight: 600; }
        .primary:hover { background: var(--accent-hover); }
        .hint { margin: 1rem 0 0; font-size: .875rem; color: var(--muted); }
        .error { margin: .875rem 0 0; color: var(--danger); }
        .made { position: relative; width: 100%; max-width: 40rem; margin-top: 2.25rem; padding-top: 1.25rem; display: flex; align-items: center; gap: 1rem; animation: made-in .45s cubic-bezier(.16, 1, .3, 1) both; }
        .made::before { content: ""; position: absolute; inset: 0 0 auto; height: 1px; background: var(--line); animation: made-rule .6s cubic-bezier(.16, 1, .3, 1) both; }
        @keyframes made-in { from { opacity: 0; transform: translateY(.5rem); filter: blur(3px); } }
        @keyframes made-rule { from { transform: scaleX(0); background: var(--accent); } }
        @media (prefers-reduced-motion: reduce) { .made, .made::before { animation: none; } }
        .made div { flex: 1; min-width: 0; }
        .made a { font-size: 1.375rem; font-weight: 600; color: var(--text); text-decoration: none; overflow-wrap: anywhere; }
        .made a:hover { text-decoration: underline; }
        .made p { margin: .2rem 0 0; font-size: .875rem; color: var(--muted); overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
        .copy { padding: .5rem 1.1rem; border: 1px solid var(--field-line); background: var(--raised); color: var(--text); }
        .copy:hover { border-color: var(--muted); }

        .page { max-width: 60rem; margin: 0 auto; padding: .5rem 1.5rem 3rem; }
        .page h1 { margin: .5rem 0 1.25rem; font-size: 1.5rem; }
        .target { margin: -.75rem 0 1.5rem; color: var(--muted); overflow-wrap: anywhere; }
        table { width: 100%; border-collapse: collapse; font-size: .9375rem; }
        th, td { padding: .6rem .5rem; border-bottom: 1px solid var(--line); text-align: left; vertical-align: top; }
        th { color: var(--muted); font-size: .8125rem; font-weight: 600; }
        .short { font-weight: 600; text-decoration: none; overflow-wrap: break-word; }
        .short:hover { text-decoration: underline; }
        .url { color: var(--muted); overflow-wrap: anywhere; }
        .time { color: var(--muted); white-space: nowrap; font-variant-numeric: tabular-nums; }
        .clicks td:first-child { white-space: nowrap; font-variant-numeric: tabular-nums; }
        .num { text-align: right; font-variant-numeric: tabular-nums; }
        .danger { padding: .2rem .7rem; border: 1px solid transparent; background: transparent; color: var(--danger); font-size: .875rem; }
        .danger:hover { border-color: var(--danger); }
        .muted { color: var(--muted); }

        @media (max-width: 600px) {
          nav { padding: .875rem 1rem; }
          .home { padding-top: 10vh; }
          .home h1 { font-size: 2.5rem; }
          .fields { flex-direction: column; }
          .pill.code { flex-basis: auto; }
          .page { padding: .25rem 1rem 2rem; }
          .page .time { display: none; }
          .clip { max-width: 0; width: 100%; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
        }
        """;

    // The Copy button stays hidden without script, where the link text can still be selected by hand.
    // Times are rendered in UTC because only the browser knows the reader's time zone; the UTC text stays as a tooltip.
    const string Js = """
        const localTime = new Intl.DateTimeFormat("sv-SE", { dateStyle: "short", timeStyle: "medium" });
        const zoneName = new Intl.DateTimeFormat(undefined, { timeZoneName: "short" });
        for (const time of document.querySelectorAll("time[datetime]")) {
          const date = new Date(time.dateTime);
          const zone = zoneName.formatToParts(date).find(part => part.type === "timeZoneName")?.value ?? "";
          time.title = time.textContent;
          time.textContent = `${localTime.format(date)} ${zone}`;
        }

        for (const button of document.querySelectorAll("button[data-copy]")) {
          button.hidden = false;
          button.addEventListener("click", async () => {
            try {
              await navigator.clipboard.writeText(button.dataset.copy);
              button.textContent = "Copied";
            } catch {
              button.textContent = "Copy failed";
            }
          });
        }
        """;

    static string HashSource(string inline) =>
        $"'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(inline)))}'";

    static string TokenField(string token) =>
        $"""<input type="hidden" name="__RequestVerificationToken" value="{E(token)}">""";

    static string Time(DateTimeOffset time) =>
        $"""<time datetime="{time.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)}">{time.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture)}</time>""";

    static string E(string text) => WebUtility.HtmlEncode(text);
}
