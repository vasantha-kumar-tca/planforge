# 0051. Deck rendering with Open XML in the Presentation add-on

- **Status**: Accepted (2026-12-09)
- **Date**: 2026-12-09
- **Extends**: [ADR 0002](0002-reusable-agents-library.md) (the optional Presentation
  package), [ADR 0011](0011-large-document-ingestion-pipeline.md) (which packages read Office
  files), [ADR 0014](0014-deterministic-planning-workflow-with-csharp-allocation.md) (C# decides)

## Context

Day 10 adds the optional `ReqMapper.Agents.Presentation` add-on: it turns the plan version a user
is looking at into a `.pptx` deck, in an Executive or a Technical tone, with a slide count that
follows the content (Executive 3-12 slides, Technical 3-40). Three questions need an answer.

1. **Which package writes the .pptx?** ADR 0011 allows `DocumentFormat.OpenXml` only in
   Infrastructure, for reading uploads, and says the deck add-on may take ShapeCrawler after its
   own evaluation. The add-on is a library inside `src/Agents/**`, which may only take Agent
   Framework, `Microsoft.Extensions.AI*` and `Microsoft.Extensions.*` abstractions without an ADR.
2. **Where does the look live?** The user chose a clean 16:9 template in the design-system
   colours and font with a small "ReqMapper" wordmark. A binary `template.pptx` cannot be
   reviewed in a pull request, and the toolchain has no PowerPoint to edit it.
3. **How is the MAF Agent Skill loaded?** In .NET, Agent Skills are offered to the model through
   `load_skill` and `read_skill_resource` tools, which need tool calling and approval. The agent
   catalog lists the Presentation agent with `RequiresToolCalling: false` and no external tools
   (ADR 0015), and the narrative it writes is short.

The full comparison is in [docs/dependencies/pptx-rendering.md](../dependencies/pptx-rendering.md).

## Decision

- We render decks with **`DocumentFormat.OpenXml` 3.5.1 directly**, referenced by
  `ReqMapper.Agents.Presentation`. The version is already pinned in `Directory.Packages.props`;
  Infrastructure keeps its use for text extraction. `PdfPig` stays Infrastructure-only.
- We **build the template in code**: a small `DeckTheme` class creates the slide master, theme
  (colours from `docs/ux/design-system.md`, Source Sans 3 as the theme font) and the three slide
  layouts (title, title and body, title and table) with the footer wordmark. The values are named
  constants in one file, so a pull request shows every change to the look in text. The font is
  named, not embedded.
- We ship the skill as **`Skills/PlanDeck/SKILL.md`, an embedded resource** in the add-on. It is
  the agent's instructions (role, sections per tone, narrative rules, output schema). The agent
  calls no tools and returns a structured `DeckNarrative`; `RequiresToolCalling` stays `false`.
- **Only C# writes figures.** A deterministic `DeckPlanner` picks sections, splits tables and
  applies the caps; the agent writes prose only; a `DeckNarrativeVerifier` rejects prose that
  contains a number not present in the request, and the deck then uses deterministic fallback
  text. The deck is produced whenever the plan exists, with or without a model.

## Alternatives considered

- **ShapeCrawler 0.82.0**: a friendlier API over Open XML and template-first. Not chosen: it
  brings SkiaSharp and Magick.NET native assets, Markdig and OpenMcdf into a library that hosts
  install, is pre-1.0 with breaking minor releases, and has one maintainer. We need text, tables
  and shapes, which Open XML covers in a few hundred lines.
- **A checked-in `template.pptx` opened and cloned at run time**: what the backlog wording and the
  `author-maf-skill` skill describe. Not chosen: a binary blob nobody can review, and cloning
  layouts with Open XML is more code than creating three layouts.
- **Load the skill with `AgentSkillsProvider` and `load_skill`**: the "proper" MAF path. Not chosen
  now: it needs a tool-calling model and approval rules for a one-shot prose call, and .NET Agent
  Skills only left preview in July 2026. The `SKILL.md` format stays compatible, so switching
  later changes only how the file is read.
- **Render in Infrastructure**: keeps the package rule as it is. Not chosen: the deck is the
  add-on's product; a host without our Infrastructure would get no deck.

## Consequences

- Positive: no new package; no native binaries; the deck look is reviewable text; decks render
  in tests without a model; the add-on stays optional and host-independent.
- Negative: Open XML is verbose, so the renderer is the largest class of the add-on (kept
  internal, split per slide kind); the deck uses Source Sans 3 only where it is installed,
  otherwise the viewer substitutes a sans-serif font; the backlog's "template file" becomes a
  theme class.
- Supersedes in practice the details of `.claude/skills/author-maf-skill/SKILL.md` that assume a
  6-slide `template.pptx` and the same structure per tone; that skill and the third-party
  placement row in `.claude/rules/architecture.md` need a devex-engineer update.
- Enforcement: `DependencyRuleTests` changes the document-package rule to "PdfPig only in
  Infrastructure; `DocumentFormat.OpenXml*` only in Infrastructure and Agents.Presentation", for
  both package references and types used, and keeps a test that Agents and Agents.Abstractions
  use neither. The existing allow-list (Presentation references only Abstractions) is unchanged.
