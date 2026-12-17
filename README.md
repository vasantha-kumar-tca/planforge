# PlanForge: AI Requirement-to-Resource Mapper

An enterprise planning assistant. Give it a plain functional requirements document and your
team's resource pool, and it:

1. proposes a technology stack (explicitly mandated technology first, then what your team knows),
2. breaks the requirements into technical tasks,
3. assigns tasks to multi-skilled team members without exceeding anyone's capacity,
4. flags skill gaps and risks honestly,
5. optionally exports an executive PowerPoint deck.

Humans approve the tech blueprint and the final allocation at two checkpoints.

This repository is built using **AI-assisted development** with strict automated guardrails — see [AI-assisted development workflow](docs/ai-assisted-dev.md).

## Start here

- **Product vision and roadmap**: [docs/product/blueprint.md](docs/product/blueprint.md)
- **Architecture**: [docs/architecture.md](docs/architecture.md)
- **Codebase tour** (reading order for newcomers): [docs/codebase-tour.md](docs/codebase-tour.md)
- **Decisions and their reasons**: [docs/adr/](docs/adr/README.md)
- **Coding standards**: [.claude/rules/](.claude/rules/) (used by both people and Claude)
- **AI-assisted development workflow** (agents, skills, rules, hooks): [docs/ai-assisted-dev.md](docs/ai-assisted-dev.md)

## Run it

Prerequisites: .NET SDK 11 (builds the `net10.0` target, pinned in `global.json`), .NET 10
runtime, Node 24, Docker Desktop.

```
docker compose up -d --wait                      # once: PostgreSQL on 127.0.0.1:5432 and the trace dashboard
dotnet build PlanForge.slnx
dotnet test --solution PlanForge.slnx
dotnet run --project src/App/PlanForge.Api       # http://localhost:5080; traces in http://127.0.0.1:18888

cd src/web
npm install
npm start                                        # http://localhost:4200
```

### Trace dashboard

`docker compose up -d --wait` also starts the Aspire dashboard at http://127.0.0.1:18888
([ADR 0048](docs/adr/0048-traces-export-over-otlp-to-a-standalone-aspire-dashboard.md)). With `dotnet run` in Development, and in the Docker demo,
the API sends it one trace per planning run: stages, agent steps, model calls with tokens, external tool calls, and document intake with page counts.
Open **Traces** and filter on `planforge.run.id`. Without the dashboard the app runs the same; change the ports with `PLANFORGE_DASHBOARD_PORT` and `PLANFORGE_OTLP_PORT`.

### Run the whole app in Docker (demo)

Needs Docker Desktop and a filled-in `.env.litellm` (see "LiteLLM proxy" below) ([ADR 0027](docs/adr/0027-run-the-whole-app-from-docker-compose-for-demos.md)):

```
docker compose --profile app up -d --build --wait    # PostgreSQL, LiteLLM, API and web; first build takes minutes
docker compose --profile app down                    # stop; the data stays
```

Open http://localhost:8080. The sample team is already in the Resource Pool.

- The web port is bound to `127.0.0.1`; change it with `PLANFORGE_WEB_PORT`.
- The demo uses its own database, `planforge_demo`, and its own volume for uploaded files, so it never
  mixes with the data of `dotnet run`. `docker compose down -v` deletes the dev data and the demo data.
- Language model (optional): copy [docs/setup/llm.env.example](docs/setup/llm.env.example) to `.env.llm`
  (git-ignored), set the key and start again ("Optional: connect a language model" below).
- The container health check calls `/health/live`, which ignores the language model; `/health` shows it.
- The API logs one expected warning at startup: `LlmEndpointProbe` reports that no LLM endpoint is configured. It is not an error.
- Smoke test: `pwsh tests/Docker/Invoke-DockerSmokeTest.ps1` starts the demo stack and checks that it answers. Add `-WebPort <port>` if 8081 is taken.
  Run it after changing a Dockerfile, the nginx template or `compose.yaml`.

### LiteLLM proxy

The `app` profile also starts a [LiteLLM](https://docs.litellm.ai/docs/simple_proxy) proxy
([ADR 0029](docs/adr/0029-litellm-proxy-in-the-app-compose-profile.md)). You enter provider keys and models once
in its admin UI, and the app uses a virtual key. Plain `docker compose up -d --wait` still starts only PostgreSQL and the trace dashboard.

1. Copy [docs/setup/litellm.env.example](docs/setup/litellm.env.example) to `.env.litellm` (git-ignored).
2. Generate two keys with the commands in that file and fill in `LITELLM_MASTER_KEY` (`sk-` plus at least 32 characters) and `LITELLM_SALT_KEY` (at least 32 characters). Short keys such as `sk-1234` are rejected.
3. `docker compose --profile app up -d --build --wait`, then open http://localhost:4000/ui and log in as `admin`
   with the master key. Add a provider key and a model, then create a virtual key for PlanForge.
4. Create two models named `planner-fast` and `planner-reasoning` (the names in
   [appsettings.json](src/App/PlanForge.Api/appsettings.json)) and give the app the virtual key as
   `Llm:Endpoints:LiteLlm:ApiKey` (see "Optional: connect a language model" below). The base URL is already set:
   `http://127.0.0.1:4000/v1` for `dotnet run` (`127.0.0.1` because compose binds IPv4 loopback only),
   `http://litellm:4000/v1` in containers.

> **Never change `LITELLM_SALT_KEY` after you stored a provider key.** The stored keys become unreadable. The only fix
> is to delete the `litellm` database and enter them again.

- Models, provider keys and virtual keys live in the `litellm` database on the shared PostgreSQL server, so they survive
  `down` and `up`. `docker compose down -v` deletes them with everything else.
- A one-shot `litellm-setup` service creates the `litellm` role and database (also on an existing volume) and refuses to
  continue without both keys. Without them compose stops with
  `service "litellm-setup" didn't complete successfully: exit 1`, and `docker compose logs litellm-setup` says which key is missing.
- For `dotnet run` on the host: `docker compose --profile app up -d --wait litellm aspire-dashboard` starts only
  PostgreSQL, the setup step, the proxy and the trace dashboard. Never use `--no-deps` for `litellm`: it skips the key check.
- API requests need a valid key (401 otherwise); only the health checks under `/health/` and the login page `/ui` answer without one. The port is bound to `127.0.0.1`; change it with `PLANFORGE_LITELLM_PORT`.
- Prompts are stored in full (up to 100000 characters) in the LiteLLM Logs UI; change the limit with `PLANFORGE_LITELLM_MAX_PROMPT_LOG_CHARS`.
- The image is pinned by tag and digest in [compose.yaml](compose.yaml). Upgrades verify the signature first
  ([docs/dependencies/litellm-proxy-image.md](docs/dependencies/litellm-proxy-image.md)).

### Optional: connect a language model

The Resource Pool needs no model. Planning does, from Day 2. Without a key the API starts, logs one warning
and reports `NotConfigured` at `GET /api/integrations/llm-endpoints`. LLM features are unavailable until you set one
([ADR 0017](docs/adr/0017-opt-in-llm-configuration-outside-checked-in-settings.md),
[ADR 0030](docs/adr/0030-named-model-profiles-and-checked-in-llm-settings.md)).

The only secret is `Llm:Endpoints:LiteLlm:ApiKey`, a LiteLLM virtual key (see "LiteLLM proxy" above).

- Host (`dotnet run`), PowerShell:

  ```
  dotnet user-secrets set "Llm:Endpoints:LiteLlm:ApiKey" "<key>" --project src/App/PlanForge.Api
  ```

- Compose: set `Llm__Endpoints__LiteLlm__ApiKey` in `.env.llm` (copy [docs/setup/llm.env.example](docs/setup/llm.env.example)).

Everything else is checked in, in [appsettings.json](src/App/PlanForge.Api/appsettings.json) under `Llm`:

- the endpoint base URL (`Llm:Endpoints:LiteLlm:BaseUrl`);
- two model profiles: `Fast` (`planner-fast`) and `Reasoning` (`planner-reasoning`);
- the default chain (`Fast`, then `Reasoning`);
- the profile per agent: `SolutionArchitect`, `TaskDecomposer`, `ResourceMatcher` and `GapRiskReviewer` use `Reasoning`
  (fallback `Fast`); every other agent uses the default (`Fast`, fallback `Reasoning`).

`compose.yaml` overrides only the base URL (`http://litellm:4000/v1`). Any OpenAI-compatible endpoint works
([ADR 0010](docs/adr/0010-openai-compatible-endpoints-with-per-agent-models.md)).

The provider spike measured the capabilities: `Fast` and `Reasoning` both use `StructuredOutput: JsonObject` and
`ToolCalling: true` ([findings](docs/plans/day4-spikes.md#8-findings)).
Change them in `appsettings.json` under `Llm:Models:<profile>`.

Coming from the old shape? Run `dotnet user-secrets clear --project src/App/PlanForge.Api`, then set the key again.
Replace an old `.env.llm` with the new example: old keys such as `Llm__Default__Endpoint` and
`Llm__Endpoints__LiteLlm__Model` conflict with the new shape.

At startup the app sends one tiny request to each used model profile, in the background, and caches the result.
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
lead from your browser.

This repository is set up for **AI-assisted development** with strict standards. See
[docs/ai-assisted-dev.md](docs/ai-assisted-dev.md) for the delivery flow diagram and breakdown of
subagents, skills, rules, and hooks, [CLAUDE.md](CLAUDE.md) for how Claude works here, and
[ADR 0007](docs/adr/0007-claude-code-workspace.md) and
[ADR 0041](docs/adr/0041-lean-agent-team-and-on-demand-skills.md) for why it is set up this way.
