// Gives any agent a stable, cute persona derived from its name, so the board works for any
// repository with zero setup. A repository can override any field in .claude/agent-board.json.
// Shared by the server (roster) and the browser (helper agents that only appear in transcripts).

const nicknames = ['Alex', 'Bea', 'Cleo', 'Dev', 'Eli', 'Faye', 'Gus', 'Hana', 'Ivo', 'Juno', 'Kai', 'Lia', 'Milo', 'Nia', 'Oli', 'Pia', 'Remy', 'Sol', 'Tara', 'Uma', 'Vic', 'Wren', 'Yuki', 'Zoe'];
const colors = ['#f97316', '#8b5cf6', '#0891b2', '#db2777', '#16a34a', '#ca8a04', '#dc2626', '#2563eb', '#9333ea', '#0d9488', '#ea580c', '#4f46e5'];
// Natural mid-range skin tones (light-medium to medium-brown); no very pale or very dark extremes.
export const skins = ['#f1c27d', '#e8b887', '#e0ac69', '#d19a66', '#c68642', '#b57b4e'];

/** The allowed skin tone closest to any colour, so custom personas stay inside the palette too. */
export function nearestSkin(hex) {
  const channels = (value) => [1, 3, 5].map((i) => Number.parseInt(value.slice(i, i + 2), 16));
  const full = expandHex(hex);
  if (!full) return skins[0]; // not a hex colour (e.g. a CSS name from agent-board.json): use the default tone
  const target = channels(full);
  const distance = (tone) => channels(tone).reduce((sum, c, i) => sum + (c - target[i]) ** 2, 0);
  return skins.reduce((best, tone) => (distance(tone) < distance(best) ? tone : best));
}
/** `#rgb` or `#rrggbb` as `#rrggbb` (lower case), or null for anything else. */
function expandHex(value) {
  const match = /^#([0-9a-f]{3}|[0-9a-f]{6})$/i.exec(String(value ?? '').trim());
  if (!match) return null;
  const digits = match[1].length === 3 ? [...match[1]].map((d) => d + d).join('') : match[1];
  return `#${digits.toLowerCase()}`;
}
const hairColors = ['#1c1917', '#4a3222', '#7c2d12', '#c2410c', '#a8a29e', '#facc15', '#111827', '#f472b6', '#422006'];
const hairStyles = ['short', 'spiky', 'bob', 'long', 'bun', 'ponytail', 'curly'];
const accessories = ['none', 'glasses', 'headset', 'beanie', 'cap', 'bow', 'antenna', 'clipboard', 'magnifier'];
const pants = ['#334155', '#1e3a8a', '#3b0764', '#14532d', '#1f2937', '#713f12', '#0f172a'];
const intros = ['Morning! Ready when you are.', 'Coffee first, then commits.', 'Yesterday went well, today will be better.', 'I have a plan. Mostly.'];
const idleLines = ['Waiting for the next ticket.', 'Refilling the coffee.', 'Tidying up the desk.', 'Reading the docs, for fun.'];

const roleHints = [
  { pattern: /scrum|lead|manager|orchestr|coordinat/, emoji: '📋' },
  { pattern: /architect|design/, emoji: '📐' },
  { pattern: /review/, emoji: '🧐' },
  { pattern: /test|qa|quality/, emoji: '🔍' },
  { pattern: /front|ui|web|angular|react/, emoji: '🎨' },
  { pattern: /back|api|server|data/, emoji: '🛠️' },
  { pattern: /doc|writer/, emoji: '📚' },
  { pattern: /ai|agent|llm|prompt|ml/, emoji: '🤖' },
  { pattern: /security/, emoji: '🛡️' },
  { pattern: /ops|deploy|devops|infra/, emoji: '🚀' },
  { pattern: /explore|search|fetch|research/, emoji: '🧭' },
];

export function hashOf(text) {
  let h = 2166136261;
  for (const ch of String(text)) {
    h ^= ch.charCodeAt(0);
    h = Math.imul(h, 16777619) >>> 0;
  }
  return h;
}

function pick(list, seed, salt) {
  return list[hashOf(`${salt}:${seed}`) % list.length];
}

/** Nicknames in this agent's preferred order (its generated one first), for resolving clashes. */
export function nicknameCandidates(name) {
  const start = hashOf(`nick:${name}`) % nicknames.length;
  return nicknames.map((_, i) => nicknames[(start + i) % nicknames.length]);
}

export function humanize(name) {
  return String(name ?? 'Agent').split(/[-_\s]+/).filter(Boolean).map((w) => w[0].toUpperCase() + w.slice(1)).join(' ');
}

export function roleEmoji(name) {
  const text = String(name ?? '').toLowerCase();
  return roleHints.find((hint) => hint.pattern.test(text))?.emoji ?? '🧑‍💻';
}

/** A complete persona for any agent name; the same name always gives the same persona. */
export function generatePersona(name) {
  return {
    nickname: pick(nicknames, name, 'nick'),
    avatar: roleEmoji(name),
    color: pick(colors, name, 'color'),
    title: humanize(name),
    standupIntro: pick(intros, name, 'intro'),
    idleLine: pick(idleLines, name, 'idle'),
    look: {
      skin: pick(skins, name, 'skin'),
      hair: pick(hairColors, name, 'hair'),
      hairStyle: pick(hairStyles, name, 'style'),
      accessory: pick(accessories, name, 'accessory'),
      pants: pick(pants, name, 'pants'),
    },
  };
}

/** Generated persona with configured fields layered on top (look is merged field by field). */
export function personaFor(name, configured = {}) {
  const generated = generatePersona(name);
  return { ...generated, ...configured, look: { ...generated.look, ...(configured.look ?? {}) } };
}
