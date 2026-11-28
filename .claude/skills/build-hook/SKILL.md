---
name: build-hook
description: Build or change a Claude Code hook for ReqMapper under .claude/hooks (Node ESM, no LLM) with tests and a settings.json entry. Use for new hooks, hook refactors and hook fixes.
context: fork
agent: devex-engineer
---

# Build a hook

## Task

$ARGUMENTS

## Steps

1. Read the plan or brief for the hook contract (event, matcher, input fields, output, size
   caps). Read `.claude/hooks/lib.mjs` and one existing hook first; reuse before adding.
2. Split the code:
   - `<name>.mjs` is thin I/O: read stdin JSON, call the pure module, write stdout JSON, set exit code.
   - A pure module holds decisions and rendering: plain inputs in, plain values out. No `fs`,
     `process`, clock or git calls inside it; pass them in.
3. Node ESM, built-in modules only. `path.join`/`path.resolve`, never string-built paths or
   shell syntax. Spawn with `execFileSync`/`spawnSync` and an argument array.
4. Failure policy: fail open (exit 0 + `systemMessage`) unless the plan says the hook denies on
   error. Never let a bad input crash the session. Never log secrets.
5. Output must respect the caps in the plan (for example `additionalContext` size). Truncate
   in the pure module, and test the cap.
6. Register the hook in `.claude/settings.json` with the right event, matcher and `timeout`.
   Command form: `node "$CLAUDE_PROJECT_DIR/.claude/hooks/<name>.mjs"`.
7. Tests in `.claude/hooks/tests/` using `node:test` and `node:assert`:
   - Pure module: table-driven unit tests, including empty, malformed and boundary inputs.
   - I/O script: run it as a child process against a temp git repo created under
     `os.tmpdir()`, feed stdin JSON, assert stdout and exit code. Clean up the temp dir.
8. Run `node --test ".claude/hooks/tests/*.test.mjs"`. Fix red yourself. Never weaken or skip a test.

## Rules

- No LLM calls, no network. Hooks cost zero credits.
- Hooks write progress and state files; agents and humans do not. Do not hand-edit them.
- Keep each hook fast. Do not run builds in a hook unless the plan says so.
- Respect `workspace-budget` size limits.
- Report in the devex-engineer format: verdict and facts first, no recap.
