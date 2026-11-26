---
name: author-maf-skill
description: AI-agent-engineer recipe for the ReqMapper Presentation add-on - a Microsoft Agent Framework Agent Skill (SKILL.md plus resources) and the 6-slide corporate .pptx template, the Presentation agent with Executive vs Technical tone, the deterministic .pptx generator, registration via AddReqMapperPresentation, and tests. Note this is a runtime MAF skill inside the product, not a Claude Code skill.
context: fork
agent: ai-agent-engineer
---

# Author the MAF Presentation skill

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Location: `src/Agents/ReqMapper.Agents.Presentation/`. This is part of the product: an Agent
Skill loaded by Microsoft Agent Framework at runtime. Check the current MAF documentation for
how Agent Skills are packaged, discovered and loaded in the pinned version before writing code.

## Layout

```
ReqMapper.Agents.Presentation/
  Skills/ExecutiveDeck/
    SKILL.md                 name, description, when to use, slide-by-slide content rules
    template.pptx            6-slide corporate template (placeholders named, not positioned)
  Deck/
    DeckOutline.cs           contract: title, slides[] with typed content per slide kind
    IDeckRenderer.cs         port-like seam for the .pptx library
    PptxDeckRenderer.cs      deterministic: fills template placeholders from DeckOutline
  PresentationAgent.cs       LLM writes the DeckOutline (structured output) from the approved plan
  ServiceCollectionExtensions.cs
```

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
