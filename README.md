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

### Run the whole app in Docker (demo)

Needs only Docker Desktop ([ADR 0027](docs/adr/0027-run-the-whole-app-from-docker-compose-for-demos.md)):

```
docker compose --profile app up -d --build --wait    # PostgreSQL, API and web; first build takes minutes
docker compose --profile app down                    # stop; the data stays
```

Open http://localhost:8080. The sample team is already in the Resource Pool.

- The web port is bound to `127.0.0.1`; change it with `REQMAPPER_WEB_PORT`.
- The demo uses its own database, `reqmapper_demo`, and its own volume for uploaded files, so it never
  mixes with the data of `dotnet run`. `docker compose down -v` deletes the dev data and the demo data.
- Language model (optional): copy [docs/setup/llm.env.example](docs/setup/llm.env.example) to `.env.llm`
  (git-ignored), set the keys and start again.
- The container health check calls `/health/live`, which ignores the language model; `/health` shows it.
- The API logs one expected warning at startup: `LlmEndpointProbe` reports that no LLM endpoint is configured. It is not an error.
- Smoke test: `pwsh tests/Docker/Invoke-DockerSmokeTest.ps1` starts the demo stack and checks that it answers. Add `-WebPort <port>` if 8081 is taken.
  Run it after changing a Dockerfile, the nginx template or `compose.yaml`.

### Optional: connect a language model

The Resource Pool needs no model. Planning does, from Day 2. Without any `Llm` setting the app starts, logs
one warning and reports `NotConfigured` at `GET /api/integrations/llm-endpoints`
([ADR 0017](docs/adr/0017-opt-in-llm-configuration-outside-checked-in-settings.md)).

Endpoints, models and routes live in user secrets, not in `appsettings*.json`. Any OpenAI-compatible
endpoint works; DeepSeek and Gemini in the example file are only configuration entries
([ADR 0010](docs/adr/0010-openai-compatible-endpoints-with-per-agent-models.md)). Apply the example
once, then set one key per endpoint (PowerShell):

```
Get-Content docs/setup/llm-user-secrets.example.json -Raw | dotnet user-secrets set --project src/App/ReqMapper.Api
dotnet user-secrets set "Llm:Endpoints:DeepSeek:ApiKey" "<key>" --project src/App/ReqMapper.Api
dotnet user-secrets set "Llm:Endpoints:Gemini:ApiKey" "<key>" --project src/App/ReqMapper.Api
```

Environment variables work too: `Llm__Endpoints__Gemini__ApiKey`. Once any endpoint is configured every
rule applies: each endpoint needs a base URL, a key and a model, `Llm:Default` is required, and every
route names a known endpoint and agent. A missing key stops the app and the message names the setting.

Only one key? Keep one endpoint, one `Default` without `Fallbacks`, and no `Agents`:

```
dotnet user-secrets set "Llm:Endpoints:Gemini:BaseUrl" "https://generativelanguage.googleapis.com/v1beta/openai/" --project src/App/ReqMapper.Api
dotnet user-secrets set "Llm:Endpoints:Gemini:Model" "gemini-flash-latest" --project src/App/ReqMapper.Api
dotnet user-secrets set "Llm:Endpoints:Gemini:ApiKey" "<key>" --project src/App/ReqMapper.Api
dotnet user-secrets set "Llm:Default:Endpoint" "Gemini" --project src/App/ReqMapper.Api
```

At startup the app sends one tiny request to each endpoint, in the background, and caches the result.
`GET /api/integrations/llm-endpoints` and `/health` read that cache; a restart checks again. A failing
endpoint never stops the app.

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
