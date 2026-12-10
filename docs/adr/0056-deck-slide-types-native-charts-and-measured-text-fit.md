# 0056. Deck slide types, native charts and a measured text fit

- **Status**: Proposed
- **Date**: 2026-12-09
- **Extends**: [ADR 0051](0051-deck-rendering-with-openxml-in-the-presentation-add-on.md) (Open XML
  rendering, theme in code, C# plans the slides). 0051 still stands; this ADR adds to its three
  layouts and replaces how text is made to fit.

## Context

The first exported decks look like a skeleton: a white cover, plain tables, small figure tiles and
slides with one or two rows. Opened in desktop PowerPoint, some text is cut or runs over the
footer. Three causes were found in the TalentPool decks:

1. The planner pages tables by a fixed row count (for example 10 tasks per slide) and declares a
   fixed row height (0.32 in). A row whose text wraps to two lines grows in PowerPoint, so ten such
   rows run past the footer (Technical slides 7 and 25).
2. The planner cuts every cell at 70 characters (220 in roomy tables) with an ellipsis, even when
   the column has room. Most of the "clipped" text the user saw is this cut.
3. Every text box carries `<a:normAutofit/>` without a `fontScale`. PowerPoint applies a shrink only
   when the file states the scale, or after the user edits the box; on open nothing shrinks. The
   deck font is now "Aptos" (was "Source Sans 3"); on a PC without it, PowerPoint shows a wider
   substitute (Arial in the evidence), so any guess based on one font's widths is too small.

The user asked for a bold, modern deck with a cover, section dividers, KPI cards and editable
charts, and wants no clipped text. Rule 3 of CLAUDE.md applies: what must be correct is
deterministic C#, so fit cannot be left to autofit.

## Decision

1. **Slide types.** `SlideKind` grows from `Title, Content` to `Cover, Divider, Kpi, Chart, Table,
   List, NoneFound`. Each type has one fixed layout in `DeckTheme` (geometry in inches, as today).
   The cover and dividers use a dark fill (ink `1A1530`) with purple blocks; content slides stay
   white with a purple title bar.
2. **Native charts.** Utilisation and skill-gap charts are real PowerPoint bar charts: a
   `ChartPart` with `c:chartSpace` / `c:barChart`, plus an embedded `.xlsx` package written with
   `SpreadsheetDocument` from the same `DocumentFormat.OpenXml` package. The user can edit the data
   in PowerPoint. Every value comes from a DTO field; the chart never computes.
3. **Measured fit.** A new `Fitting/` area measures text deterministically: a per-character width
   table at Arial-or-wider metrics (bold +8 %), plus a 6 % safety margin, greedy word wrap, and a
   line height of 1.2 x the font size. The planner uses it to page tables by measured row height
   against a fixed content bottom, and to pick a font step for titles and narrative text. The
   renderer writes the same measured heights. Autofit is dropped (`<a:noAutofit/>`), because the
   measure has already guaranteed fit.
4. **Truncation only as a last resort.** A cell is shortened (with "…") only when one row alone is
   taller than a whole page; the cap is in lines, not characters.

No new package: charts and the embedded workbook use `DocumentFormat.OpenXml` 3.5.1, already
approved by ADR 0051.

## Alternatives considered

- **Keep `normAutofit` and add a `fontScale`**: PowerPoint honours a stated scale, but the scale
  still has to be computed from the text, which is the same measuring work, and it shrinks text
  below readable sizes on dense slides. Pagination by height keeps one font size per slide type.
- **Charts as pictures (rendered SVG or PNG)**: needs an image library in the add-on, and the user
  cannot edit the data. Rejected: the user asked for editable charts.
- **A binary `template.pptx` with designed layouts**: easier to draw, but ADR 0051 rejected it
  because it cannot be reviewed in a pull request; that reason still holds.
- **Measure with real font metrics (for example SkiaSharp)**: exact for one font, but adds a native
  package to a NuGet library, and PowerPoint may substitute a different font anyway. A conservative
  table is simpler and safe for every likely substitute.

## Consequences

- Positive: text fits by construction and tests prove it; the deck reads as designed; charts are
  editable; no package is added.
- Negative: the conservative widths leave some white space at the end of lines and pages. A font
  wider than the table assumes (rare) could still wrap one extra line; the safety margin covers
  Arial, Calibri, Aptos, Segoe UI and Source Sans 3. The deck font is Aptos (`DeckTheme.FontName`).
- Negative: chart XML is verbose; it lives in one class (`ChartXml`) with its own tests.
- Enforcement: unit tests on `TextMeasure`, `TableFit` and the planner ("every slide's measured
  content ends above the content bottom" for large and worst-case requests);
  `OpenXmlValidator` on both tones; review against this ADR.
