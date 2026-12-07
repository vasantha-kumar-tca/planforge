# Review loop

No hook enforces these preconditions: check them yourself before each brief.

1. **`Review:`** (full; effort medium is the agent default). Model: a cross-layer change (backend + frontend, or touching `src/Agents` and `src/App`) stays on Opus; a single-layer change gets `model: "sonnet"`. Run it only when every build step is
   done, none is BLOCKED, and the developers' `Checks:` lines are green (verify them). Brief: backlog
   item, plan path, branch, and which visual files changed (`src/web/**/*.html`, `*.scss`,
   `docs/ux/**`) so its UX review (part of `Review:`, no separate pass) checks against the spec and WCAG 2.2 AA.
2. **Must fix**: batch all findings into one send-back per developer; send each to its owner (`developer`, or `architect` for a
   spec change). **Should fix**: fix unless there is a reason not to; record skipped ones for
   the user.
3. **`Re-check:`** with a `Findings to re-check:` section listing each finding (file:line).
   Pass `model: "sonnet"` and `effort: "low"` on every `Re-check:` Agent call (no hook does
   it). One verdict per finding; no definition-of-done re-check. Needs a prior `Review:` on the
   branch. Repeat from step 2 until APPROVE.
4. **Cap**: after 2 re-checks, or before a 2nd `Review:`, stop: show the user the open findings
   and let them decide.
5. **Small fix**: no `Review:`; one `Re-check:`-style pass on the diff (correctness and tests),
   sonnet/low. Its findings count toward the same cap.
