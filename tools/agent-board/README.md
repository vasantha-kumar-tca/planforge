# Agent Board

A local web page to watch the ReqMapper **Claude Code agent team** at work, and to talk to the
scrum-master without opening the Claude app.

> This is a developer tool, not part of the product. It has nothing to do with the application's
> own agent visualisation, and the application never references it.

## Start it

Double-click **`agent-board.cmd`** in the repository root. The first run installs the board's few
packages; then a console window opens and your browser opens the board.
Close the console window to stop it.

Prerequisites: Node 20+, and the Claude Code CLI (`claude`) logged in once.

## What you see

| View | Shows |
|---|---|
| 🗺️ Floor | A top-down office: agents walk to Sam's office for briefs and reports, work at their desks, chill in the lounge when idle; sprint post-its on the whiteboard, a CI rack that blinks red when a build breaks, night mode after 7 pm |
| 🏢 Desks | One card per agent with a live status bubble: working, thinking, waiting for you, idle |
| 🗂️ Board | A Jira-style ticket for every delegation, moving To Do → In Progress → In Review → Done (or Needs Attention); click for brief, report and diff |
| # team | Group chat: you, the scrum-master's briefs, each agent's report, and (optionally) their muttering while they work |
| ☕ Standup | Per agent, per day: done, doing, blockers |
| 🖥️ Terminals | Each agent's commands, edits, outputs and narration, like the Claude app shows them (read-only) |
| 👥 Team | Profiles from `.claude/agents/*.md`: role, model, skills, stats |
| 📊 Insights | Token usage per agent, timeline, file heatmap with blame by agent, build/test check history |

Extras: replay any session with the slider (▶ to play it back), follow the latest session
automatically, and desktop notifications when the scrum-master is waiting for you.

**Talk panel (right):** a real Claude Code terminal running `claude --agent scrum-master`.
↩ Resume continues your last conversation; ＋ New starts a fresh one. Type in the message box
(Enter sends) or directly in the terminal for menus and permission prompts.

## How it works

- Reads Claude Code's local transcripts in `~/.claude/projects/<this-repo>/` **read-only**:
  the main session file and one file per subagent run.
- The talk panel runs the real `claude` CLI in a pseudo-terminal with your own login.
- No hooks, no settings changes, nothing added to the .NET solution or the Angular app.

## Cost

- The board itself costs nothing: no AI calls; standups and statuses come from the transcripts.
- Chatting in the talk panel is the same Claude Code session you would have in the app, with
  the same usage. The board adds nothing on top.

## Limits

- **Thinking:** Claude Code stores reasoning blocks without their text, so the board shows what
  agents *say* between actions, and how long they thought.
- **Format:** transcripts are Claude Code's internal format, not a public API. An update may
  break parts of the board; development itself is never affected.
- **Security:** the server listens on `127.0.0.1` only and every request needs the random key
  in the URL the launcher opens. Do not share that URL.

## Code map

| File | Purpose |
|---|---|
| `server.mjs` | HTTP + WebSocket server, polling, startup |
| `lib/transcripts.mjs` | Incremental, defensive transcript reader → events |
| `lib/terminal.mjs` | Claude Code CLI in a pseudo-terminal |
| `lib/roster.mjs`, `lib/personas.mjs` | Team from `.claude/agents`, plus names and faces |
| `lib/security.mjs` | Access key, host and origin checks |
| `public/model.js` | Pure functions: events → tickets, statuses, chat, standups, insights |
| `public/views/*.js` | One file per view |
| `public/talk.js` | xterm.js talk panel |
