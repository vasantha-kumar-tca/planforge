// Pure decisions for the SubagentStop hook: which check sides an agent owns and whether its report obeys the format.
import { decideStopOutcome } from './checks.mjs';

export const MaxReportWords = 250;
export const MaxReviewReportWords = 400;

/** Check sides per dev agent; `'all'` = every stale side. Read-only agents are absent: no checks. */
export const sidesByAgent = {
  'backend-dev': ['backend'],
  'ai-agent-engineer': ['backend'],
  'frontend-dev': ['frontend'],
  'test-engineer': 'all',
  'devex-engineer': ['hooks'],
};

const outcomeLine = /^Outcome: (DONE|BLOCKED|APPROVE|CHANGES) - \S/;

/**
 * True when a SubagentStop belongs to a harness-internal helper (fork, summary) rather than a run the scrum-master
 * started: helpers report the main session's agent type, which no Agent call can request.
 * `mainAgent` is the `agent` setting; empty means unknown, so nothing is skipped.
 */
export function isMainSessionStop(agentType, mainAgent) {
  return Boolean(mainAgent) && agentType === mainAgent;
}

/** Stale sides this agent must verify (`[]` for agents that do not own checks). */
export function sidesToCheck(agentType, stale) {
  const sides = sidesByAgent[agentType];
  if (!sides) {
    return [];
  }
  return sides === 'all' ? stale : stale.filter(({ checkSet }) => sides.includes(checkSet.name));
}

/**
 * The open `background` entry a SubagentStop closes: by `agentId` when both sides have one, else the oldest
 * open entry of the same agent type in the same session. The launch response may carry no id,
 * or one that differs from `agent_id`; the fallback keeps the open count from growing.
 * The fallback is skipped while a synchronous run of that type is open (`started`): the stop is most
 * likely its own, and it must not close a background run.
 */
export function findBackgroundRun(entries, { agentId, agentType, sessionId }) {
  const open = (entries ?? []).filter(
    (entry) => entry.status === 'background' && (!agentType || entry.agent === agentType),
  );
  const hasOwnSyncRun = (entries ?? []).some((entry) => entry.status === 'started' && (!agentType || entry.agent === agentType));
  return (
    open.findLast((entry) => agentId && entry.agentId === agentId) ??
    (hasOwnSyncRun ? undefined : open.find((entry) => !sessionId || !entry.sessionId || entry.sessionId === sessionId))
  );
}

/**
 * Brief kind (`review`, `recheck` or null) of the run that is stopping, from the progress record.
 * A background run is matched by `agentId`; a synchronous one is the latest `started` entry of the agent type.
 * Returns undefined when no entry is found, so the caller falls back to the agent type.
 */
export function reviewKindOfRun(entries, { agentId, agentType }) {
  const entry = (entries ?? []).findLast(
    (candidate) =>
      (!agentType || candidate.agent === agentType) &&
      ((candidate.status === 'background' && agentId && candidate.agentId === agentId) || candidate.status === 'started'),
  );
  return entry ? (entry.reviewKind ?? null) : undefined;
}

/**
 * Why the report breaks the format, or null when it is fine.
 * A `Review:` brief gets the larger word cap; `reviewKind` undefined means unknown: use the agent type.
 */
export function reportProblem(text, agentType, reviewKind) {
  const lines = String(text ?? '').split(/\r?\n/);
  const first = lines.find((line) => line.trim())?.trim() ?? '';
  if (!outcomeLine.test(first)) {
    return 'The first line must be "Outcome: DONE|BLOCKED|APPROVE|CHANGES - <one line>" (verdict first, no preamble).';
  }
  const isReview = reviewKind === undefined ? agentType === 'code-reviewer' : reviewKind === 'review';
  const cap = isReview ? MaxReviewReportWords : MaxReportWords;
  const words = String(text).split(/\s+/).filter(Boolean).length;
  return words > cap ? `The report has ${words} words; the cap is ${cap}. Cut padding, keep facts.` : null;
}

/**
 * Decides the hook result. `failures` come from the agent's own checks.
 * `blocks` is the consecutive check-block count for this agent_id.
 * Returns { output, blocks, done }: `done` means the agent may stop (close its record).
 * The format block fires once: never when `stopHookActive` (a block already happened this stop),
 * and only for team agents (`teamAgent`), not for built-ins such as Explore or general-purpose.
 */
export function decideSubagentStop({ agentType, failures, blocks, stopHookActive, report, reviewKind, teamAgent = true }) {
  const outcome = decideStopOutcome(failures, stopHookActive ? blocks : 0);
  if (failures.length > 0) {
    return { output: outcome.output, blocks: outcome.consecutiveBlocks, done: !outcome.output.decision };
  }
  // A missing report (none read) is never a format problem: only a report that was read and is malformed blocks.
  const hasReport = String(report ?? '').trim() !== '';
  const problem = stopHookActive || !teamAgent || !hasReport ? null : reportProblem(report, agentType, reviewKind);
  if (problem) {
    return {
      output: { decision: 'block', reason: `Report format (CLAUDE.md Reporting): ${problem} Resend the corrected report only.` },
      blocks: 0,
      done: false,
    };
  }
  return { output: null, blocks: 0, done: true };
}
