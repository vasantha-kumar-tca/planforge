# 0030. Named model profiles over shared endpoints, with every LLM setting checked in except the key

- **Status**: Accepted
- **Date**: 2026-12-01 (accepted at gate 1 the same day)
- **Supersedes in part**: [ADR 0010](0010-openai-compatible-endpoints-with-per-agent-models.md)
  (the shape of `Llm:Endpoints`, `Llm:Default` and `Llm:Agents`, and the startup probe per
  endpoint) and [ADR 0017](0017-opt-in-llm-configuration-outside-checked-in-settings.md) (where
  the non-secret settings live, and what "not configured" means). Still standing from 0010:
  `IChatClient` as the only way to a model, generic OpenAI-compatible endpoints with no
  provider-named code, structured output and tool calling as capabilities,
  `StructuredOutputChatClient`, `FallbackChatClient` with its retry and skip rules,
  `Llm:Resilience`, the keyed client per agent, and the cached probe result. Still standing from
  0017: the app starts without a model, and model features treat "not configured" as an expected
  failure.

## Context

Under ADR 0010 an endpoint entry holds the connection (`BaseUrl`, `ApiKey`) and the model with
its capabilities (`Model`, `StructuredOutput`, `ToolCalling`). The user now runs everything
through the LiteLLM proxy of ADR 0029, which offers two model aliases, `planner-fast` and
`planner-reasoning`, behind one URL and one virtual key. Capabilities belong to a model, not to
a URL, so today the two aliases need two endpoint entries that repeat the URL and the key, and
an agent route has to name an endpoint plus a model that overrides the endpoint's default.

ADR 0017 keeps all endpoint and route settings out of checked-in files, so that a fresh clone
without keys still starts. The price is that nobody can read the real configuration in the
repository, and each developer pastes an example into user secrets. The user decided that only
the API key is a secret; everything else is checked in.

Two forces pull against each other. A checked-in endpoint without a key must not break a fresh
clone, the test run or the first `docker compose --profile app up` (the LiteLLM virtual key can
only be created after the proxy runs). And a missing key must still be reported clearly, never
replaced by a keyless call or a placeholder (blueprint NFR-7).

## Decision

- **Endpoints are connections only**: `Llm:Endpoints:<Name>` has `BaseUrl` and `ApiKey`.
- **Model profiles carry the model**: `Llm:Models:<Profile>` has `Endpoint` (an endpoint name),
  `ModelId` (the name the endpoint knows, such as a LiteLLM alias), `StructuredOutput` (default
  `JsonSchema`) and `ToolCalling` (default `false`). Profile names describe a role (`Fast`,
  `Reasoning`), never a provider.
- **Routes name profiles**: `Llm:Default` and `Llm:Agents:<AgentName>` have `Model` (a profile
  name) and `Fallbacks`, an ordered list of profile names. A chain is a list of profiles; two
  profiles on one endpoint share its URL and key but get their own model and capabilities.
- **Where values live**: `appsettings.json` holds endpoints (without keys), profiles, routes,
  `Resilience` and `StartupProbe`. Its LiteLLM base URL is the host one,
  `http://127.0.0.1:4000/v1`. `compose.yaml` overrides only that URL for the API container
  (`Llm__Endpoints__LiteLlm__BaseUrl: http://litellm:4000/v1`), as it already does for the
  connection string. The key comes from user secrets on the host and from `.env.llm` in compose.
- **"Not configured" means "no key"**: the LLM is configured as soon as any endpoint has a
  non-blank `ApiKey`. Without any key the app starts, registers no `IChatClient`, reports
  `NotConfigured` and logs one warning that names each key to set and the command to set it.
- **Startup validation** (`ValidateOnStart`, every message names the setting path):
  - always, when the shape is present: a profile names an unknown endpoint; a default, agent or
    fallback names an unknown profile; `Llm:Default` is missing; an `Llm:Agents` key is not a
    known agent; a `BaseUrl` is not absolute http(s); a `ModelId` is blank; an agent whose
    `AgentDescriptor` requires tool calling has no `ToolCalling: true` profile in its chain;
  - once configured: every endpoint that a profile in any chain uses has a key.
- **Probe per used profile**: the startup probe sends one request per profile used by a chain,
  so it checks URL, key and model alias together. The status route lists profile, endpoint and
  model.

## Alternatives considered

- **Keep ADR 0010's shape and repeat URL and key per alias**: works today, but each new alias
  copies a secret and a URL, and the capabilities of one model are spread over endpoint and
  route overrides.
- **Models nested inside the endpoint** (`Llm:Endpoints:LiteLlm:Models:Fast`): no extra name to
  resolve, but a route must then name two levels (`LiteLlm/Fast`), and moving a role to another
  endpoint changes every route that uses it. Flat profiles keep routes unchanged.
- **Keep `Model` as the field name inside a profile, as first sketched**: the word would mean a
  profile name in routes and a provider model name in profiles. `ModelId` matches
  `ChatOptions.ModelId` in Microsoft.Extensions.AI and removes the ambiguity.
- **Fallbacks as objects** (`[{ "Model": "Fast" }]`): room for per-entry settings nobody needs;
  plain names are shorter in JSON and in environment variables (`...__Fallbacks__0=Fast`).
- **A missing key always fails startup**: strict, but a fresh clone, the test host and the first
  compose start (before a virtual key exists) would all fail. An `Enabled` switch would add a
  second setting to every setup and still fail in the same places when switched on in
  checked-in files.

## Consequences

- Positive: the real LLM configuration is readable in `appsettings.json`; a developer sets one
  secret; adding an alias is one profile entry; a capability changes in one line; the probe
  catches a wrong alias, not only a wrong URL or key.
- Negative: a key set under a mistyped path leaves the LLM "not configured" instead of failing;
  the startup warning and `GET /api/integrations/llm-endpoints` make that visible. Existing user
  secrets in the old shape stop working: the old keys are ignored and validation fails at the
  first missing new setting, so the README tells developers to clear them. The status response
  gains fields, so its consumers change.
- Capability values for `planner-fast` and `planner-reasoning` are provisional until the
  provider spike measures them; they change in `appsettings.json` only.
- Enforcement: `LlmOptionsValidator` unit tests per rule; a test that binds and validates the
  checked-in `appsettings.json`; integration tests for start without a key and each startup
  failure; review that no `ApiKey` appears in `appsettings*.json`, `compose.yaml` or `docs/`
  examples, and that no type, enum or branch is named after a provider.
