// Size and ownership budgets for always-loaded Claude context (plan: credit-optimisation C2-C6, AC6, AC10;
// ADR 0041: lean team, skills loaded on demand from each agent's skill table).
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
const claudeDir = path.join(root, '.claude');
const KB = 1024;

const read = (...parts) => fs.readFileSync(path.join(root, ...parts), 'utf8').replace(/\r\n/g, '\n');
const bytes = (text) => Buffer.byteLength(text, 'utf8');

const keyValue = /^([A-Za-z][\w-]*):\s*(.*)$/;

// Parses the frontmatter subset used here: scalars, lists, nested mappings and lists of mappings (hooks:).
function parseBlock(lines, start, indent) {
  let i = start;
  if (lines[i].text.startsWith('- ')) {
    const list = [];
    while (i < lines.length && lines[i].indent === indent && lines[i].text.startsWith('- ')) {
      const rest = lines[i].text.slice(2).trim();
      if (keyValue.test(rest)) {
        lines[i] = { indent: indent + 2, text: rest };
        const [map, next] = parseBlock(lines, i, indent + 2);
        list.push(map);
        i = next;
      } else {
        list.push(rest);
        i += 1;
      }
    }
    return [list, i];
  }
  const map = {};
  while (i < lines.length && lines[i].indent === indent) {
    const pair = keyValue.exec(lines[i].text);
    assert.ok(pair, `frontmatter line is not key: value: ${lines[i].text}`);
    i += 1;
    if (pair[2] !== '') {
      map[pair[1]] = pair[2].trim();
    } else if (i < lines.length && lines[i].indent > indent) {
      [map[pair[1]], i] = parseBlock(lines, i, lines[i].indent);
    } else {
      map[pair[1]] = [];
    }
  }
  return [map, i];
}

function parseFrontmatter(text) {
  const match = /^---\n([\s\S]*?)\n---\n?([\s\S]*)$/.exec(text);
  assert.ok(match, 'file has frontmatter');
  const lines = match[1]
    .split('\n')
    .filter((line) => line.trim() !== '')
    .map((line) => ({ indent: /^ */.exec(line)[0].length, text: line.trim() }));
  const [data] = lines.length ? parseBlock(lines, 0, 0) : [{}];
  return { data, body: match[2] };
}

const agents = fs
  .readdirSync(path.join(claudeDir, 'agents'))
  .filter((file) => file.endsWith('.md'))
  .map((file) => {
    const text = read('.claude', 'agents', file);
    return { file, text, size: bytes(text), ...parseFrontmatter(text) };
  });

const skills = fs
  .readdirSync(path.join(claudeDir, 'skills'), { withFileTypes: true })
  .filter((entry) => entry.isDirectory())
  .map((entry) => {
    const text = read('.claude', 'skills', entry.name, 'SKILL.md');
    return { dir: entry.name, text, size: bytes(text), ...parseFrontmatter(text) };
  });

const rules = fs
  .readdirSync(path.join(claudeDir, 'rules'))
  .filter((file) => file.endsWith('.md'))
  .map((file) => {
    const text = read('.claude', 'rules', file);
    return { file, text, size: bytes(text), lines: text.split('\n').length, scoped: /^---\n(?:[\s\S]*?\n)?paths:/.test(text) };
  });

const agentByName = (name) => agents.find((agent) => agent.data.name === name);
const unquote = (value) => value.replace(/^(["'])(.*)\1$/, '$2');

// Skill names in an agent body's "## Skills" table: rows like "| `name` | when |".
function skillTable(body) {
  const match = /(?:^|\n)## Skills\n([\s\S]*?)(?=\n## |$(?![\s\S]))/.exec(body);
  if (!match) return [];
  return [...match[1].matchAll(/^\| `([a-z0-9-]+)` \|/gm)].map((row) => row[1]);
}
const ruleSize = (file) => rules.find((rule) => rule.file === file).size;

test('parseFrontmatter reads nested mappings under hooks', () => {
  const text =
    '---\nname: x\nhooks:\n  PreToolUse:\n    - matcher: "Bash"\n      hooks:\n        - type: command\n          command: \'node "a b.mjs"\'\n          timeout: 15\nmodel: opus\n---\nbody';
  const { data } = parseFrontmatter(text);
  assert.equal(data.model, 'opus');
  assert.equal(data.hooks.PreToolUse[0].matcher, '"Bash"');
  assert.deepEqual(data.hooks.PreToolUse[0].hooks, [{ type: 'command', command: '\'node "a b.mjs"\'', timeout: '15' }]);
});

test('parseFrontmatter reads scalars and lists', () => {
  const { data, body } = parseFrontmatter('---\nname: x\nskills:\n  - a\n  - b\neffort: low\n---\nbody');
  assert.deepEqual(data, { name: 'x', skills: ['a', 'b'], effort: 'low' });
  assert.equal(body, 'body');
});

test('skillTable reads skill names from the Skills section only', () => {
  const body = '## Skills\n\nLoad a skill only when the task matches; never preload.\n\n| Skill | Load when |\n|---|---|\n| `a-b` | x |\n| `c` | y |\n\n## Other\n| `d` | z |';
  assert.deepEqual(skillTable(body), ['a-b', 'c']);
  assert.deepEqual(skillTable('no table'), []);
});

test('C3: CLAUDE.md is at most 7 KB and 110 lines and has Reporting and Compact instructions', () => {
  const text = read('CLAUDE.md');
  assert.ok(bytes(text) <= 7 * KB, `CLAUDE.md is ${bytes(text)} bytes`);
  assert.ok(text.split('\n').length <= 110, `CLAUDE.md is ${text.split('\n').length} lines`);
  assert.match(text, /^## Reporting$/m);
  assert.match(text, /^## Compact instructions$/m);
  assert.equal((text.match(/^\| Agent \(model\)/gm) ?? []).length, 1, 'one team table');
});

test('C2: global rules are small and architecture.md is path-scoped', () => {
  const global = rules.filter((rule) => !rule.scoped);
  const total = global.reduce((sum, rule) => sum + rule.size, 0);
  assert.ok(total <= 3.5 * KB, `global rules are ${total} bytes: ${global.map((rule) => rule.file).join(', ')}`);
  assert.ok(ruleSize('no-shortcuts.md') <= 2.25 * KB, 'no-shortcuts.md <= 2.25 KB');
  assert.ok(ruleSize('git.md') <= 1 * KB, 'git.md <= 1 KB');
  const architecture = read('.claude', 'rules', 'architecture.md');
  for (const glob of ['src/**', 'tests/**', 'docs/architecture.md', 'docs/adr/**', 'docs/plans/**', 'Directory.Packages.props', '*.slnx']) {
    assert.ok(architecture.includes(`- "${glob}"`), `architecture.md paths include ${glob}`);
  }
});

test('ADR 0041: every rule is under 200 lines and the split topic rules are path-scoped', () => {
  for (const rule of rules) {
    assert.ok(rule.lines < 200, `${rule.file} is ${rule.lines} lines`);
  }
  assert.ok(!rules.some((rule) => rule.file === 'agent-framework.md'), 'agent-framework.md was split');
  for (const file of ['agents-library.md', 'agents-contracts.md', 'agents-workflow.md', 'external-tools.md', 'llm-endpoints.md', 'app-layers.md']) {
    const rule = rules.find((candidate) => candidate.file === file);
    assert.ok(rule, `${file} exists`);
    assert.ok(rule.scoped, `${file} has paths:`);
  }
  const agentsLibrary = read('.claude', 'rules', 'agents-library.md');
  assert.ok(agentsLibrary.includes('- "src/Agents/**"'), 'agents-library.md loads for src/Agents/**');
});

test('C1: no agent file starts by reading CLAUDE.md or whole rule files', () => {
  for (const agent of agents) {
    assert.doesNotMatch(agent.body, /Read `CLAUDE\.md`/, agent.file);
    assert.doesNotMatch(agent.body, /Read `\.claude\/rules\//, agent.file);
    assert.doesNotMatch(agent.body, /Read `CLAUDE\.md` and `docs\/product\/blueprint\.md`/, agent.file);
  }
});

test('C5: SKILL.md is at most 8 KB and the LLM provider detail is on demand', () => {
  for (const skill of skills) {
    assert.ok(skill.size <= 8 * KB, `${skill.dir} is ${skill.size} bytes`);
  }
  const referenceDir = path.join(claudeDir, 'skills', 'configure-llm-provider', 'reference');
  const references = fs.readdirSync(referenceDir).filter((file) => file.endsWith('.md'));
  assert.ok(references.length > 0, 'configure-llm-provider has reference/*.md');
  const skill = skills.find((entry) => entry.dir === 'configure-llm-provider');
  for (const reference of references) {
    assert.ok(skill.text.includes(`reference/${reference}`), `SKILL.md links reference/${reference}`);
  }
});

test('ADR 0041: no agent preloads skills and each agent file is at most 5 KB', () => {
  for (const agent of agents) {
    assert.equal(agent.data.skills, undefined, `${agent.file}: no skills: key`);
    assert.ok(agent.size <= 5 * KB, `${agent.file} is ${agent.size} bytes`);
  }
});

test('ADR 0041: SKILL.md bodies are at most 4 KB (detail goes to reference/)', () => {
  for (const skill of skills) {
    assert.ok(skill.size <= 4 * KB, `${skill.dir} is ${skill.size} bytes`);
  }
});

test('C6: descriptions fit (agent <= 300 chars, skill <= 160 and starts with "Use when")', () => {
  for (const agent of agents) {
    assert.ok(agent.data.description.length <= 300, `${agent.file}: ${agent.data.description.length}`);
  }
  for (const skill of skills) {
    const description = unquote(skill.data.description);
    assert.ok(description.length <= 160, `${skill.dir}: ${description.length}`);
    assert.match(description, /^Use when /, skill.dir);
  }
});

test('C8: generated and bulky files are denied for Read', () => {
  const settings = JSON.parse(read('.claude', 'settings.json'));
  const deny = settings.permissions.deny;
  for (const target of ['bin', 'obj', 'node_modules', 'dist', '.angular', 'coverage']) {
    assert.ok(deny.includes(`Read(**/${target}/**)`), `deny Read ${target}`);
  }
  for (const target of ['package-lock.json', 'Migrations/*.Designer.cs', 'Migrations/*ModelSnapshot.cs']) {
    assert.ok(deny.includes(`Read(**/${target})`), `deny Read ${target}`);
  }
});

// Skills that may be listed by more than one agent (none today: the developer owns update-codebase-tour).
const sharedSkills = new Set();

test('ADR 0041: skills load inline on demand, each in some agent skill table, each table entry exists', () => {
  const listedBy = new Map();
  for (const agent of agents) {
    assert.match(agent.body, /Load a skill only when the task matches; never preload\./, agent.file);
    for (const name of skillTable(agent.body)) {
      assert.ok(skills.some((skill) => skill.dir === name), `${agent.file}: skill ${name} exists`);
      listedBy.set(name, [...(listedBy.get(name) ?? []), agent.data.name]);
    }
    if (skillTable(agent.body).length > 0) assert.match(agent.data.tools, /\bSkill\b/, `${agent.file}: tools include Skill`);
  }
  for (const skill of skills) {
    assert.equal(skill.data.name, skill.dir, `${skill.dir}: name matches folder`);
    assert.equal(skill.data.context, undefined, `${skill.dir}: no context: fork`);
    assert.equal(skill.data.agent, undefined, `${skill.dir}: no agent:`);
    const owners = listedBy.get(skill.dir) ?? [];
    const allowed = sharedSkills.has(skill.dir) ? 2 : 1;
    assert.ok(owners.length >= 1 && owners.length <= allowed, `${skill.dir}: listed by ${owners.join(', ') || 'nobody'}`);
  }
});

test('the CLAUDE.md team table matches the agent files (model, skill tables) and names one owner per skill', () => {
  const rows = read('CLAUDE.md').split('\n').filter((line) => /^\| `[a-z-]+` \(/.test(line));
  assert.equal(rows.length, agents.length, 'one row per agent');
  const owned = [];
  for (const row of rows) {
    const [, name, model, skillCell] = /^\| `([a-z-]+)` \(([A-Za-z]+)[^|]*\|[^|]*\| ([^|]*)\|$/.exec(row);
    const agent = agentByName(name);
    assert.ok(agent, `agent ${name} exists`);
    assert.equal(agent.data.model, model.toLowerCase(), `${name}: model column`);
    const cell = skillCell.split(',').map((entry) => entry.trim()).filter((entry) => entry !== '');
    owned.push(...cell);
    assert.deepEqual(
      skillTable(agent.body).filter((skill) => cell.includes(skill)),
      cell,
      `${name}: skills column lists skills from its table, in table order`,
    );
    for (const skill of skillTable(agent.body).filter((entry) => !cell.includes(entry))) {
      assert.ok(sharedSkills.has(skill), `${name}: ${skill} is in its table but not its CLAUDE.md row`);
    }
  }
  assert.deepEqual([...owned].sort(), skills.map((skill) => skill.dir).sort(), 'every skill has exactly one owner row');
});

test('AC10: every agent file has a no-filler rule', () => {
  for (const agent of agents) {
    if (agent.data.name === 'lead') continue;
    assert.match(agent.body, /No preamble, no restating the brief, no closing recap\. Verdict and facts first\./, agent.file);
  }
});

test('AC10: lead has a Communication section of at most 600 chars with the no-filler rule', () => {
  const body = agentByName('lead').body;
  const match = /(?:^|\n)## Communication\n([\s\S]*?)(?=\n## |$(?![\s\S]))/.exec(body);
  assert.ok(match, 'Communication section exists');
  const section = match[1].trim();
  assert.ok(section.length <= 600, `Communication is ${section.length} chars`);
  assert.match(section, /result first/i);
  assert.match(section, /no preamble/i);
  assert.match(section, /recap/i);
});

test('AC10 and user decisions: models and effort', () => {
  const expected = {
    lead: { model: 'sonnet' },
    architect: { model: 'opus', effort: 'medium' },
    reviewer: { model: 'opus', effort: 'medium' },
    developer: { model: 'sonnet' },
    'devex-engineer': { model: 'sonnet' },
  };
  assert.deepEqual(agents.map((agent) => agent.data.name).sort(), Object.keys(expected).sort());
  for (const [name, want] of Object.entries(expected)) {
    const { data } = agentByName(name);
    assert.equal(data.model, want.model, `${name}: model`);
    assert.equal(data.effort, want.effort, `${name}: effort`);
  }
});

test('AC11: settings set autoCompactWindow to 180000 and the main session model to plain sonnet', () => {
  const settings = JSON.parse(read('.claude', 'settings.json'));
  assert.equal(settings.autoCompactWindow, 180000);
  assert.equal(settings.model, 'sonnet');
});

test('AC10: settings never set CLAUDE_CODE_EFFORT_LEVEL', () => {
  assert.doesNotMatch(read('.claude', 'settings.json'), /CLAUDE_CODE_EFFORT_LEVEL/);
});

function frontmatterProblems(text) {
  const match = /^---\n([\s\S]*?)\n---\n/.exec(text);
  if (!match) return ['no frontmatter block'];
  const problems = [];
  for (const line of match[1].split('\n')) {
    if (line.trim() === '') continue;
    const isItem = line.trim().startsWith('- ');
    const text = isItem ? line.trim().slice(2).trim() : line.trim();
    const pair = /^([A-Za-z][\w-]*):(?: (.*))?$/.exec(text);
    if (!pair) {
      if (!isItem) problems.push(`not a key/value line: ${line.slice(0, 60)}`);
      continue;
    }
    const value = (pair[2] ?? '').trim();
    if (value && !/^["'[{|>]/.test(value) && /: |\s#/.test(value)) {
      problems.push(`${pair[1]}: unquoted plain scalar contains ": " or " #"`);
    }
  }
  return problems;
}

test('frontmatterProblems flags an unquoted ": " and accepts quoted values', () => {
  assert.deepEqual(frontmatterProblems('---\nname: x\ndescription: a: b\n---\n'), ['description: unquoted plain scalar contains ": " or " #"']);
  assert.deepEqual(frontmatterProblems('---\nname: x\ndescription: "a: b"\nskills:\n  - s\n---\n'), []);
  assert.equal(frontmatterProblems('no block').length, 1);
});

test('frontmatterProblems accepts nested hooks and flags a bad nested value', () => {
  const nested =
    '---\nname: x\nhooks:\n  PreToolUse:\n    - matcher: "Bash"\n      hooks:\n        - type: command\n          command: \'node "a.mjs"\'\n---\n';
  assert.deepEqual(frontmatterProblems(nested), []);
  const bad = nested.replace('command: \'node "a.mjs"\'', 'command: node: a.mjs');
  assert.deepEqual(frontmatterProblems(bad), ['command: unquoted plain scalar contains ": " or " #"']);
});

test('frontmatter is valid YAML-like key/values with the required keys', () => {
  for (const agent of agents) {
    assert.deepEqual(frontmatterProblems(agent.text), [], agent.file);
    for (const key of ['name', 'description']) assert.ok(agent.data[key], `${agent.file}: ${key}`);
    assert.ok(agent.data.tools || agent.data.model, `${agent.file}: tools or model`);
  }
  for (const skill of skills) {
    assert.deepEqual(frontmatterProblems(skill.text), [], skill.dir);
    for (const key of ['name', 'description']) assert.ok(skill.data[key], `${skill.dir}: ${key}`);
  }
});

test('ADR 0041: only lead can start agents, and settings run lead as the main session', () => {
  for (const agent of agents) {
    if (agent.data.name === 'lead') continue;
    assert.doesNotMatch(agent.data.tools, /\bAgent\b/, agent.file);
  }
  assert.match(agentByName('lead').data.tools, /^Agent\(architect, developer, reviewer, devex-engineer\)/);
  assert.equal(JSON.parse(read('.claude', 'settings.json')).agent, 'lead');
});

test('architect has Bash only together with the preview-shots guard hook', () => {
  const { data } = agentByName('architect');
  assert.match(data.tools, /\bBash\b/);
  const entry = data.hooks.PreToolUse.find((candidate) => /\bBash\b/.test(candidate.matcher));
  assert.ok(entry, 'PreToolUse entry matching Bash');
  const commands = entry.hooks.map((hook) => hook.command);
  assert.ok(commands.some((command) => command.includes('guard-preview-shots-command.mjs')), commands.join('; '));
  assert.ok(fs.existsSync(path.join(claudeDir, 'hooks', 'guard-preview-shots-command.mjs')));
});

function adaptedFiles() {
  const files = [];
  for (const skill of skills) {
    files.push(['.claude', 'skills', skill.dir, 'SKILL.md']);
    const referenceDir = path.join(claudeDir, 'skills', skill.dir, 'reference');
    if (fs.existsSync(referenceDir)) {
      for (const file of fs.readdirSync(referenceDir).filter((name) => name.endsWith('.md'))) {
        files.push(['.claude', 'skills', skill.dir, 'reference', file]);
      }
    }
  }
  return files.map((parts) => ({ file: parts.join('/'), text: read(...parts) })).filter(({ text }) => text.includes('Adapted from'));
}

test('ADR 0033: every file that says "Adapted from" names a 40-hex SHA listed in THIRD_PARTY_NOTICES.md', () => {
  const notices = read('.claude', 'skills', 'THIRD_PARTY_NOTICES.md');
  const adapted = adaptedFiles();
  assert.ok(adapted.length >= 3, 'craft-visual-design, ux-review and web-interface-rules are adapted');
  for (const { file, text } of adapted) {
    const sha = /@([0-9a-f]{40})\b/.exec(text);
    assert.ok(sha, `${file}: names a 40-hex commit SHA`);
    assert.ok(notices.includes(sha[1]), `${file}: SHA ${sha[1]} appears in THIRD_PARTY_NOTICES.md`);
  }
});
