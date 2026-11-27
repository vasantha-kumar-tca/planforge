# Agent Board

A local web page to watch a repository's **Claude Code agent team** at work, and to talk to its
main agent without opening the Claude app. It works with **any repository**: each repo gets its
own board, with zero setup.

> This is a developer tool, not part of the product. It has nothing to do with the application's
> own agent visualisation, and the application never references it.

## Start it

Double-click **`agent-board.cmd`** in the repository root. The first run installs the board's few
packages; then a console window opens and your browser opens the board.
Close the console window to stop it.

Prerequisites: Node 20+, and the Claude Code CLI (`claude`) logged in once.

## Use it in any repository

Copy two things into the other repository, then double-click its `agent-board.cmd`:

```
agent-board.cmd          (repository root)
tools/agent-board/       (this folder, without node_modules)
```

Nothing else is needed. The board:

- finds the project by itself: the nearest folder above it that has a `.claude/` directory
  (or pass `--project <path>` to `node server.mjs`);
- reads that repo's agents from `.claude/agents/*.md` and its main agent from `"agent"` in
  `.claude/settings.json` (without one, the talk panel runs plain `claude`);
- gives every agent a **stable, generated character**: name, look, colour, role emoji and desk
  are derived from the agent's name, so the same agent always looks the same;
- seats an agent with "architect"/"design" in its name at the whiteboard and one with "review"
  in the review corner; everyone else gets an open-office desk.

### Optional: customise the cast (`.claude/agent-board.json`)

Every field is optional. Anything you leave out is generated.

```json
{
  "title": "My Project",
  "mainAgent": "scrum-master",
  "personas": {
    "backend-dev": {
      "nickname": "Bruno",
      "avatar": "🛠️",
      "color": "#b45309",
      "title": "Backend Developer",
      "standupIntro": "Bear with me, the domain model is looking strong.",
      "idleLine": "Napping until the next ticket.",
      "look": { "skin": "#e0ac69", "hair": "#4a3222", "hairStyle": "short", "accessory": "beanie", "pants": "#1e3a8a" }
    }
  },
  "seats": { "backend-dev": "desk-1", "solution-architect": "whiteboard", "code-reviewer": "review" }
}
```

- `hairStyle`: `short`, `spiky`, `bob`, `long`, `bun`, `ponytail`, `curly`
- `accessory`: `none`, `glasses`, `headset`, `beanie`, `cap`, `bow`, `antenna`, `clipboard`, `magnifier`
- seats: `main` (the lead's office), `whiteboard`, `review`, or `desk-1`, `desk-2`, …

This repository's own cast (Sam, Ari, Bruno, Ada, Fifi, Tess, Rex, Dot) lives in
[`.claude/agent-board.json`](../../.claude/agent-board.json).

## What you see

| View | Shows |
|---|---|
| 🗺️ Floor | A cosy illustrated office: busy agents sit at their desks; idle ones take it easy (sofa, beanbags, coffee, window, whiteboard, bookshelf, chats with colleagues) and walk slowly along the hallway and through doorways. Rest your mouse and someone strolls over; click to greet, double-click for a terminal. Lamps glow softly in the evening, gentle sunbeams by day; sprint post-its on the whiteboard; a CI rack that blinks red when a build breaks |
| 🏢 Desks | One card per agent with a live status bubble: working, thinking, waiting for you, idle |
| 🗂️ Board | A Jira-style ticket for every delegation, moving To Do → In Progress → In Review → Done (or Needs Attention); click for brief, report and diff |
| # team | Group chat: you, the lead's briefs, each agent's report, and (optionally) their muttering while they work |
| ☕ Standup | Per agent, per day: done, doing, blockers |
| 🖥️ Terminals | Each agent's commands, edits, outputs and narration, like the Claude app shows them (read-only) |
| 👥 Team | Profiles from `.claude/agents/*.md`: role, model, skills, stats |
| 📊 Insights | Token usage per agent, timeline, file heatmap with blame by agent, build/test check history |

Also on the floor: **Biscuit the office cat** naps in sunny spots, eats at her bowl, rubs against idle agents and investigates your cursor (click to pet her). A **dance party** with confetti starts whenever a ticket is delivered or the build turns green again after failing; the 🎉 button throws one any time.

Extras: replay any session with the slider (▶ to play it back), follow the latest session
automatically, and desktop notifications when the lead is waiting for you (clicking one opens
the talk panel). Light, dark or system theme (🌓 button).

**Works on any screen:** desktop has a navigation rail and a resizable talk panel (drag the
divider or use the arrow keys); tablet uses an icon rail and a slide-over talk drawer; phone
uses a bottom tab bar, a ⋯ menu for session and replay controls, a full-screen talk sheet from
the lead's floating button, and a swipeable office floor. Built-in Claude Code
helpers (for example Explore or web-fetch) show up as visiting characters.

**Talk panel (right):** a real Claude Code terminal running `claude --agent <main agent>`.
Pick any previous session from the list to resume it (`claude --resume <id>`), or click ＋ New to
start a fresh one. Type directly in the terminal to chat, use slash commands, and answer prompts.

## How it works

- Reads Claude Code's local transcripts in `~/.claude/projects/<project>/` **read-only**:
  the main session file and one file per subagent run.
- The talk panel runs the real `claude` CLI in a pseudo-terminal with your own login.
- No hooks, no settings changes, nothing added to the project's build.

## Cost

- The board itself costs nothing: no AI calls; standups and statuses come from the transcripts.
- Chatting in the talk panel is the same Claude Code session you would have in the app, with
  the same usage. The board adds nothing on top.

## Manual checks

The patcher in `public/morph.js` works on the live DOM and has no automated browser test (no extra
packages). Its pure rules are unit tested in `test/morph-rules.test.mjs`. After changing it, run
`npm start` and check in the browser:

1. **Scroll survives updates:** open the 🗂️ Board with enough tickets to scroll a column, scroll
   it, and wait for a live update. The column must not jump. In 🗨️ chat, scrolled to the bottom
   it follows new messages; scrolled up it stays put.
2. **Section opens when its report arrives:** open an in-progress ticket (modal shows "Not
   reported yet."). When the agent hands back its report, "Report back" opens by itself with the
   text. Likewise "Changes" opens when the first edit arrives.
3. **User choice wins:** collapse "Brief" (or "Report back") yourself, wait for more updates:
   it stays collapsed. Open a section that was closed: it stays open.
4. **Switching resets:** close and reopen a ticket, or pick another session: sections follow the
   content again and the view starts at the latest entry.
5. **Order changes:** when a ticket moves lane, its card keeps its animation and does not flash.

## Limits

- **Thinking:** Claude Code stores reasoning blocks without their text, so the board shows what
  agents *say* between actions, and how long they thought.
- **Format:** transcripts are Claude Code's internal format, not a public API. An update may
  break parts of the board; development itself is never affected.
- **Large sessions** take a few seconds to load the first time (the whole transcript is read).
- **Security:** the server listens on `127.0.0.1` only and every request needs the random key
  in the URL the launcher opens. Do not share that URL.

## Code map

| File | Purpose |
|---|---|
| `server.mjs` | HTTP + WebSocket server, polling, startup |
| `lib/project.mjs` | Finds the project (`--project` or nearest `.claude/` folder) |
| `lib/board-config.mjs` | Loads the optional `.claude/agent-board.json` |
| `lib/roster.mjs` | Team from `.claude/agents`, personas, seats |
| `lib/transcripts.mjs` | Incremental, defensive transcript reader → events |
| `lib/terminal.mjs` | Claude Code CLI in a pseudo-terminal |
| `lib/security.mjs` | Access key, host and origin checks |
| `public/persona-generator.js` | Stable generated personas (shared by server and browser) |
| `public/character.js` | The cute SVG characters |
| `public/model.js` | Pure functions: events → tickets, statuses, chat, standups, insights |
| `public/morph.js`, `public/morph-rules.js` | In-place DOM patching; the pure rules (user-toggled sections, keys) are testable |
| `public/views/*.js` | One file per view |
| `public/talk.js` | xterm.js talk panel |
