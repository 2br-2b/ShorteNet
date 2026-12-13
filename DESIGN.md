# Design

The visual system for ShorteNet's admin pages, as built in `src/ShorteNet/Pages.cs`. Product facts live in `PRODUCT.md`.

## Idea

The home page works like a search engine's front page: the name, one form in the middle of the page, and nothing else, because making a link is the main job. Everything else (the link list and the click logs) is one click away under **All links**.

## Pages

| Route | Page | Contents |
|---|---|---|
| `/` | Home | The wordmark, a wide long-link bubble (`https://…`) beside a small `/code` bubble, Shorten, and the hint "Leave the code blank for a random one." After a link is made, the page shows the new link below the form with a Copy button. |
| `/-/links` | All links | Table of short link, target, created time, clicks (links to the click log) and Delete. |
| `/-/clicks/{code}` | Clicks | Code as the heading, target below it, then a table of time, IP and user agent. |

- The home page's top bar shows only **All links**. Other pages also show the **ShorteNet** name on the left, linking home.
- After Shorten, the app redirects to `/?made=<code>`. That makes the new link visible, and leaves the form empty for the next one.
- When a link is rejected (bad URL, invalid code, or a code that's taken), the form comes back with the typed values still in it, and the error appears under the bubbles.

## Colour

Restrained: one deep-navy ground, slightly lighter navy panels, and one blue accent used only for the primary action and focus.

| Token | Value | Use |
|---|---|---|
| `--bg` | `#071330` | Page ground. John chose to keep this colour from the old design. |
| `--panel` | `#0c1f4a` | Input bubbles |
| `--raised` | `#13295c` | Secondary button (Copy) |
| `--line` | `#1c3a7a` | Table rules, dividers |
| `--field-line` | `#3d62b0` | Bubble borders (3.12:1 on `--bg`) |
| `--text` | `#e8eeff` | Primary text |
| `--muted` | `#93a8d8` | Secondary text, placeholders (7.72:1 on `--bg`, 6.74:1 on `--panel`) |
| `--accent` / `--accent-hover` | `#2563eb` / `#1d4ed8` | Shorten button (white text 5.17:1), focus border |
| `--link` | `#8ab4ff` | Links, focus outline (8.78:1) |
| `--danger` | `#ff8a8a` | Errors, Delete (8.08:1) |

Contrast ratios were computed with the WCAG relative-luminance formula.

## Type

- **Font:** the system UI font only, with no web fonts. This keeps the CSP closed to font loading.
- **Sizes:**
  - wordmark: 3.5rem on desktop, 2.5rem on a phone
  - page headings: 1.5rem
  - the new short link: 1.375rem, weight 600
  - body text: 1rem
  - tables: 0.9375rem
  - table headers and hints: 0.8125–0.875rem
- **Numbers:** counts and times use tabular figures.

## Components

- **Bubble (`.pill`):** a fully rounded input with a 1px `--field-line` border.
  - On hover, the border turns `--muted`.
  - On focus, the border turns `--accent` and a 3px accent ring appears.
  - The code bubble is 9.5rem wide, with a fixed `/` prefix.
- **Primary button:** `--accent` fill, white semibold text, 8px radius.
- **Copy:** `--raised` fill, bordered. It is hidden until the script runs, and then reads "Copied" or "Copy failed".
- **Delete:** red text with no border until hover.
- **Motion:** colour and border transitions at 150ms ease-out, plus one moment. When a link has just been made, it rises in from a slight blur (450ms). Its divider line draws outward from the centre in the accent blue, then settles to `--line` (600ms). Both use `cubic-bezier(.16, 1, .3, 1)` and are off under `prefers-reduced-motion`.

## Responsive

- **Under 600px:**
  - the two bubbles stack, with the code bubble full width under the long link
  - the Created column is hidden
  - targets in the All links table are cut to one line, with the full URL in a tooltip
- **Click log:** times never wrap.

## Constraints

- **CSP:** one inline `<style>` and one inline `<script>`, each allowed by its SHA-256 hash (`Pages.StyleSource`, `Pages.ScriptSource`). There's no `'unsafe-inline'` and no external origin.
- **JavaScript:** one script does two things: it shows the Copy button, and it rewrites each `<time>` into the reader's time zone (e.g. `2026-12-12 16:04:05 EST`), keeping the UTC text as a tooltip. Without script, the pages show UTC and work fully.
- **New tab:** the just-made link opens in a new tab (`rel="noopener"`). Following it counts as a click.
