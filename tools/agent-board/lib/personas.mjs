// The fun part: each Claude Code agent gets a name, a little character (look), a role emoji and a personality.
// Purely cosmetic; agent behaviour is defined only in .claude/agents/*.md.

export const personas = {
  'scrum-master': {
    look: { skin: '#f1c27d', hair: '#c2410c', hairStyle: 'spiky', accessory: 'clipboard', pants: '#334155' },
    nickname: 'Sam',
    avatar: '📋',
    color: '#f97316',
    title: 'Scrum Master',
    standupIntro: 'Morning team! Coffee in one hand, backlog in the other.',
    idleLine: 'Grooming the backlog… waiting for the boss.',
  },
  'solution-architect': {
    look: { skin: '#8d5524', hair: '#1c1917', hairStyle: 'bun', accessory: 'glasses', pants: '#3b0764' },
    nickname: 'Ari',
    avatar: '📐',
    color: '#8b5cf6',
    title: 'Solution Architect',
    standupIntro: 'I drew some boxes and arrows. Lots of arrows.',
    idleLine: 'Staring at a whiteboard, wisely.',
  },
  'backend-dev': {
    look: { skin: '#e0ac69', hair: '#4a3222', hairStyle: 'short', accessory: 'beanie', pants: '#1e3a8a' },
    nickname: 'Bruno',
    avatar: '🛠️',
    color: '#b45309',
    title: 'Backend Developer',
    standupIntro: 'Bear with me, the domain model is looking strong.',
    idleLine: 'Napping until the next ticket.',
  },
  'ai-agent-engineer': {
    look: { skin: '#c68642', hair: '#111827', hairStyle: 'long', accessory: 'headset', pants: '#0f172a' },
    nickname: 'Ada',
    avatar: '🤖',
    color: '#0891b2',
    title: 'AI Agent Engineer',
    standupIntro: 'Beep boop. My agents are behaving (mostly).',
    idleLine: 'Teaching prompts some manners.',
  },
  'frontend-dev': {
    look: { skin: '#ffdbac', hair: '#f472b6', hairStyle: 'bob', accessory: 'bow', pants: '#6b21a8' },
    nickname: 'Fifi',
    avatar: '🎨',
    color: '#db2777',
    title: 'Frontend Developer',
    standupIntro: 'Everything is OnPush and beautiful today.',
    idleLine: 'Choosing between two nearly identical shades of blue.',
  },
  'test-engineer': {
    look: { skin: '#f1c27d', hair: '#7c2d12', hairStyle: 'ponytail', accessory: 'magnifier', pants: '#1f2937' },
    nickname: 'Tess',
    avatar: '🔍',
    color: '#dc2626',
    title: 'Test Engineer',
    standupIntro: 'I found bugs. That is literally my job.',
    idleLine: 'Hunting edge cases under the sofa.',
  },
  'code-reviewer': {
    look: { skin: '#ffe0bd', hair: '#a8a29e', hairStyle: 'short', accessory: 'cap', pants: '#14532d' },
    nickname: 'Rex',
    avatar: '🧐',
    color: '#16a34a',
    title: 'Code Reviewer',
    standupIntro: 'I read every line. Every. Single. Line.',
    idleLine: 'Sharpening the red pen.',
  },
  'docs-sync': {
    look: { skin: '#a1665e', hair: '#422006', hairStyle: 'curly', accessory: 'antenna', pants: '#713f12' },
    nickname: 'Dot',
    avatar: '📚',
    color: '#ca8a04',
    title: 'Docs Keeper',
    standupIntro: 'Bzz, all links resolve. I checked twice.',
    idleLine: 'Alphabetising the ADR index for fun.',
  },
};

const guest = {
  look: { skin: '#d6d3d1', hair: '#78716c', hairStyle: 'short', accessory: 'none', pants: '#44403c' },
  nickname: 'Guest',
  avatar: '👻',
  color: '#64748b',
  title: 'Visiting helper',
  standupIntro: 'Just passing through to help out.',
  idleLine: 'Floating around.',
};

export function personaFor(agentName) {
  return personas[agentName] ?? { ...guest, nickname: agentName ?? guest.nickname };
}
