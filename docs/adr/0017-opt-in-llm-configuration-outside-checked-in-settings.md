# 0017. LLM configuration is opt-in and lives outside checked-in settings

- **Status**: Accepted; superseded in part by
  [ADR 0030](0030-named-model-profiles-and-checked-in-llm-settings.md) (non-secret LLM settings
  are now checked in, and "not configured" means no key is set; starting without a model stands)
- **Date**: 2026-11-27 (accepted by the user at Day 1 gate 1)
- **Extends**: [ADR 0010](0010-openai-compatible-endpoints-with-per-agent-models.md) (not
  superseded: its endpoint, key and validation rules stand unchanged)

## Context

ADR 0010 and [blueprint](../product/blueprint.md) FR-16 / NFR-7 say every configured LLM
endpoint has a required API key from user secrets or environment variables, and startup fails
when a key is missing. ADR 0010's example puts the non-secret parts (base URL, model,
capabilities, routes) in `appsettings.Development.json`.

Two facts make that example a problem. The user has no DeepSeek or Gemini key yet, and this
repository is a showcase that people clone without keys. If the endpoint entries are checked in,
every clone without keys fails at startup, so nobody can even see the Resource Pool, which needs
no model. Configuration layers can add or override keys but cannot remove an entry, so a
developer cannot switch a checked-in endpoint off from user secrets. Weakening the rule (an
endpoint without a key is skipped, or a placeholder key) is not an option: NFR-7 and ADR 0010
reject keyless endpoints, and a fake key is a fake production path.

ADR 0015 already sets the pattern for optional integrations: an empty `ExternalTools:Servers`
turns the feature off.

## Decision

- **Checked-in settings contain no LLM endpoints and no routes.** `appsettings*.json` keep only
  `Llm:Resilience` and `Llm:StartupProbe`, whose defaults are safe for everyone.
- **The whole `Llm:Endpoints`, `Llm:Default` and `Llm:Agents` configuration lives in user
  secrets** (or environment variables), not only the keys. A checked-in example,
  `docs/setup/llm-user-secrets.example.json` (no keys in it), is applied with one command
  documented in the README; each key is then set with `dotnet user-secrets set`.
- **All or nothing.** When `Llm:Endpoints`, `Llm:Default` and `Llm:Agents` are all empty, the
  LLM is *not configured*: the app starts, logs one warning naming the settings to set, registers
  no `IChatClient`, and the endpoint status reports `NotConfigured`. As soon as any of the three
  has content, every ADR 0010 rule applies in full: `Llm:Default` is required, every endpoint
  needs a base URL, a key and a model, and every route must name a known endpoint and agent.
- **Later features that need a model** (from Day 2) treat "not configured" as an expected
  failure of that feature (a `Result` mapped to ProblemDetails), never as a crash or a fake
  answer. The exact port is designed with the first such feature.

## Alternatives considered

- **Endpoints in `appsettings.Development.json`, keys in user secrets (ADR 0010's example)**:
  one place to read the shape, but a clone without keys cannot start, and there is no way to
  switch an endpoint off locally.
- **An `Enabled` flag per endpoint, or "an endpoint without a key is ignored"**: keeps the shape
  checked in, but a missing key no longer fails startup, which weakens AC 9 / NFR-7 and hides
  typos in the key's setting name.
- **A placeholder key in checked-in settings**: a fake production path that fails at the first
  call with a misleading 401.
- **An optional git-ignored `appsettings.Local.json` for the shape**: a second local file next
  to user secrets, so keys and shape live in two places.

## Consequences

- Positive: a fresh clone starts and the Resource Pool works without any key; a developer with
  one key configures one endpoint; validation stays as strict as ADR 0010 once anything is
  configured.
- Negative: the endpoint shape is not visible in `appsettings.json`; a newcomer reads it in the
  example file and the README instead. Changing the shared defaults means changing the example,
  and each developer re-applies it.
- Negative: from Day 2 every model-using feature must handle "not configured".
- Follow-up: the `configure-llm-provider` skill (§1 `Default` becomes optional under the
  all-or-nothing rule; §6 says where non-secret values live) must be aligned in the same change
  as the code.
- Enforcement: `LlmOptionsValidator` unit tests (empty is valid, partial is invalid, each rule
  names its setting); an integration test that the app starts with no `Llm` endpoints; code
  review that no `Llm:Endpoints` entry appears in `appsettings*.json`.
