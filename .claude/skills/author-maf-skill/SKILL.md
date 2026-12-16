---
name: author-maf-skill
description: Use when changing the Presentation add-on (MAF Agent Skill, in-code deck theme, deterministic planner and renderer, Presentation agent, tests).
---

# Author the MAF Presentation skill

Location: `src/Agents/PlanForge.Agents.Presentation/`. Decisions:
[ADR 0051](../../../docs/adr/0051-deck-rendering-with-openxml-in-the-presentation-add-on.md);
design and slide plan: [plan](../../../docs/plans/day10-presentation-deck.md) §2, §3.4. Check the
MAF docs for how Agent Skills are packaged in the pinned version.

## Layout (all internal except `AddPlanForgePresentation`)

- `Skills/PlanDeck/SKILL.md`: embedded resource; agent instructions per tone and the
  `DeckNarrative` schema. Requirement text is never passed in.
- `DeckPlanner` + `DeckLimits`: deterministic outline (`DeckOutline`): sections per tone, page
  splits, caps (Executive 3-12 slides, Technical 3-40), empty sections omitted.
- `DeckTheme`: master, theme and layouts built in code. There is no `.pptx` template file.
- `PptxDeckRenderer`: outline + narrative to bytes with `DocumentFormat.OpenXml` directly, one
  method per slide kind. No ShapeCrawler or other .pptx wrapper.
- `PresentationAgent`: one structured-output call (`DeckNarrative`), no tools.
  `DeckNarrativeVerifier` rejects numbers not in the request; `FallbackNarrative` is used on any
  failure so a deck is always produced. `DeckGenerator` ties them together.

## Rules

- The LLM writes prose only. Sections, slide structure, figures (hours, utilisation) and layout
  are C#; numbers come from the request, never from the model.
- Tone (`Executive` | `Technical`) changes the section set and level of detail, not the rules.
- `DocumentFormat.OpenXml` is referenced by this package and Infrastructure only
  (`.claude/rules/architecture.md`); the add-on references no `src/App`, EF Core or ASP.NET Core.
- Output is returned as bytes plus a sanitised file name; no writes to arbitrary paths.

## Tests

`tests/PlanForge.Agents.Presentation.Tests/`: planner sections, order, omission and caps per tone;
renderer output opens as a valid .pptx with the planned slide count; agent and verifier with a
fake `IChatClient` (altered figure rejected, fallback still yields a deck).
