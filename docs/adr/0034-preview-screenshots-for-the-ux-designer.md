# 0034. The ux-designer screenshots its own previews with playwright-core and installed Edge

- **Status**: Accepted
- **Date**: 2026-12-01
- **Extends**: [ADR 0009](0009-ux-designer-role.md) (the designer gains one command),
  [ADR 0022](0022-token-budget-workflow-for-the-agent-team.md) (hooks tested with `node --test`)

## Context

The `ux-designer` writes self-contained HTML previews under `docs/ux/visual-directions/`, but it
cannot see them. Its quality bar asks it to check alignment, sticky surfaces mid-scroll and the
layout from 390 to 2560 px, light and dark; without rendering, it guesses, and past previews
failed exactly there. The user decided the designer gets a screenshot capability: one small
script that renders a given preview at 390, 1280 and 2560 px, light and dark, at the top and
mid-scroll, into a git-ignored folder, which the designer then views with Read.

Forces:

- The script must set the viewport size, emulate `prefers-color-scheme` and scroll the page.
- Smallest footprint: no Playwright exists in the repo, and the tool is not part of the app, so
  it must stay out of `src/web` and its lock file.
- The designer has no Bash tool today. It must be able to run this one command and nothing else.
  Claude Code's subagent `tools:` field takes tool names only; a specifier such as
  `Bash(node …)` is not documented there, and in `disallowedTools` a specifier removes the whole
  tool ([subagent docs](https://code.claude.com/docs/en/sub-agents)). Settings `permissions.allow`
  rules apply to the whole session, not to one agent. Subagent frontmatter does support `hooks:`
  that run only while that subagent is active.

## Decision

1. **Package.** We use [`playwright-core`](https://www.npmjs.com/package/playwright-core) 1.65.1
   (Apache-2.0, Microsoft, zero npm dependencies, no install script), pinned exactly. It sets the
   viewport and `colorScheme` per browser context and runs `window.scrollTo`.
2. **Browser.** We use the Microsoft Edge that ships with Windows 11 (`channel: 'msedge'`),
   falling back to installed Google Chrome (`channel: 'chrome'`). We never download a browser
   (`npx playwright install` is not used). With neither present, the script exits non-zero with a
   clear message.
3. **Location.** The tool lives in `.claude/tools/preview-shots/` with its own `package.json` and
   committed `package-lock.json`, installed once with `npm ci --prefix .claude/tools/preview-shots`.
   Screenshots go to `.claude/tools/preview-shots/out/<preview>/`, ignored by a `.gitignore` in
   that folder. Pure logic (argument check, shot matrix, scroll offset) sits in a module that
   does not import Playwright, so it is unit-tested without a browser.
4. **Behaviour.** One argument: a preview path matching
   `docs/ux/visual-directions/<kebab-name>.html`. It takes 12 viewport screenshots (390×844,
   1280×800, 2560×1440; light and dark; top and mid-scroll) with reduced motion, after `load` and
   `document.fonts.ready`. It aborts every non-`file:` request and prints those URLs as warnings,
   because previews must not use the network. Every wait has a timeout, and the browser is closed
   in `finally`.
5. **Restriction.** The designer gets the `Bash` tool plus a PreToolUse hook in its own
   frontmatter (`matcher: "Bash|PowerShell"`) that runs `.claude/hooks/guard-preview-shots-command.mjs`.
   The hook allows only a command that matches, in full,
   `node .claude/tools/preview-shots/shoot.mjs docs/ux/visual-directions/<kebab-name>.html`, and
   blocks everything else with exit code 2, failing closed on unreadable input. Settings get one
   allow rule, `Bash(node .claude/tools/preview-shots/shoot.mjs:*)`, so the call needs no prompt.
   The hook is the guard; the allow rule only removes the prompt, and it is harmless for other
   agents because the script can only write screenshots.

## Alternatives considered

- **Edge or Chrome `--headless --screenshot`, no package.** Zero dependencies and sets the window
  size, but there is no documented flag for `prefers-color-scheme` and no way to scroll before
  the shot, so two of the three needs fail.
- **Our own DevTools-protocol client** (Node 24's built-in `WebSocket` to Edge's debugging port).
  Zero dependencies, but about 150 lines of protocol plumbing (start-up, target attach, load
  waits, errors) for a newcomer to read and us to maintain, which is the work a library exists for.
- **`puppeteer-core` with installed Edge.** Apache-2.0 and capable, but it brings six direct
  dependencies (`@puppeteer/browsers`, `chromium-bidi`, `ws`, …) and their trees, against none.
- **Full `playwright` or `@playwright/test`.** Adds a test runner and browser downloads we do not
  need.
- **Install it in `src/web`.** Mixes a Claude-workflow tool into the app's dependencies and lock
  file.
- **Have frontend-dev or a hook take the screenshots.** Adds a hand-off per iteration; the
  designer needs to look, change and look again within one run.

## Consequences

- Positive: the designer verifies its own previews at the widths and modes its quality bar names;
  the tool adds one dependency-free package outside the app; the hook makes the one-command limit
  deterministic regardless of permission mode.
- Negative: 12 images per run cost context tokens; a first-time setup step (`npm ci`) is needed
  per clone; output depends on the local Edge version. The `ux-review` of built Angular screens
  still reads code, because the tool renders only static previews.
- Easier later: shooting the running app, if wanted, is a second argument form behind the same
  guard. Harder later: the frontmatter now holds nested YAML, so the budget test parser must read it.
- Enforcement: `guard-preview-shots-command.test.mjs` and `preview-shots.test.mjs` under
  `.claude/hooks/tests/`; a budget-test check that an agent with `Bash` in `tools:` and the name
  `ux-designer` has the guard hook; code review of `.claude/tools/**`.
