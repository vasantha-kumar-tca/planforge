# Evaluation: third-party design skills for the ux-designer agent

Status: proposal for the user's decision. Nothing has been vendored yet.
Branch: `feat/ux-redesign`. Method: the `evaluate-dependency` questions (need, licence,
maintenance, compatibility, footprint, boundary), applied to Agent Skills (SKILL.md prompt
content and any bundled scripts) instead of packages.

## 1. Problem

The `ux-designer` subagent produced weak UI: misaligned rows, sticky areas that let the
background show through, accordion and card stacks, cards inside cards, weak hierarchy, poor
responsiveness, underlined links, and repeated text buttons where icon buttons belong. Plugin
skills such as `design:design-critique` cannot be preloaded into a subagent, so anything useful
has to be copied into `.claude/skills/<name>/` as a project skill.

Two constraints shape every verdict:

- **Context budget.** The agent file plus its preloaded skills must stay within about 20 KB.
  Today the agent file is about 7 KB and the four skills (`design-user-flow`, `create-wireframe`,
  `define-design-system`, `ux-review`) are roughly 3 KB each, so the budget is close to full
  (estimate; the `workspace-budget` test gives the exact figure). ADR 0022 caps each SKILL.md at
  8 KB and puts detail into on-demand `reference/` files. So new material must either replace
  text that is already preloaded or live in a `reference/` file read only when needed.
- **No scripts.** The agent has no Bash tool, so bundled scripts cannot run, and running
  third-party code is also a security risk. Prompt-only skills are preferred.

Note: a skill cannot fix the largest gap on its own. The agent writes HTML previews but cannot
render them, so it cannot check alignment, sticky surfaces mid-scroll or the layout at 390 px.
See §5.

## 2. Ranked shortlist

| # | Skill (source) | Licence | Scripts | Size | Verdict |
|---|---|---|---|---|---|
| 1 | `frontend-design` ([anthropics/skills](https://github.com/anthropics/skills/tree/main/skills/frontend-design)) | Apache-2.0 (`LICENSE.txt` in the folder) | none | ~8 KB | **Adapt** |
| 2 | `web-design-guidelines` ([vercel-labs/agent-skills](https://github.com/vercel-labs/agent-skills/tree/main/skills/web-design-guidelines)) | MIT (repo) | none | ~2 KB + ~7 KB rules | **Adapt** (subset, as `reference/`) |
| 3 | `design-critique` ([anthropics/knowledge-work-plugins, design/](https://github.com/anthropics/knowledge-work-plugins/tree/main/design/skills/design-critique)) | Apache-2.0 (repo) | none | ~4.5 KB | **Adapt** (merge into `ux-review` and self-critique) |
| 4 | `accessibility-review` (same plugin) | Apache-2.0 | none | ~5.5 KB | **Reject** |
| 5 | `ui-ux-pro-max` ([nextlevelbuilder/ui-ux-pro-max-skill](https://github.com/nextlevelbuilder/ui-ux-pro-max-skill)) | MIT | Python search engine + large datasets | large | **Reject** |

Also looked at and rejected without a full row:
[impeccable](https://github.com/pbakaus/impeccable) (Apache-2.0, ~120k stars, started from
`frontend-design`, but ships a Node CLI and a bundled engine binary, has 24 commands and expects a
browser; too big and needs execution), the plugin's `design-system`, `design-handoff` and
`ux-copy` (already covered by `define-design-system`, `create-wireframe` and the agent's copy
rule; their Figma and connector sections do not apply here), and `theme-factory` /
`canvas-design` / `algorithmic-art` (themes for slides and art, not product UI).

## 3. Candidates in detail

### 3.1 `frontend-design` (Anthropic): Adapt

- **What it does:** guidance for deliberate visual design. Ground the design in the subject and
  audience; one or two typefaces and a deliberate type scale; borders, numbering and dividers
  only when they carry information; restraint, with one focal element; a process of drafting a
  compact token system, reviewing it against the brief, building, then critiquing; a list of
  generic AI-design tells to avoid (SaaS card grids, gradient washes, eyebrow labels); a
  baseline for responsiveness, focus states, reduced motion and accessibility; plain copy.
- **Maintenance:** the official Anthropic skills repo (about 200k stars, active). The fetch was
  rate-limited, so the last-commit date of the folder must be checked at adoption.
- **Fit:** good for the "weak hierarchy, cards in cards, decoration" failures and for the
  process (plan tokens, check against brief, build the HTML preview, critique). Weak spots: it
  leans toward marketing pages (hero, orchestrated motion, distinctive aesthetics), while
  PlanForge is a dense enterprise tool where calm, consistency and tables matter more.
- **Overlap:** partly with the agent's "Design quality bar" and "Previews" sections.
- **Proposal:** new skill **`craft-visual-design`**, owner `ux-designer`, used for every HTML
  preview and visual-direction task. Keep: the process loop, restraint and one focal point,
  type scale discipline, "structure only when it carries information", the anti-pattern list,
  the accessibility baseline. Drop: hero and landing-page advice, orchestrated motion,
  "distinctive aesthetic" framing, the writing section (our copy rule covers it). **Move** the
  agent's "Design quality bar" and "Previews" sections into this skill so the preloaded total
  stays flat. Target ≤ 4 KB.

### 3.2 `web-design-guidelines` (Vercel): Adapt a subset

- **What it does:** reviews UI code against about 100 concrete rules (Vercel Web Interface
  Guidelines). Rules are a bundled, SHA-pinned snapshot (`references/command.md`); the skill
  says not to fetch rules from the network. Output is terse `file:line` findings.
- **Maintenance:** vercel-labs/agent-skills, MIT, about 35k stars, versioned (1.1.0).
- **Fit:** strong for concrete, checkable rules our agent keeps missing: `:focus-visible` rings
  and no bare `outline: none`; sticky headers must not cover the focused element; icon-only
  buttons need an accessible name; `tabular-nums` for number columns; truncation and
  `min-width: 0` in flex rows; `color-scheme` for dark mode; hover and active states; no
  disabled zoom. It has no rules on link underlines, row alignment or information architecture,
  which our quality bar already covers.
- **Overlap:** some with the WCAG items in `ux-review`.
- **Proposal:** no new skill. Add **`.claude/skills/ux-review/reference/web-interface-rules.md`**
  (owner `ux-designer`), read on demand by `ux-review` and by `craft-visual-design` before the
  self-critique. Keep only framework-neutral rules (accessibility, focus, forms, typography,
  content handling, touch, layout, dark mode, hover states, anti-patterns). Drop React, Next.js,
  hydration, Tailwind class names and library names (`virtua`, `nuqs`); restate the remaining
  rules in plain CSS and HTML terms that fit Angular. Target ≤ 4 KB.
- **Licence check still open:** the rules file itself carries no licence line; it is covered by
  the repo's MIT licence, but the upstream guidelines come from Vercel's separate Web Interface
  Guidelines project. Confirm that project's licence before copying wording; if unclear,
  paraphrase rather than copy.

### 3.3 `design-critique` (Anthropic knowledge-work design plugin): Adapt by merging

- **What it does:** a critique framework (first impression, usability, visual hierarchy,
  consistency, accessibility), guidance for specific and constructive feedback, and a report
  template with severity-rated issues and prioritised recommendations.
- **Maintenance:** anthropics/knowledge-work-plugins, Apache-2.0, about 37k stars, over 1,100
  commits. The design plugin is not in the README's marketplace table, so treat it as less
  stable than the core skills.
- **Fit and overlap:** the framework is already embedded in the agent's "Self-critique"
  section, and `ux-review` already covers heuristics and WCAG. A separate skill would duplicate
  both. A public review (Tessl) notes it over-explains things the model already knows.
- **Proposal:** no new skill. Merge two things into the existing **`ux-review`** skill: the
  "first impression in a few seconds" step (matches our 3-second test) and severity labels for
  hierarchy and consistency findings. Drop the Figma, connector (`~~design tool`) and
  `CONNECTORS.md` parts. Expected growth ≤ 0.5 KB, offset by shortening the agent's
  self-critique paragraph to a pointer.

### 3.4 `accessibility-review` (same plugin): Reject

Targets **WCAG 2.1** AA with 12 criteria; our bar is **WCAG 2.2** AA (focus not obscured, target
size 24 px, and more), already stated in the agent and in `ux-review`. Adopting it would add
5.5 KB of older, overlapping guidance. Its five-step testing approach assumes a browser and a
screen reader the agent does not have.

### 3.5 `ui-ux-pro-max`: Reject

Popular (about 157k stars, MIT), but the skill is driven by a Python BM25 search script over
large datasets of styles, palettes and font pairings, aimed at landing pages and consumer
products across many stacks. Our agent cannot run scripts, the data would blow the budget, and
it generates its own design system, which competes with `docs/ux/design-system.md` and ADR 0028
(self-hosted fonts). Many forks with differing content make provenance harder to pin.

## 4. Adoption rules (for the follow-up change)

1. **Pin the source.** Record repo URL and commit SHA for each copied file.
2. **Attribution.** Apache-2.0 §4 requires a copy of the licence, retaining notices, and a
   prominent note on modified files. MIT requires keeping the copyright and permission notice.
   Put a short header in each adapted file ("Adapted from <repo>@<sha>, <licence>; changed by
   PlanForge: trimmed and restated") and one `.claude/skills/THIRD_PARTY_NOTICES.md` holding the
   licence texts. Check the budget test counts only `SKILL.md` and agent files, not the notices.
3. **Review the content before vendoring.** Skill text is instructions to the model; read every
   copied line for tool calls, URLs to fetch or commands to run. Copy no scripts.
4. **Owners.** `devex-engineer` owns `.claude/**` and applies the change (`author-agent-workflow`);
   `ux-designer` reviews the trimmed design wording; `docs-sync` updates the ADR index.
5. **Budget.** The preloaded total for `ux-designer` must not grow: anything added to a SKILL.md
   is paid for by moving text out of the agent file or into a `reference/` file.

**ADR needed: yes, one.** Vendoring third-party skill content sets a pattern others must follow
(licence check, SHA pinning, attribution, no scripts, budget). Proposed:
`docs/adr/0033-adapting-third-party-agent-skills.md`, referencing ADR 0007 (workspace),
0009 (ux-designer role) and 0022 (budget). Not written yet, because this change was limited to
one file; it should land with the vendoring change.

## 5. Risks and open questions

1. **Rendering gap.** The agent cannot see its previews, and its own quality bar asks it to
   verify sticky surfaces mid-scroll and layout at 390 to 2560 px. Skills improve intent, not
   verification. Should someone (for example `frontend-dev` or a hook with a headless browser)
   produce screenshots the agent then reads? That would need its own decision and ADR.
2. **Marketing bias.** `frontend-design` favours distinctive, expressive pages. The adapted
   version must be reworded for a calm, dense enterprise tool, or it may push the agent toward
   decoration.
3. **Licence of the Vercel rules text** (see §3.2).
4. **Budget figure.** The 20 KB total and the per-file sizes above are estimates from reading the
   files; confirm with `workspace-budget.test.mjs` before and after.
5. **Last-update dates** for the two Anthropic folders could not be fetched (rate limit); check
   them when pinning SHAs.
