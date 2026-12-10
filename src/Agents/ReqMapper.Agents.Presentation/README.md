# ReqMapper.Agents.Presentation

Optional add-on for ReqMapper.Agents: turns an approved plan into an executive or technical
PowerPoint deck. Kept as a separate package so hosts that do not need decks do not take the
PowerPoint dependency.

```csharp
services.AddReqMapperPresentation();
```

`IDeckGenerator` (in Abstractions) is the
only entry point: pass a `DeckRequest` built from your plan and a tone, and get a `DeckResult`
with the file bytes, the narrative source (`Agent` or `Fallback`) and an outcome. The slide
layout is decided in C#. The model only writes the narrative. A narrative with a missing part, a spelled-out number, or a figure
that is not on the slides of its own section (the summary: its four figures) is rejected in favour of fixed text. If no chat client is registered the deck still renders with fixed text.
Decision: [ADR 0051](../../../docs/adr/0051-deck-rendering-with-openxml-in-the-presentation-add-on.md).

## Slides

Seven slide kinds, all drawn in code: cover, section divider (Technical deck only), figure cards,
native bar chart, table, numbered list and a "none found" panel. The utilisation and skill gap
charts are real PowerPoint charts with an embedded workbook, so "Edit Data" works. Text never
relies on autofit: a deterministic C# rule (`Fitting/`) measures every text and table, picks a
font step, shortens past a line cap and writes the measured row heights. Executive decks have at
most 12 slides, Technical at most 40. Font: Aptos.
Decision: [ADR 0056](../../../docs/adr/0056-deck-slide-types-native-charts-and-measured-text-fit.md).

Limit: The verifier checks every figure against the slides of the section the text sits on, and rejects spelled-out numbers. It cannot check meaning: a figure that is valid in its section can still be given the wrong wording (for example the assigned hours described as remaining hours).
