# Plan: LLM model profiles and checked-in LLM configuration

Branch `refactor/llm-model-profiles`. Decision: [ADR 0030](../adr/0030-named-model-profiles-and-checked-in-llm-settings.md).

## 1. Goal

Set URL and key once per endpoint and describe each model once, as a named profile. Everything
except the API key is checked in, so a developer sets one secret. Capabilities of the two LiteLLM
aliases are **provisional** until the [provider spike](day4-spikes.md) measures them; each is one
line in `appsettings.json`.

- **AC1** Given the checked-in settings and only `Llm:Endpoints:LiteLlm:ApiKey` in user secrets,
  when the API starts on the host, then it calls `http://127.0.0.1:4000/v1`, the default chain is
  Fast → Reasoning, and `SolutionArchitect` gets its own keyed client with Reasoning → Fast.
- **AC2** Given `.env.llm` holding only `Llm__Endpoints__LiteLlm__ApiKey`, when the compose app
  starts, then the API calls `http://litellm:4000/v1`.
- **AC3** Given no key anywhere, when the API starts, then it starts, reports `NotConfigured`
  and logs one warning naming `Llm:Endpoints:LiteLlm:ApiKey` and the `dotnet user-secrets` command.
- **AC4** Given a profile whose `Endpoint` is unknown, when the API starts, then startup fails
  with `Llm:Models:<P>:Endpoint names '<x>', which is not in Llm:Endpoints (known: ...)`.
- **AC5** Given a default, agent or fallback naming an unknown profile, then startup fails
  naming that path and the known profiles.
- **AC6** Given a tool-calling agent (descriptor) whose chain has no `ToolCalling: true`
  profile, then startup fails naming the agent's route path.
- **AC7** Given two endpoints, a key for one, and a used profile on the other, then startup
  fails naming the missing `ApiKey` path and the command to set it.
- **AC8** Retries, fallback order, tool-calling skip, blank-content retry and structured-output
  adaptation behave as before, now per profile.
- **AC9** No `ApiKey` value in any checked-in file; the status route shows profile, endpoint and
  model; no type, enum or branch is named after a provider.

## 2. Design

- **ReqMapper.Infrastructure** (`Ai/`):
  - `LlmEndpointOptions`: `BaseUrl`, `ApiKey` only.
  - `LlmModelProfileOptions` (new): `Endpoint`, `ModelId`, `StructuredOutput`, `ToolCalling`.
  - `LlmRouteOptions`: `Model` (profile name), `Fallbacks` (`List<string>` of profile names).
    `LlmFallbackOptions` is deleted.
  - `LlmOptions`: adds `Models`; `IsConfigured` = any endpoint has a non-blank `ApiKey`;
    `HasShape` = any of Endpoints, Models, Default, Agents has content.
  - `LlmOptionsValidator`: shape rules whenever `HasShape`; key rule when `IsConfigured` (§4).
  - `LlmEndpointRegistry`: `BuildChain(route)` and `CreateProbeClient(profileName)` resolve
    profile → endpoint; one SDK client per entry, wrapped by `StructuredOutputChatClient` with
    the profile's mode.
  - `LlmChainEntry`: adds `ProfileName`. `FallbackChatClient` and `LlmLog` log and tag profile,
    endpoint and model. Retry and skip logic unchanged.
  - `LlmEndpointProbe` / `LlmEndpointProbeResults`: one result per used profile, keyed by profile.
  - `AddReqMapperLlm`: unchanged structure; registers clients only when `IsConfigured`.
  - `LlmUsage` (new, internal static): computes used profiles and used endpoints from Default
    and Agents. Shared by validator, probe and probe results, so "used" has one definition.
- **ReqMapper.Application**: `LlmEndpointProbeResult` and `LlmEndpointStatusItem` gain the
  profile name; reasons point at `Llm:Endpoints:<endpoint>:ApiKey` or `Llm:Models:<profile>:ModelId`.
- **ReqMapper.Api**: `appsettings.json` gets the LLM shape. No endpoint code change.
- **ReqMapper.Agents.\***: none (see D2). **src/web**: none (no consumer of the status route).
- **compose.yaml**: api `environment` adds the container base URL.

No new pattern or package. Profiles are a lookup table; `LlmUsage` exists because three
consumers need the same rule.

## 3. Contracts

Checked-in `appsettings.json` (`Llm` section; values marked * are provisional):

```json
"Llm": {
  "Endpoints": { "LiteLlm": { "BaseUrl": "http://127.0.0.1:4000/v1" } },
  "Models": {
    "Fast":      { "Endpoint": "LiteLlm", "ModelId": "planner-fast",      "StructuredOutput": "JsonObject", "ToolCalling": true },
    "Reasoning": { "Endpoint": "LiteLlm", "ModelId": "planner-reasoning", "StructuredOutput": "JsonObject", "ToolCalling": false }
  },
  "Default": { "Model": "Fast", "Fallbacks": [ "Reasoning" ] },
  "Agents": { "SolutionArchitect": { "Model": "Reasoning", "Fallbacks": [ "Fast" ] } },
  "Resilience": { "MaxRetriesPerEndpoint": 2, "AttemptTimeout": "00:02:00" },
  "StartupProbe": { "Timeout": "00:00:15" }
}
```

\* `StructuredOutput` of both, `ToolCalling` of both. `Reasoning.ToolCalling` is `false` until
measured (support is a deliberate claim, ADR 0010); see D3.

- `compose.yaml` api: `Llm__Endpoints__LiteLlm__BaseUrl: http://litellm:4000/v1`.
- The one secret: host `dotnet user-secrets set "Llm:Endpoints:LiteLlm:ApiKey" "<virtual key>" --project src/App/ReqMapper.Api`;
  compose `.env.llm`: `Llm__Endpoints__LiteLlm__ApiKey=<virtual key>`.
- `LlmEndpointProbeResult(string ProfileName, string EndpointName, string Model, ...)` (rest unchanged).
- `GET /api/integrations/llm-endpoints` → 200; item `{ profile, endpoint, model, status,
  failureKind, httpStatusCode, reason, checkedAt, durationMilliseconds }` (`name` becomes
  `profile` + `endpoint`).
- `docs/setup/llm-user-secrets.example.json` is deleted; `docs/setup/llm.env.example` keeps one line.

## 4. Flow

Startup, AC1:
1. Configuration merges `appsettings.json`, user secrets, environment.
2. Validator: shape rules pass; `IsConfigured` (LiteLlm has a key); `LlmUsage` says Fast and
   Reasoning are used, both on LiteLlm, which has a key → success.
3. `AddReqMapperLlm` registers the unkeyed client (Default) and a keyed one per `Llm:Agents` key.
4. The probe sends one request per used profile and caches the results.
5. `SolutionArchitect` resolves its keyed client: `FallbackChatClient` over [Reasoning, Fast].
   With tools in `ChatOptions`, Reasoning is skipped while its `ToolCalling` is `false`.

Failure, AC4: validation adds `Llm:Models:Reasoning:Endpoint names 'LiteLLM2', which is not in
Llm:Endpoints (known: LiteLlm).`; `ValidateOnStart` stops the host with all messages.

## 5. Tests

- **Infrastructure.Tests**: validator: one test per rule in ADR 0030, including no shape and no
  key (valid), shape without key (valid, not configured), key without `Default` (fails), an
  unused endpoint without key (valid), messages never contain a key. Binding: the checked-in
  `appsettings.json` binds (`Fallbacks` as strings) and validates with a test key. Registry:
  two profiles on one endpoint get their own model and structured-output mode. Fallback client:
  existing chain tests over profiles; skip of a non-tool profile. Probe: one request per used
  profile, none for unused ones; `LlmUsage` cases.
- **Application.Tests**: handler reasons name the endpoint key path and the profile's `ModelId`.
- **Api.IntegrationTests**: `ReqMapperApiFactory` sets `Llm:Endpoints:LiteLlm:ApiKey` to empty
  last, so a developer's environment variable never turns tests into real calls. `LlmTestHost`
  reuses the checked-in names and overrides only `BaseUrl` and `ApiKey`. Startup tests for
  AC3 to AC7; status route shape (AC9).
- **tests/Docker**: the smoke script checks the api reports `NotConfigured` without `.env.llm`.

## 6. Work breakdown

Steps 1 and 2 must build together (one commit); review them separately.

1. [backend-dev · add-use-case] Application: probe result and status item gain the profile;
   handler reasons; Application tests.
2. [ai-agent-engineer · configure-llm-provider] Infrastructure `Ai/`: options, `LlmUsage`,
   validator, registry, chain entry, logging, probe, registration; update Infrastructure tests
   and `LlmTestKit` so the build stays green.
3. [backend-dev · add-api-endpoint] `appsettings.json` `Llm` section (§3); `compose.yaml` base
   URL; `docs/setup/llm.env.example` reduced to the key; delete `llm-user-secrets.example.json`.
4. [test-engineer · write-backend-tests] the tests in §5 not done in 1 and 2, including the
   checked-in-config binding test, integration tests and the Docker smoke check.
5. [ai-agent-engineer · configure-llm-provider] README "Language model" and "LiteLLM proxy"
   sections: one secret, how to clear old secrets (`dotnet user-secrets clear`), provisional
   capabilities and where to change them.
6. [devex-engineer · author-agent-workflow] `.claude/rules/architecture.md` "LLM access" and the
   `configure-llm-provider` skill references (options, validation, config) to the new shape.
7. [solution-architect · write-adr] `docs/architecture.md` LLM configuration paragraph and
   blueprint FR-16 wording.
8. [docs-sync · update-adr-index] ADR index: add 0030, mark 0010 and 0017 superseded in part;
   [docs-sync · update-codebase-tour] replace the user-secrets example link with `appsettings.json`.

AC map: AC1, AC2 → 2, 3, 4; AC3 → 2, 4; AC4 to AC7 → 2, 4; AC8 → 2; AC9 → 1, 3, 4.

## 7. Risks and open questions

**Gate 1 (2026-12-01): plan approved.** User answers:
- **D1**: accepted as recommended. A missing key starts the app as `NotConfigured` with one
  warning; it fails startup only when another endpoint has a key.
- **D2**: no new structured-output startup rule; `AgentDescriptor` is unchanged.
- **D3**: only `SolutionArchitect` uses Reasoning (Reasoning → Fast) until the provider spike;
  every other agent takes the default chain Fast → Reasoning. `Reasoning.ToolCalling` stays
  `false` until measured.

The original questions, kept for the reasoning:

- **D1 (user)**: "not configured" now means "no key set" (ADR 0030). A missing key for a used
  endpoint fails startup only when some other key is set; with the single LiteLlm endpoint it
  yields `NotConfigured` plus a warning. The strict alternative breaks a fresh clone, the test
  host and the first compose start. Recommended: accept.
- **D2 (user)**: requirement "fail when an agent that requires structured output maps to a
  profile without it". `AgentDescriptor` has no such fact, and `StructuredOutput: None` is a
  supported mode (schema in the prompt, response still validated). Recommended: no new rule.
  Alternative: add `RequiresStructuredOutput` to the published `AgentDescriptor` and reject
  `None` anywhere in that agent's chain (no runtime skip exists), owned by ai-agent-engineer.
- **D3 (user)**: `Reasoning.ToolCalling` stays `false` until the spike, so `SolutionArchitect`
  tool calls go to Fast. Set it to `true` now if the upstream is known to support tools. Which
  agents besides `SolutionArchitect` should use Reasoning?
- Arrays merge by index across configuration layers: a shorter `Fallbacks` list in user secrets
  cannot remove a checked-in entry. Change chains in `appsettings.json`.
- Old-shape user secrets are ignored silently except through the first failing rule; the README
  step covers it.

## 8. ADRs written

- [0030](../adr/0030-named-model-profiles-and-checked-in-llm-settings.md) (Accepted 2026-12-01); marks
  [0010](../adr/0010-openai-compatible-endpoints-with-per-agent-models.md) and
  [0017](../adr/0017-opt-in-llm-configuration-outside-checked-in-settings.md) superseded in part.
