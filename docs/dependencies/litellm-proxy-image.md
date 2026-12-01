# Dependency evaluation: LiteLLM proxy container image

Supports [ADR 0029](../adr/0029-litellm-proxy-in-the-app-compose-profile.md) and the plan
[litellm-proxy.md](../plans/litellm-proxy.md). I evaluated it on 2026-11-30 with the
`evaluate-dependency` checklist. LiteLLM is not a NuGet or npm package: it is a third-party
runtime component (a Python server in a container image) that runs next to the app. No project
references it, and the app talks to it only over the OpenAI-compatible HTTP protocol
([ADR 0010](../adr/0010-openai-compatible-endpoints-with-per-agent-models.md)).

```
Package: ghcr.io/berriai/litellm, newest 1.108.x LTS patch at least 7 days old, pinned by tag and digest
Verdict: ADOPT WITH CONDITIONS
Need / alternatives: one local gateway for all model providers: provider keys entered once in an
  admin UI and stored encrypted, virtual keys for the app, per-key spend tracking, and one base
  URL for every provider. ADR 0010 already lets the app call providers directly, so LiteLLM is
  an option the user chose, not a requirement. Writing our own gateway is far more code than
  this feature is worth; the realistic alternative is "no proxy" (status quo).
Licence: MIT for everything except the litellm/enterprise/ folder, which has its own commercial
  licence (https://github.com/BerriAI/litellm/blob/main/LICENSE). The image contains that folder,
  but its features (SSO, audit logs and more) only switch on with a paid licence key. We use
  only open-source features: the admin UI with master-key login, models and keys stored in the
  database, virtual keys.
Maintenance: very active. About 64 k GitHub stars, releases several times a week, a weekly
  stable release and, since November 2026, an LTS pilot whose first line is 1.108
  (https://docs.litellm.ai/blog/release-cadence-and-lts-pilot). Latest on 2026-11-30: v1.111.1
  stable (2026-11-29), 1.108.21 LTS (2026-11-28) (https://github.com/BerriAI/litellm/releases).
  Security record in 2026 is poor and is the main condition below:
  - March: PyPI releases 1.82.7 and 1.82.8 were backdoored through a compromised CI scanner
    (CVE-2026-33634; https://docs.litellm.ai/blog/security-update-march-2026).
  - October 21: PyPI 1.107.0 and the Docker tags v1.107.0, latest, main-latest and main-stable
    on GHCR and Docker Hub carried credential-stealing code for about two hours
    (https://securitylabs.datadoghq.com/articles/litellm-compromised-pypi-docker/).
  - Several critical server CVEs, among them a pre-auth SQL injection that could read stored
    provider keys (CVE-2026-42208, fixed in 1.83.7) and auth bypass and privilege escalation
    fixed in 1.83.14 (https://labs.cloudsecurityalliance.org/research/csa-research-note-litellm-ai-gateway-critical-vuln-chain-202/).
Compatibility: speaks OpenAI Chat Completions on /v1, which the OpenAI .NET SDK already uses
  (ADR 0010). Needs PostgreSQL for stored models and keys; our postgres:18 server is used. The
  image runs its own Prisma migrations at start.
Footprint: one image, a Python runtime with many libraries; on the order of 1 GB or more on disk
  and a few hundred MB of memory when idle (the builder records the measured size). No change
  to any .NET or npm dependency.
Allowed in: compose.yaml only, under the app profile. Never referenced from src/ or tests/
  projects; the app reaches it only through a configured Llm:Endpoints entry.
Conditions: see below.
```

## Conditions

1. **Image source**: `ghcr.io/berriai/litellm`, the publisher's own registry on GitHub, where
   images are cosign-signed. Not Docker Hub mirrors by other users, not the deprecated
   `litellm-database` or `main-stable` images, and not the `docker.litellm.ai` vanity host (one
   more name to trust for the same image).
2. **Pinned by tag and digest**: `ghcr.io/berriai/litellm:v1.108.N@sha256:<digest>`. The tag is
   for humans; the digest is what Docker pulls. Mutable tags (`latest`, `lts`, `main-stable`)
   are never used: in October 2026 exactly those tags pointed at a malicious image.
3. **Which version**: the newest patch of the LTS line (1.108.x today) that is at least seven
   days old, has no open GitHub security advisory, and is at or above every fixed version above.
   If the LTS pilot ends, the newest stable release that meets the same rules. A younger release
   is allowed only when it fixes an advisory that affects us.
4. **Verify before pinning**: the builder runs the keyless cosign check that LiteLLM documents
   for its GHCR images (https://docs.litellm.ai/docs/proxy/docker_image_security) against the
   digest, and writes the version, digest and check date in the `compose.yaml` comment next to
   the image line. An upgrade repeats the check and goes through review like a code change.
5. **Admin UI security posture**:
   - The port is published on `127.0.0.1` only. The UI and the API are never reachable from the
     network. This also limits the pre-auth CVEs above to processes on the same machine.
   - Authentication is always on. LiteLLM accepts every request when no master key is set, so a
     setup step refuses to start the proxy without a master key and a salt key
     ([ADR 0029](../adr/0029-litellm-proxy-in-the-app-compose-profile.md)).
   - UI login is the default `admin` user with the master key as password. We set no separate
     `UI_USERNAME` or `UI_PASSWORD`: one secret fewer. The app uses a virtual key, never the
     master key.
   - Provider keys are stored encrypted with `LITELLM_SALT_KEY`. LiteLLM connects as its own
     PostgreSQL role that owns only the `litellm` database, so even a SQL injection in LiteLLM
     cannot read ReqMapper's tables.
   - Container hardening as in LiteLLM's own compose example: read-only root file system,
     `tmpfs` for `/tmp` and the cache, all Linux capabilities dropped, `no-new-privileges`.
6. **Secrets stay out of git**: the keys live in the git-ignored `.env.litellm`; the committed
   example has empty values.

## Rejected

- **Mutable tags** (`latest`, `lts`, `main-stable`): convenient, but not reproducible, and the
  October 2026 compromise was delivered through them.
- **Building our own image from the PyPI package**: we would install the same code that was
  backdoored twice in 2026, without the publisher's image signature, and own a Python build.
- **LiteLLM with a `config.yaml` file and no database**: no UI-managed models or virtual keys,
  which the user wants (user decision 1 in the plan).
