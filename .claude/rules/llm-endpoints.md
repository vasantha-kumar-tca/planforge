---
paths:
  - "src/App/ReqMapper.Infrastructure/Ai/**"
  - "src/App/ReqMapper.Api/appsettings*.json"
  - "tests/ReqMapper.Infrastructure.Tests/Ai/**"
  - "docker/litellm/**"
  - "docs/setup/**"
---

# LLM access (ADRs 0003, 0010, 0030)

- Only through `Microsoft.Extensions.AI.IChatClient` (ADR 0003), registered in Infrastructure.
- The host knows only generic OpenAI-compatible endpoints (`Llm:Endpoints:<Name>`: `BaseUrl`,
  `ApiKey`) and named model profiles (`Llm:Models:<Profile>`: `Endpoint`, `ModelId`,
  `StructuredOutput`, `ToolCalling`).
- `Llm:Default` and `Llm:Agents:<Agent>` name a profile plus ordered `Fallbacks` profiles,
  exposed as a keyed `IChatClient` per agent name.
- Everything is checked in `appsettings.json` except the `ApiKey` (user secrets / `.env.llm`).
  No key = not configured (starts, warns).
- No class, enum or branch is named after a provider.
- Recipe and startup checks: the `configure-llm-provider` skill.
