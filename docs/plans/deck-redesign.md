# Plan: Deck redesign (bold slides, native charts, no clipped text)

## 1. Goal

The exported plan deck should look designed, not like a skeleton, and never cut or overflow text
in PowerPoint. Content and sections stay; the narrative prompt does not change. Acceptance
criteria (AC):

1. Northmere and TalentPool decks, both tones, open in PowerPoint with no clipped or overflowing
   text and no table past the footer.
2. Any text up to its cap fits, by a deterministic C# measure plus unit tests, not autofit.
3. Cover, section dividers, KPI cards, editable native charts for utilisation and skill gaps.
4. No gaps or no risks gives a clean "none found" slide.
5. Executive ≤ 12 slides, Technical ≤ 40; sparse slides are packed denser.
6. `OpenXmlValidator` passes for both tones; existing tests stay green (updated where the layout
   they assert changes on purpose).

Design decisions: [ADR 0056](../adr/0056-deck-slide-types-native-charts-and-measured-text-fit.md)
(extends [ADR 0051](../adr/0051-deck-rendering-with-openxml-in-the-presentation-add-on.md)).
Preview: [deck-redesign.html](../ux/visual-directions/deck-redesign.html).

### Why text is cut today (evidence: TalentPool decks)

| Slide | What the user sees | Cause |
|---|---|---|
| Exec 3, 6; Tech 7-21, 25-27 | Titles, subjects, recommendations end in "…"; the gap marker is cut | 70-char `Clip` in the planner |
| Tech 7, 25 | Table runs over the footer and slide number | 10 rows per page by count; two-line rows grow past the declared 0.32 in |
| Tech 2, 4, 6 | Evidence cell taller than its row; "Requir/ements.pdf" breaks mid-word | Fixed 1.1 in row; narrow weighted columns |
| Tech 8, 12 | Header "Hour/s" | Column weighted by cell text, not the bold header plus insets |

`<a:normAutofit/>` without `fontScale` does nothing on open; the visible clipping is the planner's
own ellipsis, and real overflow comes from row-count pagination. The deck font is now Aptos, but
PowerPoint shows a substitute (often Arial, wider) where it is missing, so measuring assumes
Arial-or-wider widths. The hatched tiles on Exec 2 and 4 are not in the XML; the KPI cards replace
them.

## 2. Design

Only `ReqMapper.Agents.Presentation` changes. No public type, DTO, host code or package change.
All types below are `internal`.

- `Fitting/CharacterWidths`: the conservative width table (em per character class).
- `Fitting/TextMeasure`: width of a string at a size and weight; greedy word wrap for a width;
  height of N lines. Long tokens break after `/ . - _`, else by character.
- `Fitting/TableFit`: column widths (from measured header and cell text) and each row's height.
- `Fitting/TextFit`: first font step at which a text fits a box; if none, shortens at the last
  fitting word with "…" (last resort, only past a line cap).
- `Planning/DeckPaginator`: replaces `DeckSection.Paged`; fills a page until the next row would
  cross the content bottom.
- `Planning/DeckPlanner`, `DeckSections`: emit the new kinds; the gap marker becomes a cell flag,
  not a `Contains("Potential gap")` test.
- `Rendering/DeckTheme`: tokens, per-kind geometry, `FontName` = "Aptos", dark master background
  for cover and divider layouts, `<a:noAutofit/>` everywhere.
- `Rendering/SlideXml`: cards, panels, divider and cover shapes; measured row heights.
- `Rendering/ChartXml` (new): `ChartPart` with a horizontal clustered `c:barChart`, its embedded
  workbook (`SpreadsheetDocument`) and the `p:graphicFrame`.
- `Planning/DeckFormat`: adds `Count(n, singular, plural)` (fixes "1 tasks").

Pattern: one renderer method per kind, chosen by a `switch` on the closed `SlideKind` set (a
strategy per kind adds classes with no second implementation). The planner decides; the renderer
only draws.

### Slide catalogue (13.333 x 7.5 in; content area x 0.6-12.73, y 1.45-6.85)

| Kind | Used for | Layout |
|---|---|---|
| `Cover` | first slide | Ink fill; purple band x 0-0.28; purple block x 9.43-13.33 with a deep-purple square; tone 20 pt accent; `ProjectName` 48 pt bold white (steps 40, 32; max 3 lines in 7.8 in); "Plan version N · date" 16 pt; wordmark |
| `Divider` | Technical only, 4 sections | Ink fill; number "01"-"04" 110 pt accent; purple rule; title 44 pt white; teaser counts 20 pt; list of following slides, bottom right |
| `Kpi` | Summary, Timeline | Title; 4 cards (2.84 x 2.2 in, gap 0.25): value 48 pt bold, label 14 pt; first card deep purple with white text; a gap card uses gap colours and the word "gap". Below (y 3.95): narrative 20 pt, fitted down (x 0.6, w 8.2), side list (x 9.25) |
| `Chart` | Utilisation, Skill gaps | Title + 14 pt subtitle; native bar chart x 0.6 y 1.55 w 8.4 h 5.2; side panel x 9.35 w 3.4 |
| `Table` | Stack, Blueprint, Breakdown, Assignments, Risks, gap details | Header deep purple, white bold; zebra rows; numbers right-aligned; first-column group label once per group; gap cells in gap colours with the word "gap" or "Unassigned"; "N more …" line at y 6.62 when rows were dropped |
| `List` | Decisions, Assumptions | Numbered items, two columns when more than 4, measured per column |
| `NoneFound` | Gaps or Risks with no rows | Band panel (y 2.4, h 2.2): heading "No skill gaps found" / "No risks found" 28 pt and one line: "Every task's skill is covered by at least one team member." / "The plan check found no risks for this version." |

Content chrome: purple title bar x 0-0.28 y 0.5 h 0.62; title x 0.6 y 0.35, 28 pt bold (24 pt if
it does not fit one line; two lines at 24 pt max; then `TextFit` shortens); footer rule y 7.0,
"ReqMapper · `ProjectName`" left, "n / total" right, 10 pt.

Executive: Cover, Summary (Kpi), Stack (Table, pages), Timeline (Kpi), Utilisation (Chart, top 12
members by `UtilisationPercent`, rest in "N more"), Risks and gaps (Chart of gaps or NoneFound,
then Table of risks or NoneFound), Decisions (List). No dividers (12-slide cap).

Technical: Cover, Summary (Kpi), 01 Technology blueprint (Blueprint table), 02 Delivery plan
(Breakdown; Assignments as one table Member / Task / Hours grouped by member), 03 Team and
capacity (Utilisation chart pages of 12; Skill gaps chart of top 10 by hours, then gap table),
04 Risks and assumptions (Risks table or NoneFound, Assumptions list). `FitToCap` counts dividers
and NoneFound slides and never drops them; it drops the last pages of the longest table section
first, as today.

### Theme constants (DeckTheme)

Existing colours stay. New: `Ink` 1A1530, `PrimaryDeep` 5B21B6 (table header, emphasised card;
white on it 8.6:1), `OnDark` FFFFFF (17:1 on ink), `OnDarkAccent` C4B5FD (10:1), `OnDarkMuted`
A9A3BF (7.4:1), `Over` B3261E (bars over the ceiling; 6.5:1 on white). Sizes (hundredths of a
point): CoverTitle 4800, DividerNumber 11000, DividerTitle 4400, KpiValue 4800, Title 2800,
TitleStep 2400, Body 1600, BodyStep 1400, Table 1200 (Technical) / 1400 (Executive), Label 1400,
Footer 1000. Purple is decoration or large text only on ink (3.1:1), never small text. Every
coloured state also carries a word.

### Fitting rule (the core of AC 1-2)

- Widths in em: space and `i j l I ' . , : ; ! | ( ) [ ]` 0.28; `f t r /` 0.36; other lowercase
  and digits 0.58; `m w` 0.86; other uppercase 0.74; `M W @ %` 0.96; any other character 1.0.
  Bold x 1.08. Every width x 1.06 safety margin. At or above Arial, Calibri, Aptos, Segoe UI.
- Line height 1.2 x font size; box and cell insets 0.1 in left/right, 0.05 in top/bottom.
- Table columns: each at least its bold header width and its longest unbreakable token (up to
  35 % of the table); numeric columns fixed to their widest value; the rest shared by measured
  mean text width. Row height = max over cells of lines x line height + insets.
- Cell line cap: 4 lines (Technical), 3 (Executive). Past it, `TextFit` shortens the cell. The
  70/220-character `Clip` is removed.
- Pagination: a page takes rows while table top + header + rows ≤ 6.85 in (6.55 in when a "more"
  line is needed). A row is never split.
- Narrative: summary (cap 600 chars) and section text (cap 300) fit their boxes at 16 or 14 pt.
  Tests prove the caps fit worst-case text (all `W`), so caps stay.
- The renderer writes each row's measured height in `a:tr h`, so PowerPoint never grows it.

### Charts (AC 3)

- Utilisation: categories `Members[].Name`, values `UtilisationPercent` (fraction, format `0%`),
  sorted high to low; members with no `UtilisationPercent` go in the side panel, not the chart.
  Value axis 0 to max(125 %, next 25 % step above the highest value), fixed. Bars over
  `Policy.CapacityCeiling` get a `c:dPt` fill `Over` and the label suffix " (over)". The ceiling
  is a dashed connector at the x computed from a fixed inner plot layout (`c:manualLayout`),
  labelled "Ceiling 90 %"; data labels have a white fill so the line never crosses them. Side
  panel: summed `AssignedHours` of summed `AvailableHours` (C#), names over the ceiling with
  their percent.
- Skill gaps: categories `SkillGaps[].SkillName`, values `Hours` (format `0.#" h"`), sorted high
  to low, top 10; side panel: `Totals.SkillGapHours`, `SkillGapTaskCount`, top 3
  `Recommendation`s measured into the panel.
- Embedded workbook: sheet "Data", A categories, B values, series formula pointing at it, so
  "Edit Data" works.

## 3. Contracts

No public API or DTO change; `DeckRequest` and its records are read as today. Internal model:

```csharp
internal enum SlideKind { Cover, Divider, Kpi, Chart, Table, List, NoneFound }
internal enum CellTone { Normal, Gap }
internal sealed record DeckCell(string Text, CellTone Tone = CellTone.Normal);
internal sealed record DeckColumn(string Header, bool Numeric = false);
internal sealed record DeckTable(IReadOnlyList<DeckColumn> Columns, IReadOnlyList<IReadOnlyList<DeckCell>> Rows, double FontSize, bool GroupFirstColumn);
internal sealed record DeckFigure(string Label, string Value, FigureTone Tone); // Normal, Lead, Gap
internal enum ChartKind { Utilisation, SkillGaps }
internal sealed record DeckChartBar(string Category, decimal Value, bool OverCeiling);
internal sealed record DeckChart(ChartKind Kind, IReadOnlyList<DeckChartBar> Bars, decimal? Ceiling, IReadOnlyList<DeckFigure> Side, IReadOnlyList<string> SideLines);
// DeckSlide gains Chart, Number, Teaser, NoneFoundText; keeps Section, Figures, Lines, Table, MoreLine.
// TextMeasure.Width(text, points, bold); TextMeasure.Wrap(text, points, bold, widthInches) -> lines
// TableFit.Fit(table, widthInches) -> TableLayout(ColumnWidths, RowHeights)
```

## 4. Flow

Narrative (as today) → `DeckPlanner` builds sections, paging tables through `DeckPaginator` and
`TableFit` → `FitToCap` trims to the cap and numbers pages → `PptxDeckRenderer` draws by kind,
taking widths and heights from `TableFit` and charts from `ChartXml`. Failure path: no skill gaps
gives a `NoneFound` slide instead of the chart; a member with no available hours is listed in the
side panel, never drawn as a 0 % bar.

## 5. UX

The export menu is unchanged ([presentation-deck.md](../ux/presentation-deck.md)). Slides: §2 and
the [preview](../ux/visual-directions/deck-redesign.html). States: populated, "none found"
(AC 4), capped ("N more …"); a file has no loading or error state. Accessibility: contrast as in
§2; colour paired with a word; each chart frame gets C#-built alt text (`descr`: "Bar chart:
utilisation for 7 members; 2 over the 90 % ceiling"); drawing order = reading order.

## 6. Tests (tests/ReqMapper.Agents.Presentation.Tests)

- `TextMeasureTests`: widths per class, bold factor, wrap at spaces, long tokens break after
  `/ . - _`, empty text is 0 lines, Arial advances (spot values) ≤ the table.
- `TableFitTests`: "Hours" header ≥ its bold width; long file names widen their column up to
  35 %; row height = max cell lines.
- `TextFitTests`: summary of 600 `W` fits the Kpi box at 14 pt; section text of 300 `W` fits; a
  70-char `W` title fits at 24 pt in two lines; past the line cap a cell ends in "…".
- `DeckPaginatorTests`: rows fill to the bottom and never cross it; a single huge row gets a page
  and is shortened; the "more" line reserves its space.
- `DeckPlannerTests`: (AC 1-2) for `DeckRequestBuilder.Northmere()` (20 epics, 300 tasks, 15
  members, 12 gaps, 25 risks, 120-char titles) and `.TalentPool()`, every slide's measured bottom
  ≤ 6.85 in, both tones; (AC 3) cover first, 4 dividers in Technical, Kpi and Chart slides
  present; (AC 4) no gaps → "No skill gaps found", no risks → "No risks found"; (AC 5) caps hold
  for Northmere, dividers never dropped; 7 members with 2 tasks each fit on one or two slides;
  "1 task" singular.
- `PptxDeckRendererTests`: (AC 6) `OpenXmlValidator` has no errors for both tones and the
  none-found request; (AC 3) each chart slide has a `ChartPart` whose embedded sheet values equal
  the DTO values; over-ceiling points carry the `Over` fill and " (over)"; every text body is
  `noAutofit`; every table row `h` equals `TableFit`'s height; the theme font is "Aptos".
- Existing tests: update assertions on old kinds, row counts and the 70-char clip; skip none.
- Gate 2 manual check: export Northmere and TalentPool in both tones, open in desktop
  PowerPoint, page through (AC 1).

## 7. Work breakdown (one developer brief; each step ships its tests)

1. [developer · author-maf-skill] `Fitting/` (`CharacterWidths`, `TextMeasure`, `TableFit`,
   `TextFit`) with tests. Pure functions, no Open XML.
2. [developer · author-maf-skill] Planner model (§3) and `DeckPaginator`; replace fixed row counts
   and `Clip`; new kinds, dividers, NoneFound, grouped assignments, `Count` plural; `FitToCap`
   counts all slides. Update `DeckLimits` (remove rows-per-slide, add line caps, chart bar caps
   12 and 10).
3. [developer · author-maf-skill] Theme and renderer: tokens, `FontName` Aptos, cover, divider,
   Kpi cards, styled tables with measured heights, list, NoneFound, footer "n / total",
   `noAutofit`.
4. [developer · author-maf-skill] `ChartXml`: bar chart part, embedded workbook, ceiling
   connector, alt text; wire into the Chart kind.
5. [developer · write-backend-tests] `DeckRequestBuilder.Northmere()`/`.TalentPool()` and the AC
   tests in §6; validator for both tones.
6. [developer · update-codebase-tour] Presentation README (slide types, charts) and the tour
   entry for `Fitting/`; ADR index already lists 0056.

## 8. Decisions and risks

Decided at gate 1:

- Font: Aptos (`DeckTheme.FontName`), replacing Source Sans 3. The width table already covers it.
- Dividers in the Technical deck only (Executive has the 12-slide cap).
- The skill-gap chart shows hours; task count (`SkillGapTaskCount`) is in the side panel.

Risks:

- A font wider than the table (unlikely in Office) wraps one extra line. Mitigation: 6 % margin
  and the 0.15 in gap above the footer.
- The ceiling line is a shape, so editing chart data in PowerPoint does not move it. Accepted;
  the side panel and " (over)" labels carry the same facts.

## 9. ADRs written

- [docs/adr/0056-deck-slide-types-native-charts-and-measured-text-fit.md](../adr/0056-deck-slide-types-native-charts-and-measured-text-fit.md) (Proposed)
