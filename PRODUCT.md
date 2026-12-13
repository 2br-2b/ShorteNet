# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

- **Managers:** John plus a few trusted people, gated by membership in an Authentik group via OIDC SSO. They create short links, delete them, and check who clicked.
- **Clickers:** anyone who receives a short link. They never see a ShorteNet page; they get a 302 to the target (or a bare 404).

## Product Purpose

Self-hosted URL shortening. A manager pastes a long `http(s)` URL and gets back `https://<host>/<code>`. Every click is recorded with its time, IP address, and user agent, and managers can review those clicks per link. Success means short links are quick to make, always resolve, and are counted accurately.

## Positioning

Minimal and self-hosted on John's homelab k3s cluster, with SSO through his existing Authentik. Click logs stay on his own infrastructure rather than with a hosted shortener. (This is inferred from the README and code; the user's own framing was just "URL shortening.")

## Operating Context

- Deployed with a Helm chart behind Cloudflare, cloudflared, and Traefik; it's a single container with SQLite on a `/data` volume.
- Managers reach it in a browser through an Authentik login. The admin surface has two screens:
  - **Links** (`/`): a create form plus a table of short link, target, created time, click count, and a delete button.
  - **Clicks** (`/-/clicks/{code}`): per-click time, IP, and user agent.
- Managers share short links outside the product, e.g. in chats or documents.

## Capabilities and Constraints

- **Codes:** 7 characters from `23456789abcdefghjkmnpqrstuvwxyz`. Ambiguous characters are excluded so a code can be read aloud or retyped. Matching is case-insensitive.
- **Targets:** only absolute `http`/`https` URLs are accepted. Any other input gets "Enter a full http:// or https:// URL."
- **Redirects:** always 302, never 301, so that every click reaches the server and is counted. Every response sends `Cache-Control: no-store` and `Referrer-Policy: no-referrer`.
- **Rendering:** server-rendered HTML from C# string templates (`src/ShorteNet/Pages.cs`), with one inline `<style>` allowed by a SHA-256 hash in the CSP. There are no external assets, fonts, or images, and there is no build step.
- **JavaScript:** no JS is preferred. Small, hashed inline scripts are acceptable when they clearly earn their place, and must keep the strict CSP (no `'unsafe-inline'`, no third-party origins).
- **Forms:** every mutating form carries an antiforgery token. Deleting a link also deletes its clicks.
- **Times:** shown as UTC (`yyyy-MM-dd HH:mm:ss UTC`).
- **Terminology:** "short link", "target", "code", "clicks".
- **Out of scope today:** custom codes, link editing, expiry, QR codes, and analytics beyond the raw click log. Treat these as undecided rather than planned.

## Brand Commitments

The product name is **ShorteNet** (that exact casing).

## Evidence on Hand

There are no screenshots, testimonials, metrics, or marketing copy. Don't fabricate any.

## Product Principles

1. Minimal surface: two admin screens and a redirect. Add features only when a manager needs them.
2. Every click counts: nothing should cache or short-circuit the redirect path.
3. Privacy and security first: strict CSP, no third parties, no referrer leakage. Click data is visible only to signed-in managers.
4. Self-hosted and dependency-light: one container and SQLite, with nothing external at runtime.
