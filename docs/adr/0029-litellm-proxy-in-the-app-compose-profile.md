# 0029. A pinned LiteLLM proxy in the app compose profile, with its own database and role

- **Status**: Accepted
- **Date**: 2026-11-30
- **Extends**: [ADR 0027](0027-run-the-whole-app-from-docker-compose-for-demos.md) (the app
  profile gains two services), [ADR 0019](0019-postgresql-on-localhost-for-the-app-database.md)
  (the shared PostgreSQL server gains one database and one role),
  [ADR 0010](0010-openai-compatible-endpoints-with-per-agent-models.md) (LiteLLM is one more
  OpenAI-compatible endpoint; no app code changes)

## Context

ADR 0010 lets the app call any OpenAI-compatible endpoint, and names a
[LiteLLM proxy](https://docs.litellm.ai/docs/simple_proxy) as one option. The user wants that
proxy in `compose.yaml`, so provider keys are entered once in LiteLLM's admin UI and the app uses a
virtual key. Forces:

- The user decided that LiteLLM stores models, provider keys and virtual keys in its own
  `litellm` database on the existing `postgres` service, that it runs only with the `app`
  profile, and that its two secrets (`LITELLM_MASTER_KEY`, `LITELLM_SALT_KEY`) come from a
  git-ignored `.env.litellm`.
- The proxy must never run without authentication. LiteLLM itself accepts every request when no
  master key is set, so compose must stop with a clear message instead.
- PostgreSQL's init scripts run only on an empty volume. Developers already have a volume with
  `planforge` and `planforge_demo`, so an init script would never create `litellm` for them.
- `docker compose up -d --wait` without a profile must keep starting only PostgreSQL (ADR 0019).
- LiteLLM had two supply-chain compromises and several critical CVEs in 2026, one of them a
  pre-auth SQL injection that read stored keys
  ([evaluation](../dependencies/litellm-proxy-image.md)).
- Changing the salt key later makes every stored provider key unreadable.

## Decision

- **Two services under `profiles: [app]`**:
  - `litellm-setup`: a one-shot container on the `postgres:18` image we already use. It runs the
    checked-in script `docker/litellm/setup.sh`. It receives both keys but only validates them,
    by format and minimum length: the master key must start with `sk-` and have at least 32
    characters after it, and the salt key must have at least 32 characters. It rejects missing
    keys, the documentation example key (`sk-1234`) and keys that are too short, with a message
    that names the setting and the file to copy. It never stores, uses or prints the keys. Otherwise it connects as `planforge` and, idempotently,
    creates the role `litellm` (or resets its password), creates the database `litellm` owned by
    that role, and revokes `PUBLIC` access to it. It never touches any other database.
  - `litellm`: `ghcr.io/berriai/litellm`, pinned by version tag and digest. It starts only after
    `litellm-setup` completed successfully (`service_completed_successfully`). It connects as
    `litellm` to the `litellm` database, with `STORE_MODEL_IN_DB=True`, and runs its own
    migrations. The container runs as the unprivileged user `65534:65534` (the image defaults to
    root), with a read-only root file system, size-capped `tmpfs` for `/tmp` and the cache
    (`/app/.cache`, 64 MB), no capabilities and `no-new-privileges`. Docker probes `GET /health/liveliness` with the
    image's own `python3`. The port is published on `127.0.0.1:${PLANFORGE_LITELLM_PORT:-4000}`
    only.
- **Secrets**: both services read `${PLANFORGE_LITELLM_ENV_FILE:-.env.litellm}` with
  `required: false`, so the setup script reports a missing file as a missing key. The variable
  lets the smoke test use a throwaway file. The committed example is
  `docs/setup/litellm.env.example`. The `litellm` role's password follows ADR 0019: a dev-only
  default (`PLANFORGE_LITELLM_POSTGRES_PASSWORD`, default `litellm-dev-only`), because the server
  is loopback-only and provider keys are encrypted with the salt key anyway.
- **The containerised API** waits for `litellm` to be healthy, so its one-time endpoint probe
  (ADR 0010) sees a running proxy. Its LiteLLM endpoint is `http://litellm:4000/v1`. `dotnet run`
  on the host uses `http://127.0.0.1:4000/v1` after
  `docker compose --profile app up -d --wait litellm`, which starts only PostgreSQL, the setup
  step and the proxy.

## Alternatives considered

- **A script in `/docker-entrypoint-initdb.d`**: the usual pattern, but it never runs on an
  existing volume, which every developer already has.
- **Let LiteLLM create its own database** (Prisma can create a missing database): LiteLLM would
  need the `planforge` superuser, so a LiteLLM bug could read or drop PlanForge's data. It also
  cannot check the keys before the proxy starts.
- **`${LITELLM_MASTER_KEY:?message}` interpolation in compose**: the clearest error, but compose
  interpolates only from the shell or the root `.env`, not from `.env.litellm`, so the user's
  file decision rules it out.
- **`env_file` with `required: true`**: it catches a missing file but not an empty key, and
  whether compose checks `env_file` for services outside the active profiles depends on the
  compose version. That could break plain `docker compose up` for everyone without the file.
- **A wrapper entrypoint on the LiteLLM image**: it depends on the image's internal entrypoint
  and shell, which change between releases.
- **Mutable tags such as `latest`**: rejected in the dependency evaluation; the October 2026
  compromise was delivered through them.

## Consequences

- Positive: provider keys live in one place, encrypted; the app gets a least-privilege virtual
  key; LiteLLM cannot read PlanForge's tables; the setup works on new and existing volumes alike.
- Negative: `docker compose --profile app up` now requires a filled-in `.env.litellm`, so the
  "one command with only Docker Desktop" demo of ADR 0027 needs one more file. The image is large,
  and upgrades are manual (verify signature, pin new digest). `docker compose down -v` deletes
  LiteLLM's models and keys too. `--no-deps` on `litellm` skips the key check; that is a
  deliberate act and the README warns against it.
- The salt key must never change once keys are stored in the `litellm` database: LiteLLM
  encrypts provider keys with it, and a new salt key cannot decrypt them. The example file and
  the README say so, and say how to recover: delete the `litellm` database and enter the keys
  again.
- Ownership: no product agent owned compose before. `backend-dev` now owns `compose.yaml`,
  `docker/**`, the backend Dockerfiles and `docs/setup/*.env.example`; `test-engineer` owns
  `tests/Docker/**`, including the compose smoke script.
- Enforcement: the Docker smoke script (`tests/Docker/Invoke-DockerSmokeTest.ps1`) checks the
  service lists, the missing-key failure, the database and role, untouched app data, 401 without
  a key, the UI, and persistence across `down` and `up`. Review checks the digest pin, the
  loopback binding and that no secret is committed.
