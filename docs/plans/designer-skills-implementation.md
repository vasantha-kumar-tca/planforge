# Implementation brief: designer skills and preview screenshots

Owner: `devex-engineer` (`author-agent-workflow`, `build-hook`, `trim-context`). Branch
`feat/ux-redesign`; do not commit. Decisions: [ADR 0033](../adr/0033-adapting-third-party-agent-skills.md),
[ADR 0034](../adr/0034-preview-screenshots-for-the-ux-designer.md). Content sources and trims:
[designer-skills-evaluation.md](designer-skills-evaluation.md) §3.

## Dependency evaluation

```
Package: playwright-core 1.65.1   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: viewport + prefers-color-scheme + scroll. Edge/Chrome --screenshot CLI
  cannot emulate color scheme or scroll; own CDP client ~150 lines; puppeteer-core has 6 direct deps.
Licence: Apache-2.0 (npm registry).
Maintenance: Microsoft, regular releases; 1.65.1 is latest on npm (2026-12-01).
Compatibility: Node >=20 (repo uses 24). No install script, no browser download.
Footprint: 0 npm dependencies, ~14 MB unpacked.
Allowed in: .claude/tools/preview-shots only. Never src/web, never src/**.
Conditions: exact pin; committed lock file; channel msedge then chrome; never `playwright install`.
```

## Steps (in order)

1. **Baseline.** Run `node --test ".claude/hooks/tests/*.test.mjs"`; record the ux-designer
   preloaded total from a temporary log or by computing agent + 4 SKILL.md bytes. This is the
   ceiling for step 5.
2. **Pin sources.** Get the current `main` commit SHA (full 40 chars) of
   `anthropics/skills` (`skills/frontend-design/SKILL.md`), `vercel-labs/agent-skills`
   (`skills/web-design-guidelines/`), `vercel-labs/web-interface-guidelines`, and
   `anthropics/knowledge-work-plugins` (`design/skills/design-critique/SKILL.md`). Read each file
   at that SHA, line by line: no scripts, URLs to fetch or commands survive (ADR 0033 rule 4).
3. **`.claude/skills/THIRD_PARTY_NOTICES.md`.** One section per source: repo, SHA, path,
   licence, which ReqMapper file uses it; then the Apache-2.0 text once and each MIT copyright
   and permission notice.
4. **Adapted content** (each with the ADR 0033 attribution line):
   - `.claude/skills/craft-visual-design/SKILL.md`: frontmatter `name`, `description` ≤ 200
     chars, `context: fork`, `agent: ux-designer`. Body ≤ 4 KB: process loop (tokens → check
     against brief → build preview → screenshot → critique), restraint and one focal point, type
     scale, structure only when it carries information, anti-pattern list, a11y baseline; plus
     the agent's current "Design quality bar" and "Previews" sections moved here verbatim or
     tightened. Add a "Verify" step: run
     `node .claude/tools/preview-shots/shoot.mjs docs/ux/visual-directions/<name>.html`, Read
     every printed PNG, fix, repeat; report BLOCKED if the tool is not installed. Drop hero,
     motion, "distinctive aesthetic", writing advice.
   - `.claude/skills/ux-review/reference/web-interface-rules.md` ≤ 4 KB: framework-neutral rules
     in plain CSS/HTML terms (focus-visible, sticky not covering focus, icon-button names,
     `tabular-nums`, `min-width: 0`, `color-scheme`, hover/active, no zoom disabling, forms,
     touch). No React, Next.js, Tailwind or library names. Link it from `ux-review/SKILL.md`
     and from `craft-visual-design` ("read before self-critique").
   - `.claude/skills/ux-review/SKILL.md`: add "first impression in 5 seconds" as step 0 and
     severity labels for hierarchy and consistency findings (≤ 0.5 KB). Keep "built screens are
     judged from code"; the tool renders previews only.
5. **Agent file `.claude/agents/ux-designer.md`.**
   - `tools: Read, Grep, Glob, Write, Edit, WebSearch, WebFetch, Bash`; add
     `craft-visual-design` to `skills:`.
   - Frontmatter `hooks:` → `PreToolUse` → `matcher: "Bash|PowerShell"` → command
     `'node "$CLAUDE_PROJECT_DIR/.claude/hooks/guard-preview-shots-command.mjs"'`, timeout 15.
   - Remove "Design quality bar" and "Previews"; shorten "Self-critique" to a pointer to
     `craft-visual-design` and `ux-review`. Add to "What you may change": "Bash runs only the
     preview screenshot command." Description ≤ 300 chars.
   - Preloaded total must be ≤ the step-1 baseline and ≤ 20 KB.
6. **`CLAUDE.md` team table**: add `craft-visual-design` to the ux-designer row. File stays ≤ 7 KB.
7. **Guard hook `.claude/hooks/guard-preview-shots-command.mjs`.** Read input with
   `readHookInput` (`lib.mjs`). Allow (exit 0) only if `tool_input.command`, trimmed, matches
   `^node \.claude/tools/preview-shots/shoot\.mjs docs/ux/visual-directions/[a-z0-9][a-z0-9-]*\.html$`.
   Otherwise exit 2 with a stderr reason naming the one allowed form. Missing or unparsable input
   → exit 2 (fail closed). Header comment in the style of `guard-protected-files.mjs`.
8. **Tool `.claude/tools/preview-shots/`.**
   - `package.json`: `"private": true`, `"type": "module"`, `"engines": {"node": ">=24"}`,
     `"dependencies": {"playwright-core": "1.65.1"}`. Create the lock with
     `npm install --prefix .claude/tools/preview-shots --ignore-scripts`; never edit it by hand.
   - `.gitignore`: `out/` (`node_modules/` is already ignored at the root).
   - `plan.mjs` (no Playwright import): `resolvePreview(arg, repoRoot)` → absolute path or
     throws (outside folder, `..`, absolute, not `.html`, missing file); `shotPlan()` → 12
     entries `{ width, height, colorScheme, position, fileName }` with names like
     `1280-dark-mid.png`; `midScrollY(scrollHeight, viewportHeight)` → `max(0, floor((s - v)/2))`.
   - `shoot.mjs`: import `plan.mjs`; if `playwright-core` is missing, exit 1 with
     "Run: npm ci --prefix .claude/tools/preview-shots". Launch `channel: 'msedge'`, else
     `'chrome'`, timeout 30 s; else exit 1 naming both. Per scheme and size: new context with
     `viewport`, `colorScheme`, `reducedMotion: 'reduce'`; route aborts non-`file:` requests and
     collects their URLs; `goto` file URL with `waitUntil: 'load'`, timeout 15 s; await
     `document.fonts.ready`; shoot top; `scrollTo(0, midScrollY)`; shoot mid (if the page does
     not scroll, print "no scroll" and skip mid). Empty `out/<name>/` first. Print each absolute
     PNG path, then blocked URLs as warnings. Close the browser in `finally`. No other options.
9. **`.claude/settings.json`**: add `"Bash(node .claude/tools/preview-shots/shoot.mjs:*)"` to
   `permissions.allow`. Nothing else.
10. **Tests** (`node:test`, `node:assert/strict`, style of `lib.test.mjs`):
    - `guard-preview-shots-command.test.mjs` (spawn the hook with JSON on stdin, assert exit
      code): allows the exact form; blocks `npm ci`, `node -e …`, other scripts, `..` paths,
      paths outside `visual-directions`, uppercase or non-`.html` names, `; rm`, `&&`, `|`,
      `>`, `$(…)`, backticks, newlines, extra arguments, empty and malformed input.
    - `preview-shots.test.mjs` (imports `../../tools/preview-shots/plan.mjs`): 12 unique shots
      covering 3 widths × 2 schemes × 2 positions; `resolvePreview` accepts an existing preview
      and rejects each bad case; `midScrollY` for taller, equal and shorter pages.
    - `workspace-budget.test.mjs`: make `parseFrontmatter` and `frontmatterProblems` accept
      nested mappings under `hooks:` (test both helpers with a nested sample); add "ux-designer
      has Bash only with the guard hook"; add "every file containing `Adapted from` names a
      40-hex SHA that appears in THIRD_PARTY_NOTICES.md" (SKILL.md and `reference/*.md`).
11. **Verify** and report under `Checks:`:
    - `node --test ".claude/hooks/tests/*.test.mjs"` green; preloaded total before → after.
    - `npm ci --prefix .claude/tools/preview-shots`, then
      `node .claude/tools/preview-shots/shoot.mjs docs/ux/visual-directions/redesign-a-atlas.html`
      prints 12 (or 6 + "no scroll") paths; open two (390 light top, 2560 dark mid) and confirm
      size and scheme; `git status` shows no `out/` files.
    - In a fresh session, start `ux-designer` with a brief to run the command once and then
      `npm --version`: the first succeeds without a prompt, the second is blocked by the hook.
12. **docs-sync** (scrum-master starts it): add `.claude/tools/preview-shots/` to
    `docs/codebase-tour.md` if it lists `.claude/` tooling; ADR index is already updated.

## Out of scope

Screenshots of the running Angular app; changes to `src/**`; any other agent's tools.
