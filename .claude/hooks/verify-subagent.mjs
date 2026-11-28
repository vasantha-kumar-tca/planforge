// SubagentStop hook: a dev agent verifies its own side before returning, its report format is
// checked once, and a finished background run is closed in the progress record. Fails open.
import fs from 'node:fs';
import path from 'node:path';
import { checkStaleSides, updateState } from './check-runner.mjs';
import { readHookInput, repoRoot, writeJsonAtomic } from './lib.mjs';
import { MaxSummaryChars, parseOutcome, truncate } from './progress-model.mjs';
import { changedSince, currentBranch, describeFiles, readProgress, updateProgress } from './progress-store.mjs';
import { decideSubagentStop, findBackgroundRun, reviewKindOfRun, sidesToCheck } from './subagent-gate.mjs';

const stateDir = path.join(repoRoot, '.claude', '.state');
const blocksFile = path.join(stateDir, 'subagent-blocks.json');

try {
  await main();
} catch (error) {
  console.log(JSON.stringify({ systemMessage: `verify-subagent skipped: ${error.message}` }));
}

async function main() {
  const input = await readHookInput();
  const agentType = input.agent_type ?? '';
  const agentId = input.agent_id ?? '';
  const blocks = readJson(blocksFile);

  const failures = verifyOwnSide(agentType);
  const decision = decideSubagentStop({
    agentType,
    failures,
    blocks: blocks[agentId] ?? 0,
    stopHookActive: Boolean(input.stop_hook_active),
    report: input.last_assistant_message,
    teamAgent: isTeamAgent(agentType),
    reviewKind: reviewKindOfRun(readProgress(repoRoot, currentBranch(repoRoot)).entries, { agentId, agentType }),
  });

  if (decision.blocks > 0) {
    blocks[agentId] = decision.blocks;
  } else {
    delete blocks[agentId];
  }
  writeJsonAtomic(blocksFile, blocks);

  if (decision.done) {
    closeBackgroundRun({ agentId, agentType, sessionId: input.session_id }, input.last_assistant_message);
  }
  if (decision.output) {
    console.log(JSON.stringify(decision.output));
  }
}

/** Runs the agent's stale sides under the build lock; returns failure texts. */
function verifyOwnSide(agentType) {
  return updateState(repoRoot, (state) => checkStaleSides(repoRoot, state, { select: (stale) => sidesToCheck(agentType, stale) }));
}

/** Team agents have a file in `.claude/agents/`; built-ins (Explore, general-purpose) do not. */
function isTeamAgent(agentType) {
  return /^[a-z][a-z0-9-]*$/.test(agentType) && fs.existsSync(path.join(repoRoot, '.claude', 'agents', `${agentType}.md`));
}

function closeBackgroundRun(run, report) {
  const branch = currentBranch(repoRoot);
  updateProgress(repoRoot, branch, (progress) => {
    const entry = findBackgroundRun(progress.entries, run);
    if (!entry) {
      return;
    }
    const files = describeFiles(repoRoot, changedSince(repoRoot, entry.startSnapshot));
    Object.assign(entry, {
      status: 'completed',
      finishedAt: new Date().toISOString(),
      outcome: parseOutcome(report),
      summary: truncate(report, MaxSummaryChars),
      files,
    });
  });
}

function readJson(file) {
  try {
    return JSON.parse(fs.readFileSync(file, 'utf8'));
  } catch {
    return {};
  }
}
