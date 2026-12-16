# 0008. Agent board as a workspace-neutral developer tool

- **Status**: Accepted
- **Date**: 2026-11-26

## Context

The [agent board](../../tools/agent-board/README.md) lets the user watch the Claude Code agent
team (office floor, sprint board, group chat, standups, terminals, insights) and talk to the main
agent from a browser. It started with PlanForge's team hard-coded: agent names, personas, desk
positions and labels. The user wants every repository to get its own board without setting it
up each time, while this repository keeps its board exactly as it is.

## Decision

- The board stays in this repository at `tools/agent-board/` and contains **no project-specific
  code**. Any repository uses it by copying that folder and `agent-board.cmd`.
- The project is found automatically: `--project <path>`, otherwise the nearest folder with a
  `.claude/` directory above where the board runs.
- Agents and the main agent come from the project's `.claude/agents/*.md` and
  `.claude/settings.json`.
- Personas are **generated** from each agent's name (stable nickname, look, colour, role emoji),
  and seats are assigned by simple rules (architect at the whiteboard, reviewer in the review
  corner, others at desks).
- A project can override anything in an optional `.claude/agent-board.json`. PlanForge's cast
  (Sam, Ari, Bruno, Ada, Fifi, Tess, Rex, Dot) and seats moved there unchanged.

## Alternatives considered

- **Separate repository or global npm tool**: one install for all repos, but this repository
  would no longer contain the board and every repo would depend on an external install.
- **Keep personas in code with a per-project switch**: every new repository would need code
  changes.
- **Require a config file per repository**: works, but contradicts "no setup every time".

## Consequences

- Positive: zero setup for new repositories; this repository's board is identical (verified by
  comparing rooms, desks, character drawings, seat positions and the talk panel before and after).
- Negative: generated names can feel arbitrary until a repository adds its own config;
  copies of the board in several repositories evolve separately.
- Enforcement: the board contains no references to PlanForge agent names (checked during review);
  the config contract is documented in the board README.
