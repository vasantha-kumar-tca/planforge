# Dependency evaluation: OpenTelemetry exporter and the Aspire dashboard image

Supports [ADR 0048](../adr/0048-traces-export-over-otlp-to-a-standalone-aspire-dashboard.md) and
the plan [day9-tracing-showcase.md](../plans/day9-tracing-showcase.md). Evaluated on 2026-12-08
with the `evaluate-dependency` checklist.

```
Package: OpenTelemetry.Extensions.Hosting 1.21.0   Verdict: ADOPT
Need / alternatives: registers a TracerProvider with the host's lifetime (AddOpenTelemetry()).
  The BCL has ActivitySource/ActivityListener but no exporter or batching; writing our own OTLP
  client is far more code than this feature is worth.
Licence: Apache-2.0.
Maintenance: OpenTelemetry .NET (CNCF); about 596 M downloads; releases roughly monthly
  (1.19.0 2026-09, 1.20.0 2026-10, 1.21.0 2026-11-11).
Compatibility: net10.0 asset; needs Microsoft.Extensions.Hosting.Abstractions >= 10.0.0 and
  OpenTelemetry >= 1.21.0. MAF already needs OpenTelemetry.Api >= 1.18.0
  (agent-framework-workflows.md), so 1.21.0 satisfies it.
Footprint: OpenTelemetry, OpenTelemetry.Api, OpenTelemetry.Api.ProviderBuilderExtensions.
Allowed in: ReqMapper.Api only.
Conditions: no prerelease (1.22.0-rc.1 exists; not used).

Package: OpenTelemetry.Exporter.OpenTelemetryProtocol 1.21.0   Verdict: ADOPT
Need / alternatives: sends spans over OTLP (gRPC by default) to the dashboard. The only other
  route into the Aspire dashboard is OTLP itself.
Licence: Apache-2.0.
Maintenance: same project and cadence; about 476 M downloads.
Compatibility: net10.0 asset; depends on OpenTelemetry >= 1.21.0 only.
Footprint: no further packages on net10.0 (gRPC is built in, no Grpc.Net.Client).
Allowed in: ReqMapper.Api only.
Conditions: version pinned with the Hosting package in Directory.Packages.props.

Image: mcr.microsoft.com/aspire/dashboard:17.0.0, pinned by tag and digest
Verdict: ADOPT WITH CONDITIONS
Need / alternatives: a local trace viewer for demos with no setup. Jaeger or Grafana Tempo need
  more containers or configuration; the blueprint names the Aspire dashboard.
Licence: MIT (Aspire).
Maintenance: Microsoft; stable repository mcr.microsoft.com/aspire/dashboard (the old
  dotnet/aspire-dashboard repository gets only Aspire 13 servicing). Tags on 2026-12-08:
  13.6.x and 17.0.0 (Aspire 17.0, released 2026-11-17).
Compatibility: speaks OTLP/gRPC (container port 18889) and OTLP/HTTP (18890); UI on 18888.
Footprint: one image; telemetry kept in memory with built-in limits, lost on restart.
Allowed in: compose.yaml only. Never referenced from src/ or tests/ projects.
```

## Conditions for the image

1. Pinned as `mcr.microsoft.com/aspire/dashboard:17.0.N@sha256:<digest>`; never `latest`. The
   builder writes version, digest and date in the `compose.yaml` comment. If 17.0 misbehaves
   with our spans, fall back to the newest 13.6 patch and say so in the plan.
2. `ASPIRE_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS=true` (no login token, A1) is acceptable only
   because every port is published on `127.0.0.1`. Spans and logs hold no document text or keys
   (ADR 0048, 0052), so anything readable there is diagnostic only.
3. `ASPIRE_DASHBOARD_TELEMETRY_OPTOUT=true`: the dashboard sends no product telemetry.

## Sources

- [OpenTelemetry.Exporter.OpenTelemetryProtocol on NuGet](https://www.nuget.org/packages/OpenTelemetry.Exporter.OpenTelemetryProtocol)
- [OpenTelemetry.Extensions.Hosting on NuGet](https://www.nuget.org/packages/OpenTelemetry.Extensions.Hosting)
- [Standalone Aspire dashboard](https://aspire.dev/dashboard/standalone/)
- [Dashboard configuration](https://learn.microsoft.com/en-us/dotnet/aspire/fundamentals/dashboard/configuration)
- [Aspire v17.0.1 release notes](https://newreleases.io/project/github/microsoft/aspire/release/v17.0.1)
