---
name: author-maf-skill
description: Recipe for the ReqMapper Presentation add-on - MAF Agent Skill, 6-slide .pptx template, deterministic renderer, Presentation agent, tests. A runtime product skill, not a Claude Code skill.
context: fork
agent: ai-agent-engineer
---

# Author the MAF Presentation skill

## Task

$ARGUMENTS

Location: `src/Agents/ReqMapper.Agents.Presentation/`. Product code: an Agent Skill loaded by MAF at
runtime. Check the MAF docs for how Agent Skills are packaged and loaded in the pinned version.

## Layout

Under `ReqMapper.Agents.Presentation/`:

- `Skills/ExecutiveDeck/SKILL.md` (name, description, when to use, slide-by-slide content rules) and
  `template.pptx` (6 slides, placeholders named, not positioned).
- `Deck/DeckOutline.cs` (contract: title, typed slides), `IDeckRenderer.cs` (seam for the .pptx
  library), `PptxDeckRenderer.cs` (deterministic: fills placeholders from the outline).
- `PresentationAgent.cs` (LLM writes the `DeckOutline` as structured output from the approved
  plan) and `ServiceCollectionExtensions.cs`.

## The six slides

1. Title and summary · 2. Approved tech stack (Mandated / Pool-aligned / Gap) ·
3. Task breakdown · 4. Team allocation and utilisation · 5. Skill gaps and risks with
recommendations · 6. Timeline and next steps.

## Rules

- The LLM only writes text into a typed `DeckOutline`; the renderer does all layout and file
  work. Numbers (hours, utilisation) come from the approved plan, never from the model.
- Tone (`Executive` | `Technical`) is an input that changes wording and level of detail, not the
  slide structure.
- The .pptx library (e.g. ShapeCrawler) goes through `evaluate-dependency` (architect) first and
  stays inside this package only.
- Output is returned as a stream/bytes plus a sanitised file name; no writes to arbitrary paths.

## Tests

`tests/ReqMapper.Agents.Presentation.Tests/`: renderer fills every placeholder from a sample
outline and produces a valid .pptx with 6 slides; agent tested with a fake `IChatClient`; tone
changes wording only.
