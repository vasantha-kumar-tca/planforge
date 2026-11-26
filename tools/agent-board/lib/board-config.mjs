// Optional per-repository board settings in <project>/.claude/agent-board.json.
// Every field is optional; without the file the board generates everything.
//
// {
//   "title": "My Project",                     shown in the page title and header
//   "mainAgent": "scrum-master",               overrides "agent" from .claude/settings.json
//   "personas": { "<agent-name>": { "nickname", "avatar", "color", "title", "standupIntro", "idleLine",
//                                   "look": { "skin", "hair", "hairStyle", "accessory", "pants" } } },
//   "seats": { "<agent-name>": "main" | "whiteboard" | "review" | "desk-1" … }
// }
import fs from 'node:fs';
import path from 'node:path';

export const ConfigFileName = 'agent-board.json';

export function loadBoardConfig(projectRoot) {
  const file = path.join(projectRoot, '.claude', ConfigFileName);
  if (!fs.existsSync(file)) {
    return {};
  }
  try {
    const config = JSON.parse(fs.readFileSync(file, 'utf8'));
    return typeof config === 'object' && config !== null ? config : {};
  } catch (error) {
    console.error(`Ignoring ${file}: ${error.message}`);
    return {};
  }
}
