// Turns the raw event stream into everything the views show. Pure functions: the same events
// always give the same board, which is what makes replay work.
import { personaFor } from './persona-generator.js';
import { dayKey } from './util.js';

const ActiveWindowMs = 25_000;
// A background subagent answers its delegation at once with this receipt; the real work happens later.
const AsyncLaunchReceipt = /^Async agent launched/;
// Only the reviewer's own verdict line raises a flag, so a report that merely mentions an earlier
// "CHANGES REQUIRED" (or the word "blocked" in prose) stays a normal delivery. Tolerates markdown
// bold or heading markers around the word "Verdict".
const AttentionPattern = /^[\s#>*_-]*Verdict:?[\s*_]*CHANGES REQUIRED\b/m;
// run-end can arrive moments before the hand-back report; wait this long before treating a ticket
// without a delivered report as finished. Replay and live rendering both read time from the model.
export const ReportGraceMs = 4000;

/** True for the instant answer a background delegation gets, which is not the subagent's report. */
function isLaunchReceipt(event) {
  return AsyncLaunchReceipt.test(event.text ?? '');
}

export function deriveModel(allEvents, context) {
  const { roster, cutoff, repoRoot } = context;
  const events = cutoff ? allEvents.filter((e) => e.ts <= cutoff) : allEvents;
  const now = cutoff ?? Date.now();
  const mainAgent = roster.mainAgent;

  const members = membersFor(roster, events);
  const tickets = buildTickets(events, repoRoot, now);
  const agents = buildAgentStates(members, events, tickets, mainAgent, now);

  return {
    now,
    mainAgent,
    seats: roster.seats ?? {},
    leadName: members.find((m) => m.name === mainAgent)?.persona.nickname ?? 'the lead',
    members,
    memberByName: Object.fromEntries(members.map((m) => [m.name, m])),
    tickets,
    agents,
    chat: buildChat(events, tickets, mainAgent),
    usage: buildUsage(events, members),
    files: buildFileHeat(events, repoRoot),
    timeline: buildTimeline(events, tickets, mainAgent),
    checks: buildChecks(events),
    standupDays: buildStandupDays(events, tickets, members, mainAgent, now),
    terminalLines: (agentName) => buildTerminal(events, agentName),
    range: events.length ? { from: events[0].ts, to: events.at(-1).ts } : null,
  };
}

function membersFor(roster, events) {
  const known = new Set(roster.members.map((m) => m.name));
  const guests = [...new Set(events.map((e) => e.agent).concat(events.filter((e) => e.kind === 'delegate').map((e) => e.assignee)))]
    .filter((name) => name && !known.has(name) && name !== 'main')
    .map((name) => ({
      name,
      description: 'Built-in Claude Code helper (not one of the agents in .claude/agents).',
      model: null,
      skills: [],
      persona: { ...personaFor(name), title: `Visiting helper (${name})` },
      guest: true,
    }));
  const main = roster.members.find((m) => m.name === roster.mainAgent);
  const fallbackMain = main ? [] : [{
    name: roster.mainAgent, description: 'The main Claude Code session.', model: null, skills: [],
    persona: { ...personaFor(roster.mainAgent), title: 'Main session' },
  }];
  return [...fallbackMain, ...roster.members, ...guests];
}

// ---------------------------------------------------------------- Tickets (Jira board)

function buildTickets(events, repoRoot, now) {
  const byToolUse = new Map();
  const byRun = new Map();
  const closingSayByRun = new Map(); // a run's last words, kept only while no tool call follows them
  let counter = 0;

  const ensure = (toolUseId, seed) => {
    if (toolUseId && byToolUse.has(toolUseId)) return byToolUse.get(toolUseId);
    counter += 1;
    const ticket = {
      key: `RM-${counter}`, toolUseId, title: seed.title ?? 'Task', assignee: seed.assignee, brief: seed.brief ?? '',
      createdAt: seed.ts, startedAt: null, endedAt: null, report: null, reportDelivered: false, runId: null,
      edits: [], files: new Set(), tokens: 0, lastActivity: seed.ts, toolCount: 0,
    };
    if (toolUseId) byToolUse.set(toolUseId, ticket);
    return ticket;
  };

  for (const e of events) {
    if (e.kind === 'delegate') {
      ensure(e.toolUseId, { title: e.title, assignee: e.assignee, brief: e.brief, ts: e.ts });
    } else if (e.kind === 'run-start') {
      const t = ensure(e.toolUseId, { title: e.title, assignee: e.agent, ts: e.ts });
      t.startedAt = e.ts;
      t.runId = e.run;
      byRun.set(e.run, t);
    } else if (e.kind === 'run-end') {
      const t = byRun.get(e.run);
      if (t) {
        t.endedAt = e.ts;
        t.report ??= closingSayByRun.get(e.run) ?? null; // fallback until the hand-back report arrives (see the 'report' event)
      }
    } else if (e.kind === 'report' && byRun.has(e.fromRun)) {
      const t = byRun.get(e.fromRun);
      if (!t.reportDelivered) {
        t.report = e.text;
        t.reportDelivered = true;
      }
      t.endedAt ??= e.ts;
    } else if (e.kind === 'result' && byToolUse.has(e.toolUseId) && e.run === 'main' && !isLaunchReceipt(e)) {
      const t = byToolUse.get(e.toolUseId);
      if (!t.reportDelivered) {
        t.report = e.text;
        t.reportDelivered = true;
      }
      t.endedAt ??= e.ts;
    } else if (byRun.has(e.run)) {
      const t = byRun.get(e.run);
      t.lastActivity = e.ts;
      if (e.kind === 'brief' && !t.brief) t.brief = e.text;
      if (e.kind === 'usage') t.tokens += e.output;
      if (e.kind === 'tool') t.toolCount += 1;
      if (e.kind === 'say') closingSayByRun.set(e.run, e.text);
      if (e.kind === 'tool') closingSayByRun.delete(e.run);
      if (e.kind === 'tool' && e.edit) {
        const file = relativePath(e.file, repoRoot);
        t.files.add(file);
        t.edits.push({ file, tool: e.name, changes: e.edit, ts: e.ts });
      }
    }
  }

  const tickets = [...new Set([...byToolUse.values(), ...byRun.values()])];
  for (const t of tickets) {
    t.status = ticketStatus(t, now);
  }
  return tickets;
}

function ticketStatus(t, now) {
  const finished = t.reportDelivered || (t.endedAt && now - t.endedAt >= ReportGraceMs);
  if (finished) {
    return t.report && AttentionPattern.test(t.report) ? 'attention' : 'done';
  }
  if (t.startedAt) {
    return t.assignee === 'code-reviewer' ? 'review' : 'progress';
  }
  return 'todo';
}

// ---------------------------------------------------------------- Office (who is doing what)

function buildAgentStates(members, events, tickets, mainAgent, now) {
  const lastByAgent = new Map();
  const lastSayByAgent = new Map();
  for (const e of events) {
    if (e.kind === 'usage' || e.kind === 'stop-check') continue;
    lastByAgent.set(e.agent, e);
    if (e.kind === 'say') lastSayByAgent.set(e.agent, e);
  }

  return Object.fromEntries(members.map((member) => {
    const name = member.name;
    const last = lastByAgent.get(name);
    const active = tickets.filter((t) => t.assignee === name && (t.status === 'progress' || t.status === 'review'));
    const done = tickets.filter((t) => t.assignee === name && t.status === 'done').length;
    let status = 'idle';
    if (name === mainAgent) {
      if (last && now - last.ts < ActiveWindowMs) status = 'working';
      else if (last && (last.kind === 'say' || (last.kind === 'tool' && last.name === 'AskUserQuestion'))) status = 'waiting';
    } else if (active.length > 0) {
      status = last && now - last.ts < ActiveWindowMs * 3 ? 'working' : 'thinking';
    }
    return [name, {
      status,
      last,
      lastSay: lastSayByAgent.get(name) ?? null,
      activeTickets: active,
      doneCount: done,
      bubble: bubbleFor(status, last, member),
    }];
  }));
}

function bubbleFor(status, last, member) {
  if (status === 'idle' || !last) return { icon: '💤', text: member.persona.idleLine };
  if (status === 'waiting') return { icon: '🙋', text: 'Waiting for you in the chat.' };
  if (status === 'thinking') return { icon: '💭', text: 'Thinking…' };
  if (last.kind === 'say') return { icon: '💬', text: last.text };
  if (last.kind === 'tool') return { icon: null, tool: last.name, text: last.label ?? last.name };
  if (last.kind === 'delegate') return { icon: '📨', text: `Briefing ${last.assignee}: ${last.title}` };
  if (last.kind === 'thought') return { icon: '💭', text: 'Thinking hard…' };
  if (last.kind === 'result') return { icon: '👀', text: 'Reading the results…' };
  return { icon: '⚙️', text: 'Working…' };
}

// ---------------------------------------------------------------- Group chat

function buildChat(events, tickets, mainAgent) {
  const ticketByToolUse = new Map(tickets.filter((t) => t.toolUseId).map((t) => [t.toolUseId, t]));
  const messages = [];
  const reported = new Set(); // one report per ticket: a foreground run's result and a hand-back never both show
  const pushReport = (ticket, e) => {
    if (reported.has(ticket.key)) return;
    reported.add(ticket.key);
    messages.push({ id: `report-${ticket.key}`, ts: e.ts, from: ticket.assignee, to: mainAgent, ticket, kind: 'report', text: e.text });
  };
  for (const e of events) {
    if (e.kind === 'human') {
      messages.push({ id: e.id, ts: e.ts, from: 'you', text: e.text });
    } else if (e.kind === 'say') {
      messages.push({ id: e.id, ts: e.ts, from: e.agent, text: e.text, chatter: e.agent !== mainAgent, ticket: ticketForRun(tickets, e.run) });
    } else if (e.kind === 'delegate') {
      messages.push({ id: e.id, ts: e.ts, from: mainAgent, to: e.assignee, ticket: ticketByToolUse.get(e.toolUseId), kind: 'delegate', text: e.brief });
    } else if (e.kind === 'result' && e.run === 'main' && ticketByToolUse.has(e.toolUseId) && !isLaunchReceipt(e)) {
      pushReport(ticketByToolUse.get(e.toolUseId), e);
    } else if (e.kind === 'report') {
      const ticket = ticketForRun(tickets, e.fromRun);
      if (ticket) pushReport(ticket, e);
    } else if (e.kind === 'tool' && e.name === 'AskUserQuestion') {
      messages.push({ id: e.id, ts: e.ts, from: e.agent, kind: 'question', text: e.summary });
    } else if (e.kind === 'check-failed') {
      messages.push({ id: e.id, ts: e.ts, from: 'ci-bot', kind: 'check', text: e.text });
    }
  }
  return messages;
}

function ticketForRun(tickets, runId) {
  return tickets.find((t) => t.runId === runId) ?? null;
}

// ---------------------------------------------------------------- Insights

function buildUsage(events, members) {
  const usage = Object.fromEntries(members.map((m) => [m.name, { input: 0, output: 0, cacheRead: 0, cacheWrite: 0, requests: 0, models: new Set() }]));
  for (const e of events.filter((x) => x.kind === 'usage')) {
    const u = usage[e.agent] ?? (usage[e.agent] = { input: 0, output: 0, cacheRead: 0, cacheWrite: 0, requests: 0, models: new Set() });
    u.input += e.input;
    u.output += e.output;
    u.cacheRead += e.cacheRead;
    u.cacheWrite += e.cacheWrite;
    u.requests += 1;
    if (e.model) u.models.add(e.model);
  }
  return usage;
}

function buildFileHeat(events, repoRoot) {
  const files = new Map();
  for (const e of events.filter((x) => x.kind === 'tool' && x.edit)) {
    const file = relativePath(e.file, repoRoot);
    const entry = files.get(file) ?? { file, count: 0, agents: {}, lastTs: 0 };
    entry.count += 1;
    entry.agents[e.agent] = (entry.agents[e.agent] ?? 0) + 1;
    entry.lastTs = Math.max(entry.lastTs, e.ts);
    files.set(file, entry);
  }
  return [...files.values()].sort((a, b) => b.count - a.count);
}

function buildTimeline(events, tickets, mainAgent) {
  const lanes = new Map();
  const add = (agent, from, to, label) => {
    const lane = lanes.get(agent) ?? [];
    lane.push({ from, to, label });
    lanes.set(agent, lane);
  };
  // Main session: activity bursts separated by gaps of more than five minutes.
  let burst = null;
  for (const e of events.filter((x) => x.agent === mainAgent && x.kind !== 'usage')) {
    if (burst && e.ts - burst.to < 300_000) {
      burst.to = e.ts;
    } else {
      if (burst) add(mainAgent, burst.from, burst.to, 'conversation');
      burst = { from: e.ts, to: e.ts };
    }
  }
  if (burst) add(mainAgent, burst.from, burst.to, 'conversation');
  for (const t of tickets.filter((x) => x.startedAt)) {
    add(t.assignee, t.startedAt, t.endedAt ?? t.lastActivity, `${t.key} ${t.title}`);
  }
  return lanes;
}

function buildChecks(events) {
  const stopChecks = events.filter((e) => e.kind === 'stop-check');
  return {
    turnsChecked: stopChecks.length,
    runs: stopChecks.map((e) => ({ ts: e.ts, blocked: e.blocked })),
    blocked: stopChecks.filter((e) => e.blocked).length,
    failures: events.filter((e) => e.kind === 'check-failed'),
  };
}

// ---------------------------------------------------------------- Standup

function buildStandupDays(events, tickets, members, mainAgent, now) {
  const days = new Set(events.map((e) => dayKey(e.ts)));
  days.add(dayKey(now));
  return [...days].sort().reverse().map((key) => ({
    key,
    entries: members.map((member) => {
      const mine = tickets.filter((t) => t.assignee === member.name);
      const done = mine.filter((t) => t.endedAt && dayKey(t.endedAt) === key && t.status === 'done');
      const doing = mine.filter((t) => (t.status === 'progress' || t.status === 'review') && dayKey(now) === key);
      const blockers = mine.filter((t) => t.status === 'attention' && dayKey(t.endedAt ?? t.createdAt) === key).map((t) => `${t.key} ${t.title}`);
      if (member.name === mainAgent) {
        events.filter((e) => e.kind === 'check-failed' && dayKey(e.ts) === key).forEach(() => blockers.push('Build/tests failed after a change (CI bot)'));
      }
      const delegated = member.name === mainAgent ? tickets.filter((t) => dayKey(t.createdAt) === key) : [];
      const spoke = events.filter((e) => e.agent === member.name && dayKey(e.ts) === key && e.kind !== 'usage').length;
      return { member, done, doing, blockers: [...new Set(blockers)], delegated, active: spoke > 0 };
    }),
  }));
}

// ---------------------------------------------------------------- Per-agent terminal

function buildTerminal(events, agentName) {
  const results = new Map(events.filter((e) => e.kind === 'result').map((e) => [e.toolUseId, e]));
  return events
    .filter((e) => e.agent === agentName && ['run-start', 'run-end', 'brief', 'say', 'tool', 'thought', 'human', 'delegate'].includes(e.kind))
    .map((e) => (e.kind === 'tool' || e.kind === 'delegate' ? { ...e, result: results.get(e.toolUseId) ?? null } : e));
}

export function relativePath(file, repoRoot) {
  if (!file) return '(unknown file)';
  const normalized = file.replaceAll('\\', '/');
  const root = (repoRoot ?? '').replaceAll('\\', '/').replace(/\/$/, '');
  return root && normalized.toLowerCase().startsWith(root.toLowerCase() + '/') ? normalized.slice(root.length + 1) : normalized;
}
