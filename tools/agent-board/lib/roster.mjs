// Reads the team from .claude/agents/*.md (name, model, description, skills) and the main-session
// agent from .claude/settings.json, then decorates each member with a persona.
import fs from 'node:fs';
import path from 'node:path';
import { personaFor } from './personas.mjs';

export function loadRoster(repoRoot) {
  const agentsDir = path.join(repoRoot, '.claude', 'agents');
  const members = fs.existsSync(agentsDir)
    ? fs
        .readdirSync(agentsDir)
        .filter((file) => file.endsWith('.md'))
        .map((file) => parseAgentFile(fs.readFileSync(path.join(agentsDir, file), 'utf8')))
        .filter((agent) => agent.name)
    : [];

  const mainAgent = readMainAgent(repoRoot) ?? 'main';
  const ordered = [
    ...members.filter((m) => m.name === mainAgent),
    ...members.filter((m) => m.name !== mainAgent),
  ];

  return {
    mainAgent,
    members: ordered.map((member) => ({ ...member, persona: personaFor(member.name) })),
  };
}

function readMainAgent(repoRoot) {
  try {
    const settings = JSON.parse(fs.readFileSync(path.join(repoRoot, '.claude', 'settings.json'), 'utf8'));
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
