# Dependency evaluation: PowerPoint (.pptx) rendering

Supports [ADR 0051](../adr/0051-deck-rendering-with-openxml-in-the-presentation-add-on.md).
Evaluated 2026-12-09 with the `evaluate-dependency` checklist for the Day 10 deck export
([plan](../plans/day10-presentation-deck.md)). **No new package**: the chosen one is already pinned.

## Recommendation

| Package | Version | Verdict |
|---|---|---|
| DocumentFormat.OpenXml | 3.5.1 (pinned) | **ADOPT WITH CONDITIONS** |
| ShapeCrawler | 0.82.0 | **AVOID** |

```
Package: DocumentFormat.OpenXml 3.5.1   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: write a valid .pptx (presentation, master, layouts, theme, slides with
  text boxes and tables). The BCL has no Office writer; hand-written zip + XML would repeat what
  this SDK already types and validates (OpenXmlValidator).
Licence: MIT (https://github.com/dotnet/Open-XML-SDK).
Maintenance: .NET Foundation project, Microsoft owners; 3.5.1 on 2026-03-18; ~513 M downloads
  (https://www.nuget.org/packages/DocumentFormat.OpenXml).
Compatibility: net10.0, net8.0 and netstandard2.0 targets; same version Infrastructure uses.
Footprint: DocumentFormat.OpenXml.Framework only; no native assets.
Allowed in: ReqMapper.Infrastructure (text extraction, ADR 0011) and
  ReqMapper.Agents.Presentation (rendering, ADR 0051). Never Agents or Agents.Abstractions.
Conditions: types stay internal to the add-on (no Open XML type in its public API); every
  rendered deck in tests passes OpenXmlValidator.
```

```
Package: ShapeCrawler 0.82.0   Verdict: AVOID
Need / alternatives: a higher-level, template-first API over the same Open XML SDK.
Licence: MIT (https://github.com/ShapeCrawler/ShapeCrawler).
Maintenance: one maintainer, ~450 stars, ~417 K downloads; 0.82.0 on 2026-10-18 after
  0.79-0.81 the same year; pre-1.0, minor versions break the API
  (https://www.nuget.org/packages/ShapeCrawler).
Compatibility: net10.0 target.
Footprint: DocumentFormat.OpenXml and .Linq 3.5.1, SkiaSharp with Linux native assets,
  Magick.NET-Q16-AnyCPU (native), Markdig, OpenMcdf, System.Resources.Extensions. A host that
  installs our add-on would inherit all of it.
Allowed in: none.
Why not: the native image stack is not needed for text, tables and shapes; a single maintainer
  and a pre-1.0 API are a poor base for a packable library.
```

## Fit with a checked-in template

ShapeCrawler is strongest when a designer edits a `template.pptx` in PowerPoint. This project
has no PowerPoint in its toolchain and reviews every change as text, so the template is built in
code (`DeckTheme`, ADR 0051), which is where plain Open XML is enough.
