# ReqMapper: AI Requirement-to-Resource Mapper

An enterprise planning assistant. Give it a plain functional requirements document and your
team's resource pool, and it:

1. proposes a technology stack (explicitly mandated technology first, then what your team knows),
2. breaks the requirements into technical tasks,
3. assigns tasks to multi-skilled team members without exceeding anyone's capacity,
4. flags skill gaps and risks honestly,
5. optionally exports an executive PowerPoint deck.

Humans approve the tech blueprint and the final allocation at two checkpoints.

## Start here

- **Product vision and roadmap**: [docs/product/blueprint.md](docs/product/blueprint.md)
- **Architecture**: [docs/architecture.md](docs/architecture.md)
- **Codebase tour** (reading order for newcomers): [docs/codebase-tour.md](docs/codebase-tour.md)
- **Decisions and their reasons**: [docs/adr/](docs/adr/README.md)
- **Coding standards**: [.claude/rules/](.claude/rules/) (used by both people and Claude)

## Run it

Prerequisites: .NET SDK 11 (builds the `net10.0` target, pinned in `global.json`), .NET 10
runtime, Node 24, Docker Desktop.

```
docker compose up -d --wait                      # once: PostgreSQL on 127.0.0.1:5432
dotnet build ReqMapper.slnx
dotnet test --solution ReqMapper.slnx
dotnet run --project src/App/ReqMapper.Api       # http://localhost:5080

cd src/web
npm install
npm start                                        # http://localhost:4200
```

## Tech stack

ASP.NET Core minimal APIs (.NET 10) · Clean Architecture · Microsoft Agent Framework ·
Microsoft.Extensions.AI with any OpenAI-compatible endpoint, model chosen per agent
([ADR 0010](docs/adr/0010-openai-compatible-endpoints-with-per-agent-models.md)) ·
EF Core + PostgreSQL · Angular 22 (signals, standalone, zoneless) · xUnit v3 · Vitest.

## Working with Claude Code

Double-click `agent-board.cmd` to open the [Agent Board](tools/agent-board/README.md): watch the
agent team (office, sprint board, group chat, standups, terminals, insights) and talk to the
scrum-master from your browser.

This repository is set up for AI-assisted development with strict standards. See
[CLAUDE.md](CLAUDE.md) for how Claude works here, and [ADR 0007](docs/adr/0007-claude-code-workspace.md)
for why it is set up this way.
