# 0027. Run the whole app from Docker Compose for demos, behind a same-origin nginx proxy

- **Status**: Accepted
- **Date**: 2026-11-30
- **Extends**: [ADR 0019](0019-postgresql-on-localhost-for-the-app-database.md) (the compose
  file and its PostgreSQL service stay as decided there),
  [ADR 0017](0017-opt-in-llm-configuration-outside-checked-in-settings.md) (LLM settings stay
  outside checked-in files)

## Context

Today a demo needs the .NET 11 SDK, Node 24, two terminals and a running PostgreSQL container.
People who only want to see PlanForge should start it with one command and Docker Desktop.
Forces:

- `docker compose up -d --wait` must keep starting only PostgreSQL, on the same ports: the dev
  workflow and the database tests depend on it (ADR 0019).
- The browser calls relative URLs (`/api/...`) and opens an `EventSource` for document progress,
  so the app must be served from one origin, and the proxy must not buffer `text/event-stream`.
- Uploads go up to 100 MB (`Ingestion:MaxFileBytes`) as a raw request body; the API itself must
  answer "too large" with ProblemDetails, so the proxy limit sits one step above the API limit.
- The API applies migrations in `DatabaseInitializer` before it serves, with no retry: it must
  start only after PostgreSQL is healthy.
- Data stays on the local machine (blueprint NFR-6); no secret goes into an image or the repository
  (NFR-7); a missing LLM key must not stop the non-LLM features (ADR 0017).
- `/health` includes the LLM probe, which reports Unhealthy when a configured endpoint is down.
  An unreachable model must not mark the container unhealthy and fail `--wait`.
- The repository pins SDK 11 in `global.json`, but the app targets `net10.0`.

## Decision

- We add two services, `api` and `web`, to the existing `compose.yaml` under the compose profile
  `app`. `docker compose --profile app up -d --build --wait` starts PostgreSQL, API and web;
  without the profile only PostgreSQL starts.
- **API image** (`src/App/PlanForge.Api/Dockerfile`, build context = repository root): build on
  `mcr.microsoft.com/dotnet/sdk:11.0` (matches `global.json`), run on
  `mcr.microsoft.com/dotnet/aspnet:10.0` as the image's non-root `app` user, listening on 8080.
  `curl` is installed in the runtime stage only for the health check.
- **Web image** (`src/web/Dockerfile`, context = `src/web`): build with `node:24-alpine`
  (`npm ci`, production build), serve with `nginxinc/nginx-unprivileged` (alpine, pinned
  `major.minor`), non-root on 8080. nginx serves the SPA (`index.html` fallback) and proxies
  `/api/` and `/health` to the API. The config is an nginx template; compose sets the upstream
  and the body limit. For `/api/` it turns request and response buffering off, raises the read
  timeout to one hour for the progress stream, and sets `client_max_body_size` to 101 MB.
- **Same origin, no forwarded-headers middleware**: nginx passes `Host` with its port, so the
  `Location` headers the API builds point at `http://localhost:8080`. There is no HTTPS and no
  client-IP logic, so `UseForwardedHeaders` would add nothing.
- **Production environment with explicit settings**: the container runs with
  `ASPNETCORE_ENVIRONMENT=Production`; compose sets `Persistence__ConnectionString`,
  `Persistence__SeedSampleTeam=true`, `Ingestion__DataFolder` and the port. The demo shows the
  sample team, and nothing development-only (OpenAPI, user secrets) leaks into the image.
- **Own database, own files**: the containerised API uses the database `planforge_demo` on the
  shared PostgreSQL server (EF Core creates it on first start, then the sample team is seeded),
  and stores uploads in the named volume `planforge-api-data`. Dev data and container data never
  point at each other's files.
- **Container health = the process serves**: the API gets `GET /health/live`, which runs no
  checks. Docker probes it. `/health` keeps the full report, LLM included.
- **Secrets**: only the web port is published, on `127.0.0.1`. The PostgreSQL password reuses
  `PLANFORGE_POSTGRES_PASSWORD` with the dev-only default from ADR 0019. LLM settings come from an
  optional, git-ignored `.env.llm` (`env_file`, `required: false`); the committed example is
  `docs/setup/llm.env.example`.

## Alternatives considered

- **A separate `compose.app.yaml`**: keeps the dev file untouched, but needs `-f` flags on every
  command and repeats the PostgreSQL service. One file with a profile is one command.
- **The API serves the Angular files itself** (`wwwroot`): one image, but it mixes the frontend
  build into the .NET build, and SSE through one process hides the proxy settings a real
  deployment needs. nginx is the usual pattern and a newcomer recognises it.
- **The official `nginx` image**: runs its master process as root by default; running it non-root
  needs extra pid, cache and port changes. The unprivileged variant from the same maintainers does
  exactly that.
- **`ASPNETCORE_ENVIRONMENT=Development`**: seeds through the existing settings file, but turns
  on OpenAPI and user-secrets loading, and its connection string points at `127.0.0.1`, which is
  wrong inside a container anyway.
- **Probe `/health` from Docker**: simpler, but a wrong LLM key would mark the API unhealthy and
  stop `--wait`, although every non-LLM feature works.
- **A bash `/dev/tcp` probe instead of curl**: no extra package, but hard for a newcomer to read.

## Consequences

- Positive: one command for a full demo; the proxy settings for SSE and large uploads are written
  down in one template; the dev workflow and the database tests do not change.
- Negative: two Dockerfiles and an nginx template to maintain; the API image carries curl; the
  SDK and runtime images differ by major version, so a new SDK feature band needs a rebuild check;
  `docker compose down -v` deletes both dev and demo data.
- Later: an HTTPS or multi-host deployment would add forwarded headers and its own ADR.
- Enforcement: an integration test covers `/health/live`; the Docker smoke script
  (`tests/Docker/Invoke-DockerSmokeTest.ps1`) validates the compose file, the default service list,
  live progress, a 31 MB upload and persistence across a restart; review checks that no secret is
  in an image or file.
