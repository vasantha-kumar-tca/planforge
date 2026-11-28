// PreToolUse hook (Agent): decides whether a subagent may start, then records it as `started`.
// Gated: code-reviewer briefs (`Review:`, `Re-check:`) and `UX review:` / `UX re-check:` for ux-designer.
// Every other Agent call is allowed and only recorded. Rules: progress-model.mjs `decideReviewGate`.
// A gate error denies; a recording error never changes the decision (fail open). Denied calls are not recorded.
import { checkStaleSides, gateErrorReason, updateState } from './check-runner.mjs';
import { createDeadline, GateDeadlineMs, readHookInput, repoRoot } from './lib.mjs';
import { createStartedEntry, decideReviewGate, findPlanPath } from './progress-model.mjs';
import { currentBranch, nextSeq, readProgress, snapshotTree, updateProgress } from './progress-store.mjs';

// One deadline covers the lock wait and every check step, so the gate answers before its hook timeout.
const deadline = createDeadline(GateDeadlineMs);
let input;
let decision;
try {
  input = await readHookInput();
  decision = decideReviewGate(input, {
    loadProgress: () => readProgress(repoRoot, currentBranch(repoRoot)),
    checkStatus: () => ({ failures: updateState(repoRoot, (state) => checkStaleSides(repoRoot, state, { deadline }), { deadline }) }),
  });
} catch (error) {
  console.log(
    JSON.stringify({
      hookSpecificOutput: {
        hookEventName: 'PreToolUse',
        permissionDecision: 'deny',
        permissionDecisionReason: gateErrorReason(error),
      },
    }),
  );
  process.exit(0);
}

let note;
if (decision.decision !== 'deny') {
  try {
    record(input, decision);
  } catch (error) {
    note = `progress recording skipped: ${error.message}`;
  }
}

const output = {};
if (decision.decision !== 'allow' || decision.updatedInput) {
  output.hookSpecificOutput = {
    hookEventName: 'PreToolUse',
    permissionDecision: decision.decision,
    ...(decision.reason ? { permissionDecisionReason: decision.reason } : {}),
    ...(decision.updatedInput ? { updatedInput: decision.updatedInput } : {}),
  };
}
if (note) {
  output.systemMessage = note;
}
if (Object.keys(output).length > 0) {
  console.log(JSON.stringify(output));
}

function record(hookInput, { decision: verdict, updatedInput }) {
  const snapshot = snapshotTree(repoRoot);
  const at = new Date().toISOString();
  updateProgress(repoRoot, currentBranch(repoRoot), (progress) => {
    progress.plan ??= findPlanPath(hookInput.tool_input?.prompt);
    progress.entries.push(
      createStartedEntry({
        seq: nextSeq(progress),
        input: { ...hookInput, tool_input: updatedInput ?? hookInput.tool_input },
        startSnapshot: snapshot,
        viaPrompt: verdict === 'ask',
        now: at,
      }),
    );
  });
}
