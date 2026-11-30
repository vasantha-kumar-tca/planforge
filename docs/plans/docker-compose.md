# Plan: run the whole app from Docker for demos

**Gate 1: approved** (2026-11-30). Branch `chore/docker-compose`. ADR:
[0027](../adr/0027-run-the-whole-app-from-docker-compose-for-demos.md) (Accepted). Builds on
[0019](../adr/0019-postgresql-on-localhost-for-the-app-database.md) (compose and PostgreSQL) and
[0017](../adr/0017-opt-in-llm-configuration-outside-checked-in-settings.md) (LLM settings).
No UI change, so no UX step.

## 1. Goal

Someone with only Docker Desktop runs `docker compose --profile app up -d --build --wait`, opens
http://localhost:8080 and demos Projects, Resource Pool and live document progress. The sample
team is already there. The dev workflow (`docker compose up -d --wait`, `dotnet run`, `npm start`)
and the database tests do not change. Satisfies AC1 to AC7.

## 2. Design

No Domain, Application or Agents change. One small Api change; the rest is build and deployment
files.

- **ReqMapper.Api**: `EndpointRouteBuilderExtensions` maps `GET /health/live` with
  `HealthCheckOptions { Predicate = _ => false }`: it runs no checks and answers 200 while the
  process serves. Docker probes it, so a down LLM endpoint does not fail `--wait`. `/health` keeps
  the full report. Because `DatabaseInitializer` migrates in `StartAsync`, a listening API already
  has its schema; liveness is enough.
- **`src/App/ReqMapper.Api/Dockerfile`** (context = repository root, multi-stage):
  - `build`: `mcr.microsoft.com/dotnet/sdk:11.0`. Copy `global.json`, `Directory.Build.props`,
    `Directory.Packages.props`, `.editorconfig`, `src/Agents/Directory.Build.props` and the seven
    `src/**/*.csproj` the Api needs; `dotnet restore src/App/ReqMapper.Api`; then copy `src/App`
    and `src/Agents`; `dotnet publish -c Release --no-restore -o /app/publish`. Warnings stay
    errors, exactly like the local build.
  - `final`: `mcr.microsoft.com/dotnet/aspnet:10.0`. `apt-get install --no-install-recommends curl`
    (health check only) and clean the apt lists; `mkdir /app/data` owned by `$APP_UID` so the new
    named volume inherits that owner; `USER $APP_UID`; `EXPOSE 8080`; `ENTRYPOINT ["dotnet",
    "ReqMapper.Api.dll"]`. No `ENV` with configuration values: compose sets them.
- **`/.dockerignore`** (for the API context): `**/bin`, `**/obj`, `.git`, `.vs`, `.idea`, `.claude`,
  `src/web`, `tests`, `tools`, `docs`, `src/App/ReqMapper.Api/data`, `.env*`, `**/*.user`,
  `**/appsettings.*.local.json`, `**/secrets.json`.
- **`src/web/Dockerfile`** (context = `src/web`, multi-stage):
  - `build`: `node:24-alpine`; `NG_CLI_ANALYTICS=false`; copy `package.json` and
    `package-lock.json` (tracked in git), `npm ci`; copy the rest; `npm run build` (production is the default
    configuration). Output: `dist/web/browser`.
  - `final`: `nginxinc/nginx-unprivileged:<current stable>-alpine` (pin `major.minor`, the builder
    checks Docker Hub). Copy the build to `/usr/share/nginx/html` and `nginx/default.conf.template`
    to `/etc/nginx/templates/`. It runs as non-root on 8080 already.
- **`src/web/nginx/default.conf.template`**: one `server` on 8080.
  - `/`: static files, `try_files $uri $uri/ /index.html` for client routes; long cache for hashed
    assets, `no-cache` for `index.html`.
  - `^~ /api/` (the `^~` prefix stops the static-asset regexes from ever shadowing API routes),
    `= /health` and `= /health/live`: `proxy_pass ${REQMAPPER_API_UPSTREAM}`; `proxy_http_version 1.1`;
    `proxy_set_header Connection ""`; `Host $http_host` (keeps `:8080`, so the API's `Location`
    headers are right); `X-Forwarded-For`, `X-Forwarded-Proto` for logs only.
  - SSE and uploads, on `/api/`: `proxy_buffering off`, `proxy_cache off`,
    `proxy_request_buffering off` (the 100 MB body streams to the API), `proxy_read_timeout 1h`,
    `client_max_body_size ${REQMAPPER_MAX_UPLOAD_SIZE}`. gzip stays off for `text/event-stream`
    (the default `gzip_types` does not include it; a comment says why).
  - Security headers on responses (the template lists them).
  - The nginx image's entrypoint substitutes only defined environment variables, so `$uri` and
    `$http_host` survive.
- **`src/web/.dockerignore`**: `node_modules`, `dist`, `.angular`, `coverage`, `.vscode`, `*.log`.
- **`compose.yaml`**: `postgres` unchanged (no profile). New, both `profiles: [app]`:
  - `api`: `build` (context `.`, dockerfile above); `depends_on: postgres: service_healthy`;
    environment in §3.2; `env_file: [{ path: .env.llm, required: false }]`; volume
    `reqmapper-api-data:/app/data`; no published port; health check
    `curl -fsS http://127.0.0.1:8080/health/live` (interval 5s, timeout 3s, retries 10,
    start_period 30s for the first migration).
  - `web`: `build` (context `src/web`); `depends_on: api: service_healthy`; environment
    `REQMAPPER_API_UPSTREAM`, `REQMAPPER_MAX_UPLOAD_SIZE`; port
    `127.0.0.1:${REQMAPPER_WEB_PORT:-8080}:8080` (loopback only, NFR-6); health check
    `wget -q -O /dev/null http://127.0.0.1:8080/` (busybox wget ships in alpine).
  - `volumes`: add `reqmapper-api-data`. The header comment explains both commands.
- **`docs/setup/llm.env.example`**: the `Llm__...` variables from
  `llm-user-secrets.example.json` as `KEY=value` lines with empty keys and a comment: copy to
  `.env.llm` in the repository root (already git-ignored by `.env.*`). Named so the secrets hook
  and `.gitignore` do not catch the example.

Decisions and why (the user chose the first two at Gate 1; details in ADR 0027):

- **Production, not Development.** Development would enable OpenAPI and user secrets and its
  connection string points at `127.0.0.1`, wrong in a container. Production with explicit compose
  settings shows how the app is really configured, and `Persistence__SeedSampleTeam=true` still
  gives the demo its sample team.
- **Separate database `reqmapper_demo`, separate file volume.** The dev API stores uploads in
  `src/App/ReqMapper.Api/data`, the container in a volume. Sharing one database would leave
  documents whose files live in the other place, and startup recovery (ADR 0026) would fail them.
  `MigrateAsync` creates the database (the `reqmapper` user is the server owner), and the
  first-start check seeds it.
- **No forwarded-headers middleware**: one origin, plain HTTP, no client-IP logic.
- No new NuGet or npm package. Two new base images (`aspnet`/`sdk` from Microsoft, nginx
  unprivileged from the nginx maintainers; BSD/MIT/Apache licences), evaluated in the ADR's
  alternatives.

## 3. Contracts

### 3.1 Endpoint

`GET /health/live` → 200 `text/plain` `Healthy`. Runs no registered checks. Never 503 while the
process serves. Proxied by nginx like `/health`.

### 3.2 Compose configuration (all in `compose.yaml`, defaults shown)

| Variable | Where | Value |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | api | `Production` |
| `ASPNETCORE_HTTP_PORTS` | api | `8080` |
| `Persistence__ConnectionString` | api | `Host=postgres;Port=5432;Database=reqmapper_demo;Username=reqmapper;Password=${REQMAPPER_POSTGRES_PASSWORD:-reqmapper-dev-only}` |
| `Persistence__SeedSampleTeam` | api | `true` |
| `Ingestion__DataFolder` | api | `/app/data` |
| `Llm__...` | api, from `.env.llm` | optional; absent = `NotConfigured` |
| `REQMAPPER_API_UPSTREAM` | web | `http://api:8080` |
| `REQMAPPER_MAX_UPLOAD_SIZE` | web | `101m` (one step above `Ingestion:MaxFileBytes`, so the API answers 413 with ProblemDetails) |
| `REQMAPPER_WEB_PORT` | host | `8080` |

The container talks to PostgreSQL on the compose network (`postgres:5432`), so
`REQMAPPER_POSTGRES_PORT` affects only the host port, as today.

### 3.3 Angular

No change: the services already call relative `/api/...` URLs and `new EventSource(url)`.

## 4. Flow

Main scenario:

1. `docker compose --profile app up -d --build --wait` builds both images.
2. `postgres` starts; `pg_isready` turns healthy.
3. `api` starts; `DatabaseInitializer` connects to `postgres`, finds no `reqmapper_demo`, creates
   and migrates it, seeds the sample team; ingestion recovery and worker start; Kestrel listens on
   8080; `/health/live` turns healthy.
4. `web` starts; the entrypoint renders the template; wget on `/` turns healthy; `--wait` returns.
5. Browser → `localhost:8080/projects` → nginx returns `index.html`; the app calls
   `/api/projects` → nginx → `api:8080`.
6. Upload: `POST /api/projects/{id}/documents?fileName=...` streams through nginx unbuffered →
   202 with `Location: http://localhost:8080/api/...`; the browser opens
   `GET .../documents/{documentId}/events`; nginx forwards each `progress` event at once.
7. `docker compose --profile app down` and `up` again: the database and `/app/data` persist; no
   second seed.

Failure: PostgreSQL never turns healthy (for example, its host port is already taken) → `api`
is never started, `--wait` exits non-zero and names `postgres`. If the
API itself fails (bad setting), `DatabaseInitializer` or `ValidateOnStart` logs one clear message,
the container exits, `--wait` fails, and `docker compose logs api` shows the reason.

## 5. Tests

- **ReqMapper.Api.IntegrationTests**: `/health/live` returns 200 when a test-registered check is
  Unhealthy, while `/health` returns 503 in the same factory; `/health/live` returns 200 in the
  normal factory.
- **Docker smoke script** `tests/Docker/Invoke-DockerSmokeTest.ps1` (PowerShell 7, `curl.exe`).
  It runs under its own compose project name (`-p reqmapper-smoke`) on PostgreSQL port 5434 and
  web port `-WebPort` (default 8081), so it never touches the developer's data, and runs `down -v`
  at the end, also on failure. It calls `http://127.0.0.1:<WebPort>`, not `localhost`, because
  compose binds the web port to IPv4 loopback only:
  1. `docker compose config --quiet` and `--profile app config --quiet` succeed.
  2. `docker compose config --services` lists only `postgres` (AC2); with the profile:
     `postgres`, `api`, `web`.
  3. `up -d --build --wait` succeeds (AC1, AC6 health checks).
  4. `GET /` contains the app shell element `<rm-app-shell`; `GET /projects` (client route) returns `index.html`.
  5. `GET /api/resource-pool/members` returns the seeded team (AC3: schema and seed exist).
  6. Create a project, upload a small `.md` file, read the `events` stream with `curl -N
     --max-time 60` and see a `progress` event before the stream ends (AC1 live streaming).
  7. Upload a 31 MB text file (above Kestrel's 30 MB default and nginx's 1 MB default) → 202;
     upload 100 MB + 1 KB → 413 ProblemDetails from the API, not nginx's HTML page (AC4).
  8. `restart api`, wait healthy, `GET` the document: still `Ready` (AC4 persistence).
  9. `docker image inspect` both images: `Config.User` is not empty or `root` (AC6).
- **Not in `dotnet test`**: building images takes minutes and ADR 0019 keeps the test run to one
  PostgreSQL server. The test-engineer runs the smoke script for this change and reports it under
  `Checks:`; the README tells contributors to run it after changing a Dockerfile, the template or
  `compose.yaml`.
- **Manual (AC1)**: open http://localhost:8080, add a team member, create a project, upload a file
  and watch the stages move.
- **AC5 review check**: `docker history` and the image file list show no `.env*`, no
  `appsettings.*.local.json`, no keys; `git status` shows no `.env.llm`.

## 6. Work breakdown

None of these steps has a dedicated skill for container files; each owner follows §2 and the
coding rules.

1. [backend-dev · add-api-endpoint] `GET /health/live` in `EndpointRouteBuilderExtensions`.
2. [backend-dev · no dedicated skill] `src/App/ReqMapper.Api/Dockerfile` and `/.dockerignore`;
   check with `docker build -f src/App/ReqMapper.Api/Dockerfile .`.
3. [frontend-dev · no dedicated skill] `src/web/Dockerfile`, `src/web/nginx/default.conf.template`,
   `src/web/.dockerignore`; check with `docker build src/web`. (Parallel with 2.)
4. [backend-dev · no dedicated skill] `compose.yaml` (`api`, `web`, profile, volume),
   `docs/setup/llm.env.example`, README section "Run the whole app in Docker" (command, URL,
   `.env.llm`, `REQMAPPER_WEB_PORT`, separate demo database, `down -v` wipes dev and demo data,
   smoke script). Depends on 2 and 3.
5. [test-engineer · write-backend-tests] the `/health/live` integration tests and
   `tests/Docker/Invoke-DockerSmokeTest.ps1`; run both and report.
6. [code-reviewer · security-review] images, `.dockerignore` files, compose and nginx: non-root,
   no secrets, loopback-only port, proxy limits.
7. [docs-sync · update-codebase-tour] a "Running in Docker" entry linking the two Dockerfiles, the
   nginx template and `compose.yaml`. (ADR 0027 is already Accepted in the index.)

## 7. Risks and open questions

- **Base image tags**: `sdk:11.0` is new (.NET 11 GA on 2026-11-10); if the image's SDK is older
  than `global.json` allows, the build fails clearly. Pin the nginx tag the builder verifies.
- **Data protection keys**: if ASP.NET Core logs warnings about keys kept in the container, they
  are harmless here (no auth cookies); note it in the README, do not mount keys.
- **Slow first build**: the restore and `npm ci` layers cache; later builds are fast.
- **Open questions**: none. Resolved at Gate 1: Production with `Persistence__SeedSampleTeam=true`
  set in compose; a separate `reqmapper_demo` database on the same PostgreSQL server;
  `src/web/package-lock.json` is tracked in git, so `npm ci` works.

## 8. ADRs written

- [docs/adr/0027-run-the-whole-app-from-docker-compose-for-demos.md](../adr/0027-run-the-whole-app-from-docker-compose-for-demos.md) (Accepted)
