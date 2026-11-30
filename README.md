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

Needs Docker Desktop and a filled-in `.env.litellm` (see "LiteLLM proxy" below) ([ADR 0027](docs/adr/0027-run-the-whole-app-from-docker-compose-for-demos.md)):

```
docker compose --profile app up -d --build --wait    # PostgreSQL, LiteLLM, API and web; first build takes minutes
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

### LiteLLM proxy

The `app` profile also starts a [LiteLLM](https://docs.litellm.ai/docs/simple_proxy) proxy
([ADR 0029](docs/adr/0029-litellm-proxy-in-the-app-compose-profile.md)). You enter provider keys and models once
in its admin UI, and the app uses a virtual key. Plain `docker compose up -d --wait` still starts only PostgreSQL.

1. Copy [docs/setup/litellm.env.example](docs/setup/litellm.env.example) to `.env.litellm` (git-ignored).
2. Generate two keys with the commands in that file and fill in `LITELLM_MASTER_KEY` (`sk-` plus at least 32 characters) and `LITELLM_SALT_KEY` (at least 32 characters). Short keys such as `sk-1234` are rejected.
3. `docker compose --profile app up -d --build --wait`, then open http://localhost:4000/ui and log in as `admin`
   with the master key. Add a provider key and a model, then create a virtual key for ReqMapper.
4. Point the app at it with the LiteLLM block in [docs/setup/llm.env.example](docs/setup/llm.env.example):
   base URL `http://litellm:4000/v1` in containers, `http://127.0.0.1:4000/v1` for `dotnet run` (`127.0.0.1`
   because compose binds IPv4 loopback only), and the virtual key as `ApiKey`.

> **Never change `LITELLM_SALT_KEY` after you stored a provider key.** The stored keys become unreadable. The only fix
> is to delete the `litellm` database and enter them again.

- Models, provider keys and virtual keys live in the `litellm` database on the shared PostgreSQL server, so they survive
  `down` and `up`. `docker compose down -v` deletes them with everything else.
- A one-shot `litellm-setup` service creates the `litellm` role and database (also on an existing volume) and refuses to
  continue without both keys. Without them compose stops with
  `service "litellm-setup" didn't complete successfully: exit 1`, and `docker compose logs litellm-setup` says which key is missing.
- For `dotnet run` on the host: `docker compose --profile app up -d --wait litellm` starts only PostgreSQL, the setup
  step and the proxy. Never use `--no-deps` for `litellm`: it skips the key check.
- API requests need a valid key (401 otherwise); only the health checks under `/health/` and the login page `/ui` answer without one. The port is bound to `127.0.0.1`; change it with `REQMAPPER_LITELLM_PORT`.
- The image is pinned by tag and digest in [compose.yaml](compose.yaml). Upgrades verify the signature first
  ([docs/dependencies/litellm-proxy-image.md](docs/dependencies/litellm-proxy-image.md)).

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
