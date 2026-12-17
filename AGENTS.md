# PlanForge: Agent Guidelines

PlanForge is an AI requirement-to-resource planning application built with ASP.NET Core (.NET 10) Clean Architecture, a reusable Microsoft Agent Framework library (`src/Agents/`), PostgreSQL + EF Core, and an Angular 22 frontend (`src/web/`).

## Repository map

- `src/Agents/` — Reusable NuGet-packable agents library (`Abstractions`, `Agents`, `Presentation`). Must stay independent of `src/App/`, EF Core, and ASP.NET Core.
- `src/App/` — Application layers (`Domain`, `Application.Contracts`, `Application`, `Infrastructure`, `Api`).
- `src/web/` — Angular 22 frontend (standalone components, signals, zoneless).
- `tests/` — One test project per source project, plus `PlanForge.Api.IntegrationTests`, `PlanForge.ArchitectureTests`, and `tests/Docker/`.
- `compose.yaml`, `docker/` — Local PostgreSQL, Aspire trace dashboard, LiteLLM proxy, and demo stack.
- `samples/` — Synthetic PDF requirements documents for manual testing.
- `docs/` — Architecture, codebase tour, product blueprint, ADRs, UX specs, and AI workflow docs.
- `tools/agent-board/` — Developer dashboard tool; **do not touch** or reference from app code unless explicitly asked.

## Build, lint, format, and test commands

Prerequisites: .NET 11 SDK (targets `net10.0`, pinned in `global.json`), Node 24, Docker Desktop.

```powershell
# Backend (from repository root; database tests require PostgreSQL running)
docker compose up -d --wait
dotnet build PlanForge.slnx
dotnet test --solution PlanForge.slnx
dotnet format PlanForge.slnx

# Frontend (from src/web)
npm run lint
npm run format:check
npm run test:ci
npm run build
```

## Architecture & coding invariants

- **Strict dependency boundaries**: Clean Architecture layers and package isolation are mechanically enforced by `tests/PlanForge.ArchitectureTests`. Follow [docs/architecture.md](docs/architecture.md).
- **The LLM proposes; C# decides and verifies**: Hours, capacity, skill matching, validation, and resource assignments live in deterministic, unit-tested C# — never in prompts or LLM output.
- **No shortcuts**: Compiler warnings are errors (`TreatWarningsAsErrors=true`) and ESLint enforces `strictTypeChecked` (`complexity <= 10`, `max-lines <= 300`). Never add `#pragma warning disable`, `[SuppressMessage]`, `eslint-disable`, `any`, `!` non-null assertions, `@ts-ignore`, skipped tests, or stray `Console.WriteLine`/`console.log`. Fix the root cause.
- **Tests required**: Every functional change ships with tests (unit, integration, or Vitest spec). Do not weaken assertions or skip tests to get green.
- **Document decisions**: Significant architectural or dependency changes require an ADR in `docs/adr/`; structural navigation changes update `docs/codebase-tour.md`.

## Protected & do-not-touch paths

- Never read, edit, or commit secrets: `.env`, `.env.*`, `appsettings.*.local.json`, `secrets.json`, `*.pfx`, `*.pem`, `*.key`.
- Never hand-edit EF Core generated `*.Designer.cs` / `*ModelSnapshot.cs` files, lockfiles (`package-lock.json`), or build/test outputs (`bin/`, `obj/`, `dist/`, `.angular/`, `coverage/`).
- Never modify `tools/agent-board/` unless explicitly requested.

## Deeper references

- **Architecture & layer rules**: [docs/architecture.md](docs/architecture.md)
- **Codebase tour**: [docs/codebase-tour.md](docs/codebase-tour.md)
- **Product vision & roadmap**: [docs/product/blueprint.md](docs/product/blueprint.md)
- **ADRs**: [docs/adr/README.md](docs/adr/README.md)
- **Detailed coding rules** (plain Markdown usable by any agent): [.claude/rules/](.claude/rules/)
- **Claude Code team & hook workflow**: [CLAUDE.md](CLAUDE.md) and [docs/ai-assisted-dev.md](docs/ai-assisted-dev.md)

## Git conventions

- Use Conventional Commits (`feat:`, `fix:`, `refactor:`, `docs:`, `test:`, `chore:`) and one branch per feature (`feat/<short-name>`).
- Commit and push only when explicitly asked. Never force-push (`--force` / `-f`).
