# Dependency evaluation: self-hosted web fonts (Inter, Source Serif 4)

Supports [ADR 0028](../adr/0028-self-hosted-web-fonts-from-fontsource-packages.md) and the
"Drafting Table" visual direction ([docs/ux/visual-direction.md](../ux/visual-direction.md),
Direction C). I evaluated it on 2026-11-30 with the `evaluate-dependency` checklist.
**Nothing has been added to `src/web` yet.**

## Recommendation

| Package | Version | Verdict |
|---|---|---|
| `@fontsource/inter` | 5.3.0 | **ADOPT WITH CONDITIONS** |
| `@fontsource/source-serif-4` | 5.3.1 | **ADOPT WITH CONDITIONS** |

These are the static packages, and we use the latin subset only, in these weights:

| Family | Weights | CSS files referenced from `angular.json` | woff2 bytes |
|---|---|---|---|
| Inter | 400, 500, 600 | `latin-400.css`, `latin-500.css`, `latin-600.css` | 23,664 + 24,272 + 24,452 |
| Source Serif 4 | 600 | `latin-600.css` | 21,532 |

That is about 94 KB in four files. The browser downloads them once and then caches them for a
year. If the final spec also needs Source Serif 4 at 700, that adds one file of 21,716 bytes.

```
Package: @fontsource/inter 5.3.0, @fontsource/source-serif-4 5.3.1   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: the approved direction needs two fonts that Windows and macOS do not ship.
  They must be served from our own origin because the app runs offline behind nginx (ADR 0027).
  Angular can only inline Google or Adobe font CSS from a CDN, so it does not solve this.
  Committing the files ourselves is the other real option; see "Options compared" below.
Licence: the font files are SIL OFL 1.1 (registry metadata "OFL-1.1"); each package ships the
  LICENSE file. OFL allows us to bundle and redistribute the fonts in an app as long as the
  copyright and licence notice go with them. We do not modify the files, so the Reserved
  Font Name clause does not apply. OFL is not one of the code licences our skill lists, but
  it is the standard permissive licence for fonts. The user accepted the OFL licence for
  these two fonts on 2026-11-30 (see "User decisions").
Maintenance: Fontsource publishes from one repository (github.com/fontsource/font-files) with
  automated updates from the upstream sources. Release dates: inter 5.3.0 on 2026-07-19 and
  5.2.8 on 2025-09-17; source-serif-4 5.3.1 on 2026-10-11 and 5.3.0 on 2026-07-19. Downloads
  in the week of 2026-11-23: @fontsource/inter about 8.0 M, @fontsource/source-serif-4
  about 754 k.
Compatibility: the packages contain plain CSS and font files, with no JavaScript, no peer
  dependencies and nothing tied to an Angular or TypeScript version. The @angular/build
  application builder follows url() in global styles and copies each referenced font into
  media/. With "outputHashing": "all" the copied files get a content hash.
Footprint: no transitive dependencies. In node_modules each package holds every subset and
  weight, but only the files our four CSS entries reference end up in dist. Those are the
  woff2 files plus woff fallbacks that browsers never request.
Allowed in: src/web only (dependencies, not devDependencies: the files ship to the browser).
Conditions: see below.
```

## User decisions

Recorded on 2026-11-30, when the user accepted
[ADR 0028](../adr/0028-self-hosted-web-fonts-from-fontsource-packages.md):

1. **SIL OFL 1.1 is accepted** for Inter and Source Serif 4, even though it is not one of the
   code licences the checklist lists.
2. **Latin subset only is accepted.** Characters outside it, such as Polish "ł", fall back to
   the system font. Adding latin-ext later means one more CSS entry per weight and a new size
   check.

## Conditions

1. **Static packages, latin subset, only the four weights above.** We reference them in
   `angular.json` `styles`, before `src/styles.scss`. We do not use `@import` in SCSS: Sass
   treats `@import "x.css"` as a plain CSS import and would not bundle the file. Adding a weight
   later means adding one line and checking the size again.
2. **The family names stay as in the spec**: `"Inter"` and `"Source Serif 4"`. The static
   packages declare exactly these names. Tokens only use weights that are loaded (400/500/600
   for Inter, 600 for Source Serif 4), so the browser never has to fake a bold weight.
3. **Verify `tnum` in the first build.** Fontsource serves the files Google Fonts publishes,
   and Fontsource does not document which OpenType features those files keep
   ([fontsource#915](https://github.com/fontsource/fontsource/issues/915)). The frontend step
   must check that `font-variant-numeric: tabular-nums` makes "111" and "888" the same width in
   Inter. If it does not, stop and come back to the architect. The fallback is option (b) with
   a latin subset of the official Inter release ([rsms/inter](https://github.com/rsms/inter)).
4. **Licence notice ships.** Production builds extract licences (`extractLicenses` is on by
   default outside the development configuration), so check that
   `dist/web/browser/3rdpartylicenses.txt` lists both packages with the OFL text. If it does
   not, add the two OFL notices next to the build output in the same change.
5. **No nginx change.** Font files are content-hashed, and the existing `woff2?` rule in
   [default.conf.template](../../src/web/nginx/default.conf.template) caches them as immutable,
   which is correct for hashed files.
6. **No preload.** Angular only knows the hashed file names at build time, and the files are
   small and come from our own origin. `font-display: swap`, which the Fontsource CSS already
   sets, shows the fallback text at once and swaps when the font arrives.

## Options compared

| Criterion | (a) Fontsource static (chosen) | (a') Fontsource variable | (b) woff2 in `public/fonts` |
|---|---|---|---|
| Files sent to the browser | 4, about 94 KB | 2, about 99 KB (Inter wght 48,256 + Source Serif wght 50,936) | as chosen |
| Files in `dist` | only the referenced subsets | `index.css` references all 7 subsets per family, so 14 files are copied (unicode-range means the browser only downloads latin) | as chosen |
| Family name | `Inter`, `Source Serif 4` (matches spec) | `Inter Variable`, `Source Serif 4 Variable` (tokens must change) | our choice |
| Hashed file names | yes (build pipeline) | yes | **no**: `public/` is copied as-is, but the nginx rule caches `woff2` as immutable for a year, so a font update would stay stale in browsers unless we rename the file or add a new nginx rule |
| Updates | `npm outdated` reports new versions; `npm update` records them in the lock file | same | by hand, from an upstream zip; nothing reports new versions |
| Licence notice | package LICENSE, extracted by the build | same | we must commit `OFL.txt` ourselves |
| Code we own | 4 lines in `angular.json` | 2 lines plus a token rename | hand-written `@font-face` blocks, plus binaries in git |
| `font-display` | `swap` (in package CSS) | `swap` | our choice |

The variable packages are a fair choice: they would make any weight available at no extra
cost. We still chose static. For three Inter weights the download size is about the same.
Static keeps the family names the spec uses. And with static, only the referenced subsets are
copied into the build.

## Rejected

- **Google Fonts CDN** (`<link>` or Angular's `inlineFonts`): it breaks offline use and sends a
  request to a third party, which goes against the local-only data rule (ADR 0027, NFR-6).
- **Committing font binaries under `src/web/public/fonts`**: the files get no hash, which
  conflicts with the nginx immutable rule. It also means hand-written `@font-face` blocks and
  no update path.
- **The official Inter release files**: the variable file has every language and feature, so
  it is several times larger than the latin subset. Subsetting it ourselves is a build step
  we do not need unless condition 3 fails.
