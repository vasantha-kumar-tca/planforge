# 0006. Strict build, central package versions, and SDK choice

- **Status**: Accepted
- **Date**: 2026-11-26

## Context

Standards should be checked by tools, not only by people or prompts. The development machine
has the .NET SDK 11 and the .NET 10 runtime; the product targets .NET 10 (LTS).

## Decision

- `Directory.Build.props`: `net10.0`, nullable enabled, `TreatWarningsAsErrors`,
  `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild`. Style and naming live in
  `.editorconfig`; rule changes happen there, never with `#pragma` in code.
- `src/Agents/Directory.Build.props` makes the agents packages packable and requires XML docs
  on their public API.
- **Central Package Management** (`Directory.Packages.props`): every NuGet version is declared
  once. `Microsoft.*` runtime packages stay on the 10.0.x line.
- `global.json` pins **SDK 11.0.100** (rolling forward to the latest feature band), which
  builds the `net10.0` target, and selects the Microsoft Testing Platform.
- Frontend: TypeScript `strict`, Angular `strictTemplates`, type-aware `typescript-eslint`
  strict rules, Prettier.

## Alternatives considered

- **Warnings as warnings**: they accumulate and get ignored.
- **Pinning SDK 10**: not installed on the development machine; SDK 11 builds `net10.0`.
  Install SDK 10 and change `global.json` if a build server requires it.

## Consequences

- Positive: style and many design rules are enforced on every build; one place to update
  versions.
- Negative: an analyzer rule that does not fit must be consciously changed in `.editorconfig`.
- Enforcement: the build itself; the Stop hook runs it after every change.
