// Builds the team for any project: agents from .claude/agents/*.md, the main-session agent from
// .claude/settings.json, personas (generated, then overridden by .claude/agent-board.json), and
// where everyone sits on the office floor.
import fs from 'node:fs';
import path from 'node:path';
import { nicknameCandidates, personaFor } from '../public/persona-generator.js';

const SpecialSeats = [
  { seat: 'whiteboard', pattern: /architect|design/ },
  { seat: 'review', pattern: /review/ },
];

export function loadRoster(projectRoot, config) {
  const agentsDir = path.join(projectRoot, '.claude', 'agents');
  const agents = fs.existsSync(agentsDir)
    ? fs
        .readdirSync(agentsDir)
        .filter((file) => file.endsWith('.md'))
        .map((file) => parseAgentFile(fs.readFileSync(path.join(agentsDir, file), 'utf8')))
        .filter((agent) => agent.name)
    : [];

  const mainAgent = config.mainAgent ?? readMainAgent(projectRoot) ?? 'main';
  const ordered = [...agents.filter((a) => a.name === mainAgent), ...agents.filter((a) => a.name !== mainAgent)];
  const members = withUniqueNicknames(
    ordered.map((agent) => ({ ...agent, persona: personaFor(agent.name, config.personas?.[agent.name]) })),
    config.personas ?? {},
  );

  return { mainAgent, members, seats: assignSeats(members, mainAgent, config.seats ?? {}) };
}

/** Seats: 'main' (own office), 'whiteboard', 'review', or 'desk-N' in the open office. */
function assignSeats(members, mainAgent, configuredSeats) {
  const seats = { ...configuredSeats };
  const taken = new Set(Object.values(seats));
  if (!seats[mainAgent] && members.some((m) => m.name === mainAgent)) {
    seats[mainAgent] = 'main';
    taken.add('main');
  }
  for (const { seat, pattern } of SpecialSeats) {
    const candidate = members.find((m) => !seats[m.name] && pattern.test(m.name));
    if (candidate && !taken.has(seat)) {
      seats[candidate.name] = seat;
      taken.add(seat);
    }
  }
  let desk = 1;
  for (const member of members.filter((m) => !seats[m.name])) {
    while (taken.has(`desk-${desk}`)) desk += 1;
    seats[member.name] = `desk-${desk}`;
    taken.add(`desk-${desk}`);
  }
  return seats;
}

/** Generated nicknames can collide; configured ones are kept as the user wrote them. */
function withUniqueNicknames(members, configuredPersonas) {
  const used = new Set(members.filter((m) => configuredPersonas[m.name]?.nickname).map((m) => m.persona.nickname));
  return members.map((member) => {
    if (configuredPersonas[member.name]?.nickname) return member;
    const nickname = nicknameCandidates(member.name).find((candidate) => !used.has(candidate)) ?? member.name;
    used.add(nickname);
    return { ...member, persona: { ...member.persona, nickname } };
  });
}

function readMainAgent(projectRoot) {
  try {
    const settings = JSON.parse(fs.readFileSync(path.join(projectRoot, '.claude', 'settings.json'), 'utf8'));
    return typeof settings.agent === 'string' ? settings.agent : null;
  } catch {
    return null;
  }
}

/** Minimal frontmatter reader for the fields the board shows. */
function parseAgentFile(text) {
  const match = text.match(/^---\r?\n([\s\S]*?)\r?\n---/);
  if (!match) {
    return {};
  }
  const frontmatter = match[1];
  const field = (key) => frontmatter.match(new RegExp(`^${key}:\\s*(.*)$`, 'm'))?.[1]?.trim() ?? null;
  const skillsBlock = frontmatter.match(/^skills:\s*\r?\n((?:\s+-\s+.*\r?\n?)+)/m)?.[1] ?? '';
  return {
    name: field('name'),
    description: field('description'),
    model: field('model'),
    tools: field('tools'),
    skills: [...skillsBlock.matchAll(/-\s+(.+)/g)].map((m) => m[1].trim()),
  };
}
