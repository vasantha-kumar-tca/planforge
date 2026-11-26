---
name: configure-llm-provider
description: AI-agent-engineer recipe for configuring the LLM provider in ReqMapper.Infrastructure - IChatClient for GitHub Models, Ollama or Azure AI Foundry chosen by validated options, keys from user secrets, chat-client middleware (logging, OpenTelemetry), and a startup check. Provider choice never leaks into the agents library.
context: fork
agent: ai-agent-engineer
---

# Configure the LLM provider

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Location: `src/App/ReqMapper.Infrastructure/Ai/`. Decision record: ADR 0003.

## 1. Options

```csharp
public sealed class LlmOptions
{
    public const string SectionName = "Llm";
    public required LlmProvider Provider { get; init; }   // GitHubModels | Ollama | AzureAIFoundry
    public required Uri Endpoint { get; init; }
    public required string ModelId { get; init; }
    public string? ApiKey { get; init; }                  // from user secrets / env, never appsettings
}
```

Bind with `AddOptions<LlmOptions>().BindConfiguration(...).ValidateDataAnnotations()` or a
validator, plus `.ValidateOnStart()`. Validation: an API key is required for GitHub Models and
Foundry, not for Ollama.

## 2. Client factory

`ChatClientFactory` (or one small `IChatClientProvider` per provider, chosen by a switch on the
enum in one place) creates the `IChatClient`:

- **GitHub Models**: OpenAI-compatible endpoint with a GitHub token.
- **Ollama**: local endpoint (default `http://localhost:11434`), no key.
- **Azure AI Foundry**: Foundry endpoint with key or `DefaultAzureCredential`.

Check the current `Microsoft.Extensions.AI.*` / provider package docs for exact types, then run
`evaluate-dependency` via the architect if a new package is needed. Pin versions centrally.

## 3. Pipeline

Register with `services.AddChatClient(factory).UseLogging().UseOpenTelemetry()` (plus
`UseFunctionInvocation()` if MAF does not already handle tools for the agent type in use).

## 4. Configuration

- `appsettings.json`: provider, endpoint and model defaults (no secrets).
- Secrets: `dotnet user-secrets set "Llm:ApiKey" "<token>" --project src/App/ReqMapper.Api`
  (the user runs this; never write keys to files).
- Document the setup in the root README "Run it" section.

## 5. Tests

`tests/ReqMapper.Infrastructure.Tests/Ai/`: options validation per provider, the factory picks
the right client type, no network calls.
