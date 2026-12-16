# Plan: LiteLLM proxy in Docker Compose

**Gate 1: approved by the user on 2026-11-30** (answers in §7). Branch `chore/litellm-proxy`. ADR:
[0029](../adr/0029-litellm-proxy-in-the-app-compose-profile.md) (Proposed). Image evaluation:
[litellm-proxy-image.md](../dependencies/litellm-proxy-image.md). Infrastructure only: no C#,
Angular or UI change, so no UX step.

## 1. Goal

A developer copies one example file, generates two keys, runs
`docker compose --profile app up -d --wait` and opens LiteLLM's admin UI at
http://localhost:4000/ui. There they add provider keys and models once, and create a virtual key
for PlanForge. Everything survives restarts. The app reaches the proxy as a normal
`Llm:Endpoints` entry (ADR 0010). Satisfies AC1 to AC7 and closes the blueprint follow-up
"LiteLLM proxy: confirm the `/v1` base path works with the OpenAI .NET SDK".

User decisions (fixed): LiteLLM data in its own `litellm` database on the existing `postgres`
service; the service runs only with the `app` profile; `LITELLM_MASTER_KEY` and
`LITELLM_SALT_KEY` come from a git-ignored `.env.litellm`.

## 2. Design

No change in Domain, Application, Infrastructure, Api or the agents library.

- **`compose.yaml`**: two new services under `profiles: [app]`, and the `api` service waits for
  the proxy (shape below; ADR 0029 has the reasons).
- **`docker/litellm/setup.sh`** (new, POSIX `sh`, LF through `.gitattributes`): the one-shot
  setup step. In order:
  1. Fail unless `LITELLM_MASTER_KEY` starts with `sk-` and has at least 32 characters after
     it, and `LITELLM_SALT_KEY` has at least 32 characters; the documentation example `sk-1234`
     is rejected. Key values are never printed. Message for a missing key: `LiteLLM setup:
     LITELLM_MASTER_KEY is missing. Copy docs/setup/litellm.env.example to .env.litellm and fill
     it in (README, "LiteLLM proxy").`
  2. `psql -v ON_ERROR_STOP=1` as `planforge`: create role `litellm` with `LOGIN` if missing,
     else `ALTER ROLE ... PASSWORD` (so a changed password applies); create database `litellm`
     `OWNER litellm` if missing (`SELECT ... WHERE NOT EXISTS ... \gexec`); `REVOKE ALL ON
     DATABASE litellm FROM PUBLIC`. Pass the password as a psql variable (`:'password'`), never
     echo it. Touch no other database.
  3. Print `LiteLLM setup: database litellm is ready.` and exit 0.
- **`docs/setup/litellm.env.example`** (new): `LITELLM_MASTER_KEY=` and `LITELLM_SALT_KEY=`,
  empty. Header: copy to `.env.litellm`; key commands
  (`"sk-" + [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)).ToLower()`
  in PowerShell, `echo "sk-$(openssl rand -hex 32)"` in bash); the master key logs in to the UI
  as `admin`; **never change the salt key after storing a provider key**: stored keys become
  unreadable, and the only fix is dropping the `litellm` database and entering them again.
- **`docs/setup/llm.env.example`**: a commented alternative block for routing through LiteLLM:
  `Llm__Endpoints__LiteLlm__BaseUrl=http://litellm:4000/v1`, `__Model=` (the model name created
  in the UI), `__StructuredOutput=JsonObject`, `__ToolCalling=false`, `__ApiKey=` (a virtual
  key), `Llm__Default__Endpoint=LiteLlm`. Model and capability values are examples; the provider
  spike chooses real ones.
- **`README.md`**: a "LiteLLM proxy" subsection under "Run the whole app in Docker": copy the
  example, generate keys, the UI URL and login, the salt-key warning, the error you see without
  keys (`docker compose logs litellm-setup` shows the reason), host dev
  (`docker compose --profile app up -d --wait litellm`, then base URL `http://127.0.0.1:4000/v1`
  in user secrets; `127.0.0.1` because compose binds IPv4 loopback only), `down -v` deletes
  LiteLLM's keys too, never use `--no-deps` for `litellm`.

Compose shape (the builder fills in the digest; values are the design, not final text):

```yaml
  litellm-setup:
    profiles: [app]
    image: postgres:18                      # same image as postgres: nothing new to pull
    depends_on: { postgres: { condition: service_healthy } }
    env_file: [{ path: "${PLANFORGE_LITELLM_ENV_FILE:-.env.litellm}", required: false }]
    environment:
      PGHOST: postgres
      PGUSER: planforge
      PGPASSWORD: ${PLANFORGE_POSTGRES_PASSWORD:-planforge-dev-only}
      PGDATABASE: planforge
      LITELLM_POSTGRES_PASSWORD: ${PLANFORGE_LITELLM_POSTGRES_PASSWORD:-litellm-dev-only}
    volumes: ["./docker/litellm/setup.sh:/setup.sh:ro"]
    entrypoint: ["sh", "/setup.sh"]
  litellm:
    profiles: [app]
    image: ghcr.io/berriai/litellm:v1.108.15@sha256:<digest>   # comment: version, digest, cosign check date
    user: "65534:65534"                     # the image defaults to root
    depends_on: { litellm-setup: { condition: service_completed_successfully } }
    env_file: [{ path: "${PLANFORGE_LITELLM_ENV_FILE:-.env.litellm}", required: false }]
    environment:
      DATABASE_URL: postgresql://litellm:${PLANFORGE_LITELLM_POSTGRES_PASSWORD:-litellm-dev-only}@postgres:5432/litellm
      STORE_MODEL_IN_DB: "True"
      LITELLM_MIGRATION_DIR: /tmp/litellm-migrations   # root file system is read-only
    ports: ["127.0.0.1:${PLANFORGE_LITELLM_PORT:-4000}:4000"]
    read_only: true
    tmpfs: [/tmp (size-limited, noexec), /app/.cache (64m)]   # as LiteLLM's own compose example
    cap_drop: [ALL]
    security_opt: [no-new-privileges:true]
    healthcheck:
      test: ["CMD", "python3", "-c", "import urllib.request; urllib.request.urlopen('http://127.0.0.1:4000/health/liveliness')"]
      interval: 5s, timeout: 5s, retries: 12, start_period: 60s   # first start runs migrations
  api:   # existing service, one addition
    depends_on: { litellm: { condition: service_healthy } }
```

Patterns: none in code. The setup step is the "init container" pattern: a one-shot job that
prepares state before the main container starts.

## 3. Contracts

No C# port, DTO, endpoint or Angular model changes. The contracts are configuration:

- `.env.litellm`: `LITELLM_MASTER_KEY` (required, `sk-` plus at least 32 characters, not the
  example `sk-1234`), `LITELLM_SALT_KEY` (required, at least 32 characters, never changed after
  first use).
- Optional shell or root `.env` variables: `PLANFORGE_LITELLM_PORT` (default 4000),
  `PLANFORGE_LITELLM_POSTGRES_PASSWORD` (default `litellm-dev-only`),
  `PLANFORGE_LITELLM_ENV_FILE` (default `.env.litellm`; the smoke test sets it).
- App endpoint: base URL `http://litellm:4000/v1` in containers, `http://127.0.0.1:4000/v1` on
  the host; `ApiKey` is a LiteLLM virtual key.
- PostgreSQL: role `litellm` (login, no superuser, no `CREATEDB`), database `litellm` owned by it.

## 4. Flow

Main: `docker compose --profile app up -d --build --wait`

1. `postgres` starts and becomes healthy (unchanged).
2. `litellm-setup` checks both keys, creates or updates role and database, exits 0.
3. `litellm` starts, runs its Prisma migrations in `litellm`, answers `/health/liveliness`.
4. `api` starts (now after `litellm`), runs its own migrations and its one-time endpoint probe.
5. `web` starts; `--wait` returns when all long-running services are healthy.

Failure: `.env.litellm` missing or master key empty. Step 2 prints the message and exits 1;
compose reports `service "litellm-setup" didn't complete successfully: exit 1` and starts neither
`litellm`, `api` nor `web`. `docker compose logs litellm-setup` shows which key is missing. The
builder records the exact compose wording in the README.

## 5. Tests

No `dotnet test` or Angular test applies: nothing compiled changes. Two layers:

**Repo check: extend `tests/Docker/Invoke-DockerSmokeTest.ps1`** (its own project
`planforge-smoke`, new parameter `-LiteLlmPort` default 4001, `down -v` at the end). It writes a
throwaway env file with generated keys into its work folder and sets
`PLANFORGE_LITELLM_ENV_FILE`, so it never reads the developer's `.env.litellm`.

- Check 2 changes: plain services still `postgres` (AC3); app services
  `api,litellm,litellm-setup,postgres,web`.
- New, before the full start, AC5: plain `up -d --wait`; create a marker table with one row in
  `planforge` (`compose exec postgres psql`).
- New AC4: with `PLANFORGE_LITELLM_ENV_FILE` pointing at a missing file, and again at a file with
  an empty master key, `--profile app up -d --wait litellm` fails, and `logs litellm-setup`
  contains `LITELLM_MASTER_KEY is missing`.
- Check 3 (`up --build --wait`) now also proves AC1 health. New AC1: `GET /ui` (follow
  redirects) returns 200 HTML.
- New AC5 (after start): the marker row is still there; `planforge_demo` exists; `litellm`
  exists with owner `litellm`; `litellm` cannot select from the marker table.
- New AC7: `POST /v1/chat/completions` with no key, and with a wrong key, returns 401.
- New AC2: with the master key, `POST /model/new` (a clearly named smoke-test model and a
  dummy provider key; no provider is ever called) and `POST /key/generate`; then `down` (no
  `-v`) and `up --wait`; `GET /model/info` still lists the model and the virtual key gets 200
  from `GET /v1/models`. This also runs `litellm-setup` a second time (idempotency).
- New AC6 network path: `compose exec api curl -fsS http://litellm:4000/health/liveliness`.

**Manual script (AC6 end to end, AC1 UI, AC5 on a real existing volume)**, run once by the user
because it needs a real provider key:

1. Note `docker compose exec postgres psql -U planforge -l` and the row count of one table in
   `planforge` and in `planforge_demo`.
2. Copy `docs/setup/litellm.env.example` to `.env.litellm`, fill both keys.
3. `docker compose --profile app up -d --build --wait` succeeds.
4. Open http://localhost:4000/ui, log in as `admin` with the master key. Add one provider key
   and one model; create a virtual key.
5. `curl.exe -i http://127.0.0.1:4000/v1/chat/completions -H "Content-Type: application/json"
   -d "{...}"` without a key: 401. With `Authorization: Bearer <virtual key>`: 200 with an answer.
6. Add the LiteLLM block to `.env.llm` with the virtual key;
   `docker compose --profile app up -d --wait --force-recreate api`. `GET
   http://localhost:8080/health` reports the `LiteLlm` endpoint Healthy. This is the OpenAI .NET
   SDK calling `/v1/chat/completions` through `http://litellm:4000/v1` (AC6, follow-up closed).
7. `docker compose --profile app down`, then step 3 again: the model and key are still in the UI
   (AC2).
8. Repeat step 1: same databases plus `litellm`, same row counts (AC5).
9. `docker compose down`, then `docker compose up -d --wait`: only `postgres` runs (AC3).

## 6. Work breakdown

None of these steps has a dedicated skill for compose files.

1. [devex-engineer · author-agent-workflow] Make `backend-dev` the owner of `compose.yaml`,
   `docker/**`, the backend Dockerfiles and `docs/setup/*.env.example` (agent definition and the
   CLAUDE.md table); `frontend-dev` keeps `src/web` container files; `test-engineer` owns
   `tests/Docker/**`, including the compose smoke script. No product agent owned compose before.
   Parallel with 2.
2. [backend-dev · no dedicated skill] Pick and verify the image (conditions 2 to 4 of the
   evaluation: version, cosign check, digest), then write `docker/litellm/setup.sh`, the
   `compose.yaml` changes, `docs/setup/litellm.env.example`, the `llm.env.example` block and the
   README subsection. Check: `docker compose config --quiet` with and without the profile, and
   one local start.
3. [test-engineer · write-backend-tests] Extend the smoke script as in §5; run it and report
   under `Checks:`. Depends on 2.
4. [code-reviewer · security-review] Digest pin and comment, loopback binding, hardening flags,
   no secret committed or echoed by `setup.sh`, least-privilege role, README warnings.
5. User runs the manual script in §5 (needs a real provider key); the scrum-master records the
   result.
6. [docs-sync · update-codebase-tour] Add `docker/litellm/setup.sh` and the LiteLLM services to
   "Running in Docker"; mark the blueprint follow-up "LiteLLM proxy: confirm the /v1 base path"
   done with a link to this plan, as was done for the PdfPig row; set ADR 0029 to Accepted in
   the index once approved. Depends on 5.

## 7. Risks and open questions

- **Demo needs `.env.litellm`**: with the proxy in the `app` profile and AC4, a demo without
  LiteLLM keys no longer starts. This follows from the user's decisions; the user confirmed it
  at gate 1 (answer 1 below).
- **Facts the builder confirms against the pinned image** (from LiteLLM's docs and compose
  example, not yet run here): `/health/liveliness` needs no key; `python3` is in the image;
  the UI is at `/ui` with `admin` and the master key; the master key must start with `sk-`;
  migrations work with `LITELLM_MIGRATION_DIR` on a read-only root. If one is wrong, step 2 stops
  and returns to the architect.
- **Compose error wording** for a failed one-shot dependency differs between compose versions;
  the README quotes what the builder sees.
- **Image churn and security**: frequent CVEs; upgrades are manual and reviewed. The pin
  protects against a re-pointed tag, not against a bad version we choose, hence the seven-day
  rule. The pin is `v1.108.15` by digest because v1.108.16 to v1.108.21 were under seven days
  old on 2026-11-30. Follow-up (routine): re-pin to the newest 1.108.x patch that is at least
  seven days old, with the same signature check and smoke test.
- **Hooks and the example file**: `.claude/hooks/guard-protected-files.mjs` blocks writes to any
  path whose file name is `.env` or starts with `.env.` (so `.env.litellm.example` in the root
  would be blocked, and `.gitignore`'s `.env.*` would ignore it too). `settings.json` denies
  reading `./.env.*`. `docs/setup/litellm.env.example` matches neither, so Claude can write it.
  Claude cannot read or write `.env.litellm`; the user fills it in.

User answers at gate 1 (2026-11-30):

1. LiteLLM stays in the `app` profile. The user accepts that `docker compose --profile app up`
   now needs a filled-in `.env.litellm` (ADR 0027's "one command" demo needs one copied file and
   two generated keys).
2. The image uses the 1.108.x LTS line, pinned by version tag and digest.
3. The plan is approved as written.

## 8. ADRs written

- [docs/adr/0029-litellm-proxy-in-the-app-compose-profile.md](../adr/0029-litellm-proxy-in-the-app-compose-profile.md) (Proposed)
