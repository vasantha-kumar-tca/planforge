# 0028. Self-hosted web fonts come from Fontsource npm packages

- **Status**: Accepted
- **Date**: 2026-11-30
- **Extends**: [ADR 0027](0027-run-the-whole-app-from-docker-compose-for-demos.md) (nginx serves
  the built Angular files and caches hashed assets as immutable)

## Context

The approved "Drafting Table" visual direction
([docs/ux/visual-direction.md](../ux/visual-direction.md), Direction C) uses two fonts that
operating systems do not ship. **Inter** is for text and numbers, and it needs the `tnum`
feature for tabular digits. **Source Serif 4** is for page titles. Both are under the SIL Open
Font License 1.1. These are the first web fonts in the app, so how we add them becomes the
pattern for later fonts too.

Forces:

- The app must work offline in Docker, and the browser must not call third-party hosts
  (ADR 0027, blueprint NFR-6). A font CDN is out.
- nginx caches every `*.woff`/`*.woff2` for a year as `immutable`
  ([default.conf.template](../../src/web/nginx/default.conf.template)). That is only safe for
  files whose names contain a content hash. Angular hashes files that are referenced from
  styles, but it copies files in `public/` without a hash.
- OFL requires the copyright and licence notice to travel with the font files.
- Every new package must be justified (`.claude/rules/no-shortcuts.md`). The download should
  stay small: latin subset, only the weights the tokens use.

The full evaluation, with sizes and alternatives, is in
[docs/dependencies/fonts.md](../dependencies/fonts.md).

## Decision

- We add the static Fontsource packages `@fontsource/inter` (5.3.0) and
  `@fontsource/source-serif-4` (5.3.1) to `src/web` `dependencies`.
- We reference only the latin-subset CSS for the weights the design tokens use: Inter
  `latin-400.css`, `latin-500.css` and `latin-600.css`, and Source Serif 4 `latin-600.css`.
  These entries go in the `styles` array of `angular.json`, before `src/styles.scss`. The
  build copies the referenced font files into `media/` with a content hash, so the existing
  nginx rule caches them correctly, with no nginx change.
- Tokens use the family names the packages declare (`"Inter"`, `"Source Serif 4"`) with system
  fallbacks, and only weights that are loaded. We keep `font-display: swap`, which the package
  CSS sets. We do not preload the fonts.
- The licence notice comes from the package `LICENSE` files through Angular's licence
  extraction (`3rdpartylicenses.txt`).
- Pattern for later fonts: add a Fontsource package, reference the subset and weight CSS files
  in `angular.json`. Never put fonts in `public/`, and never load them from a CDN.

User decisions recorded at acceptance (2026-11-30):

- **The SIL OFL 1.1 licence is accepted** for both fonts. OFL is not one of the code licences
  the `evaluate-dependency` checklist lists (MIT, Apache-2.0, BSD), so this needed the user's
  approval. It is the standard permissive font licence and allows bundling as long as the
  notice ships with the files.
- **Latin subset only is accepted.** Characters outside it, such as Polish "ł", render in the
  system fallback font. We do not add the latin-ext subset now; doing so later is one more
  `angular.json` line per weight.

## Alternatives considered

- **Commit woff2 files under `src/web/public/fonts` with hand-written `@font-face`**: no
  package, but the files get no hash. Under the year-long immutable nginx rule, browsers would
  keep an old font after an update unless we rename the file or add an nginx exception. We
  would also have to update the files by hand and commit the OFL text ourselves.
- **Fontsource variable packages (`@fontsource-variable/*`)**: two files of about the same total
  size (about 99 KB versus about 94 KB), and any weight available. But they rename the families
  to `"Inter Variable"` and `"Source Serif 4 Variable"`, and their only CSS entry references
  all seven subsets, so 14 font files land in `dist`. For three fixed weights the static
  packages are simpler.
- **Google Fonts CDN or Angular `inlineFonts`**: breaks offline use and calls a third party.
- **The official Inter release files**: they keep every OpenType feature, but they are much
  larger unless we add our own subsetting step. This is the fallback if the Fontsource Inter
  files turn out not to support `tnum` (see Consequences).

## Consequences

- Positive: four small same-origin files, about 94 KB, cached for a year; updates go through
  `npm`; no nginx or Dockerfile change; the licence notice ships automatically.
- Negative: two packages to keep current. Characters outside the latin subset (for example
  Polish "ł") render in the fallback font. A new weight needs one more `angular.json` line.
  The text first appears in the fallback font and swaps when the font arrives.
- Risk: Fontsource does not document which OpenType features its Google-sourced files keep.
  The first frontend step must check that `tabular-nums` works in Inter. If it does not, this
  ADR is revisited before merge.
- Enforcement: review checks that fonts come only from `angular.json` style entries (nothing
  under `public/fonts`, no external font URLs in `index.html` or styles), that the tokens only
  use loaded weights, and that `3rdpartylicenses.txt` in the production build lists both
  packages.
