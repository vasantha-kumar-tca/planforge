// Size and ownership budgets for always-loaded Claude context (plan: credit-optimisation C2-C6, AC6, AC10).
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
    return { file, size: bytes(text), scoped: /^---\n(?:[\s\S]*?\n)?paths:/.test(text) };
  });

const agentByName = (name) => agents.find((agent) => agent.data.name === name);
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

test('C3: CLAUDE.md is at most 7 KB and has Reporting and Compact instructions', () => {
  const text = read('CLAUDE.md');
  assert.ok(bytes(text) <= 7 * KB, `CLAUDE.md is ${bytes(text)} bytes`);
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

test('C5: an agent file plus its preloaded skills is at most 20 KB', () => {
  for (const agent of agents) {
    const preloaded = Array.isArray(agent.data.skills) ? agent.data.skills : [];
    const total = preloaded.reduce((sum, name) => sum + skills.find((skill) => skill.dir === name).size, agent.size);
    assert.ok(total <= 20 * KB, `${agent.file} loads ${total} bytes`);
  }
});

test('C6: descriptions fit (agent <= 300 chars, skill <= 200)', () => {
  for (const agent of agents) {
    assert.ok(agent.data.description.length <= 300, `${agent.file}: ${agent.data.description.length}`);
  }
  for (const skill of skills) {
    assert.ok(skill.data.description.length <= 200, `${skill.dir}: ${skill.data.description.length}`);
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

test('every skill has exactly one owner, and the owner preloads it', () => {
  const owners = new Map();
  for (const agent of agents) {
    for (const name of Array.isArray(agent.data.skills) ? agent.data.skills : []) {
      owners.set(name, [...(owners.get(name) ?? []), agent.data.name]);
    }
  }
  for (const skill of skills) {
    assert.equal(skill.data.name, skill.dir, `${skill.dir}: name matches folder`);
    const listedBy = owners.get(skill.dir) ?? [];
    assert.equal(listedBy.length, 1, `${skill.dir}: listed by ${listedBy.join(', ') || 'nobody'}`);
    if (listedBy[0] === 'scrum-master') continue; // main-session skills run in the main thread, not a fork
    assert.equal(skill.data.agent, listedBy[0], `${skill.dir}: agent matches its owner`);
    assert.equal(skill.data.context, 'fork', `${skill.dir}: context fork`);
  }
  for (const name of owners.keys()) {
    assert.ok(skills.some((skill) => skill.dir === name), `preloaded skill ${name} exists`);
  }
});

test('the CLAUDE.md team table matches the agent files (model, skills)', () => {
  const rows = read('CLAUDE.md').split('\n').filter((line) => /^\| `[a-z-]+` \(/.test(line));
  assert.equal(rows.length, agents.length, 'one row per agent');
  for (const row of rows) {
    const [, name, model, skillCell] = /^\| `([a-z-]+)` \(([A-Za-z]+)[^|]*\|[^|]*\| ([^|]*)\|$/.exec(row);
    const agent = agentByName(name);
    assert.ok(agent, `agent ${name} exists`);
    assert.equal(agent.data.model, model.toLowerCase(), `${name}: model column`);
    assert.deepEqual(
      skillCell.split(',').map((entry) => entry.trim()),
      agent.data.skills,
      `${name}: skills column`,
    );
  }
});

test('AC10: every agent file has a no-filler rule', () => {
  for (const agent of agents) {
    if (agent.data.name === 'scrum-master') continue;
    assert.match(agent.body, /No preamble, no restating the brief, no closing recap\. Verdict and facts first\./, agent.file);
  }
});

test('AC10: scrum-master has a Communication section of at most 600 chars with the no-filler rule', () => {
  const body = agentByName('scrum-master').body;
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
    'scrum-master': { model: 'opus' },
    'solution-architect': { model: 'opus' },
    'code-reviewer': { model: 'opus' },
    'ux-designer': { model: 'opus' },
    'ai-agent-engineer': { model: 'sonnet' },
    'backend-dev': { model: 'sonnet' },
    'frontend-dev': { model: 'sonnet' },
    'devex-engineer': { model: 'sonnet' },
    'test-engineer': { model: 'sonnet', effort: 'low' },
    'docs-sync': { model: 'haiku', effort: 'low' },
  };
  assert.deepEqual(agents.map((agent) => agent.data.name).sort(), Object.keys(expected).sort());
  for (const [name, want] of Object.entries(expected)) {
    const { data } = agentByName(name);
    assert.equal(data.model, want.model, `${name}: model`);
    assert.equal(data.effort, want.effort, `${name}: effort`);
  }
});

test('AC11: settings set autoCompactWindow to 180000', () => {
  assert.equal(JSON.parse(read('.claude', 'settings.json')).autoCompactWindow, 180000);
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

test('ux-designer has Bash only together with the preview-shots guard hook', () => {
  const { data } = agentByName('ux-designer');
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
