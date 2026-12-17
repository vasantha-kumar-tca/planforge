# Architecture Decision Records

Why the codebase is the way it is. New ADRs: use the `write-adr` skill and
[0000-template.md](0000-template.md).

| # | Decision | Status |
|---|---|---|
| 0001 | [Clean Architecture for the application](0001-clean-architecture.md) | Superseded in part by 0038 |
| 0002 | [Agents as a reusable, host-independent library](0002-reusable-agents-library.md) | Accepted |
| 0003 | [LLM access through Microsoft.Extensions.AI IChatClient](0003-llm-access-through-ichatclient.md) | Superseded in part by 0010 |
| 0004 | [Testing stack](0004-testing-stack.md) | Accepted |
| 0005 | [Minimal APIs with explicit use cases, no mediator](0005-minimal-apis-and-explicit-use-cases.md) | Superseded in part by 0038 |
| 0006 | [Strict build, central package versions, and SDK choice](0006-strict-build-and-sdk.md) | Accepted |
| 0007 | [Claude Code workspace: rules, subagents, skills and hooks](0007-claude-code-workspace.md) | Superseded in part by 0022, 0025 (hooks) and 0041 (team, skills) |
| 0008 | [Agent board as a workspace-neutral developer tool](0008-workspace-neutral-agent-board.md) | Accepted |
| 0009 | [A UX designer agent designs screens before they are built](0009-ux-designer-role.md) | Superseded in part by 0041 (ux-designer agent) |
| 0010 | [OpenAI-compatible endpoints, with a model chosen per agent](0010-openai-compatible-endpoints-with-per-agent-models.md) (supersedes 0003 in part) | Accepted; superseded in part by 0030 |
| 0011 | [Large-document ingestion pipeline](0011-large-document-ingestion-pipeline.md) | Accepted; superseded in part by 0014 (port shape) and 0019 (job state store) |
| 0012 | [Single user in v1, with an ownership seam for many users later](0012-single-user-v1-with-ownership-seam.md) | Accepted |
| 0013 | [Free-text skills matched through user-confirmed alias groups](0013-confirmed-skill-aliases-for-matching.md) | Accepted |
| 0014 | [A deterministic planning workflow, where C# assigns and the LLM explains](0014-deterministic-planning-workflow-with-csharp-allocation.md) (supersedes 0011 in part, extends 0002) | Accepted; superseded in part by 0043 |
| 0015 | [External MCP tools, supplied by the host through a port](0015-external-mcp-tools-through-a-host-port.md) (extends 0002, 0010) | Accepted |
| 0016 | [A knowledge base of reference projects, for precedents only](0016-knowledge-base-of-reference-projects.md) (extends 0010, 0011, 0012) | Proposed (deferred past v1) |
| 0017 | [LLM configuration is opt-in and lives outside checked-in settings](0017-opt-in-llm-configuration-outside-checked-in-settings.md) (extends 0010) | Accepted; superseded in part by 0030 |
| 0018 | [Attribute selectors for components that enhance a native element](0018-attribute-selectors-for-components-on-native-elements.md) | Accepted |
| 0019 | [PostgreSQL on localhost for the app database, with a shared local test server](0019-postgresql-on-localhost-for-the-app-database.md) (supersedes 0011 in part) | Accepted |
| 0020 | [EF Core migration files are treated as generated code](0020-ef-core-migrations-are-generated-code.md) (extends 0006) | Accepted |
| 0021 | [The Api may use the Domain's Result types, and nothing else from the Domain](0021-api-may-use-the-domain-result-types.md) (extends 0001, 0005) | Accepted |
| 0022 | [A token-budget workflow for the Claude agent team](0022-token-budget-workflow-for-the-agent-team.md) (supersedes 0007 in part) | Accepted; superseded in part by 0025 (hooks) and 0041 (parts 4, 6) |
| 0023 | [Application calls on-demand library facades inside the request](0023-application-calls-on-demand-library-facades.md) (extends 0002, 0013, 0014, 0017) | Accepted |
| 0024 | [Changes to confirmed alias groups are serialised per owner](0024-serialise-confirmed-alias-group-changes-per-owner.md) (extends 0013, 0019) | Accepted |
| 0025 | [Agents report their own checks; no workflow gate hooks](0025-agents-report-their-own-checks-instead-of-gate-hooks.md) (supersedes 0022 and 0007 in part) | Accepted; superseded in part by 0041 (role names) |
| 0026 | [Ingestion job state lives on the document row, with one cross-owner recovery query](0026-ingestion-job-state-on-the-document-row.md) (extends 0011, 0012, 0019) | Accepted |
| 0027 | [Run the whole app from Docker Compose for demos, behind a same-origin nginx proxy](0027-run-the-whole-app-from-docker-compose-for-demos.md) (extends 0017, 0019) | Accepted |
| 0028 | [Self-hosted web fonts come from Fontsource npm packages](0028-self-hosted-web-fonts-from-fontsource-packages.md) (extends 0027) | Accepted |
| 0029 | [A pinned LiteLLM proxy in the app compose profile, with its own database and role](0029-litellm-proxy-in-the-app-compose-profile.md) (extends 0010, 0019, 0027) | Accepted |
| 0030 | [Named model profiles over shared endpoints, with every LLM setting checked in except the key](0030-named-model-profiles-and-checked-in-llm-settings.md) (supersedes 0010 and 0017 in part) | Accepted |
| 0031 | [Use the XHR HTTP backend for upload progress](0031-xhr-http-backend-for-upload-progress.md) | Accepted |
| 0032 | [Evidence cites the section where the verified quote starts](0032-evidence-cites-the-section-where-the-quote-starts.md) (extends 0011, 0014) | Accepted |
| 0033 | [Adapting third-party agent skills](0033-adapting-third-party-agent-skills.md) (extends 0007, 0009, 0022) | Accepted |
| 0034 | [The ux-designer screenshots its own previews with playwright-core and installed Edge](0034-preview-screenshots-for-the-ux-designer.md) (extends 0009, 0022) | Accepted |
| 0035 | [Project sections are child routes of a frame page, and every view has one scroll root](0035-project-sections-as-child-routes-with-one-scroll-root.md) (extends 0018) | Accepted |
| 0036 | [Built screens are checked by a layout audit in a real browser](0036-layout-audit-of-built-screens-in-a-real-browser.md) (extends 0004, 0034) | Accepted |
| 0037 | [Decorated Angular classes may have an empty body](0037-decorated-angular-classes-may-be-empty.md) (extends 0006) | Accepted |
| 0038 | [An Application.Contracts project, and Application grouped by category, then feature](0038-application-contracts-project-and-category-feature-layout.md) (supersedes 0001 and 0005 in part) | Accepted |
| 0039 | [The Resource Matcher reviews each plan version on demand, outside the planning workflow](0039-resource-matcher-reviews-each-plan-version-on-demand.md) (extends 0014, 0023) | Accepted |
| 0040 | [The plan hierarchy is checked in C#, with story owners and roll-ups derived from the allocation](0040-plan-hierarchy-checked-in-csharp-with-derived-owners-and-rollups.md) (extends 0014) | Accepted |
| 0041 | [A lean agent team that loads skills on demand](0041-lean-agent-team-and-on-demand-skills.md) (supersedes 0007, 0009, 0022 and 0025 in part) | Accepted |
| 0042 | [Gap and risk findings are computed on read; the Gap & Risk Reviewer is a facade](0042-gap-risk-findings-on-read-and-reviewer-facade.md) (extends 0014, 0039) | Accepted |
| 0043 | [A linear plan version history, where restore saves a frozen copy and no replan workflow exists](0043-linear-plan-version-history-with-restore-as-a-frozen-copy.md) (supersedes 0014 in part, extends 0039, 0042) | Accepted |
| 0044 | [What-If changes: parsed by a facade, resolved, checked and applied in C# from a stateless change set](0044-what-if-changes-parsed-by-a-facade-checked-and-applied-in-csharp.md) (extends 0023, 0043) | Accepted |
| 0045 | [Themed dropdowns are built on Angular Aria and the CDK overlay](0045-themed-dropdowns-on-angular-aria-and-cdk-overlay.md) | Accepted |
| 0046 | [External tools open one MCP session per agent step and report unavailable sources](0046-external-tools-open-one-mcp-session-per-agent-step.md) (supersedes 0015 in part) | Accepted |
| 0047 | [External tool calls stream live, and their usage is stored with the blueprint and risk review](0047-external-tool-calls-stream-live-and-usage-is-stored-with-results.md) (extends 0015, 0046) | Accepted |
| 0048 | [Traces export over OTLP to a standalone Aspire dashboard](0048-traces-export-over-otlp-to-a-standalone-aspire-dashboard.md) (extends 0003, 0010, 0015) | Accepted; amended in part by 0052 |
| 0049 | [Sample PDFs are generated from checked-in sources](0049-sample-pdfs-are-generated-from-checked-in-sources.md) | Accepted |
| 0050 | [The layout audit judges a multi-line row per line, and skips rows nobody can see](0050-layout-audit-judges-a-multi-line-row-per-line.md) (extends 0036) | Accepted |
| 0051 | [Deck rendering with Open XML in the Presentation add-on](0051-deck-rendering-with-openxml-in-the-presentation-add-on.md) (extends 0002, 0011, 0014) | Accepted |
| 0052 | [Information logs export over OTLP and agent-tagged LLM spans](0052-information-logs-export-over-otlp-and-agent-tagged-llm-spans.md) (amends 0048 in part) | Accepted |
| 0053 | [Intake scope check as the first planning workflow stage](0053-intake-scope-check-as-first-workflow-stage.md) (extends 0010, 0014) | Accepted |
| 0054 | [Swap suggestions from an on-demand agent with a client-held conversation](0054-swap-suggestions-from-an-on-demand-agent-with-a-client-held-conversation.md) (extends 0013, 0023, 0052, 0053) | Accepted |
| 0055 | [Blueprint discussion through an advisor agent whose changes become swaps](0055-blueprint-discussion-through-an-advisor-agent-whose-changes-become-swaps.md) (extends 0014, 0023, 0052, 0053, 0054) | Accepted |
| 0056 | [Deck slide types, native charts and a measured text fit](0056-deck-slide-types-native-charts-and-measured-text-fit.md) (extends 0051) | Proposed |
| 0057 | [Closest-fit proficiency in the allocator](0057-closest-fit-proficiency-in-the-allocator.md) (extends 0014) | Accepted |
| 0058 | [Years of experience as an allocator tie-break](0058-years-of-experience-as-an-allocator-tie-break.md) (extends 0057) | Accepted |
| 0059 | [Planning pool scope in the agents library: a member selection and a blueprint strategy](0059-planning-pool-scope-in-the-agents-library.md) (extends 0014) | Accepted |
| 0060 | [Teams and a run scope snapshot](0060-teams-and-a-run-scope-snapshot.md) (extends 0059) | Accepted |
| 0061 | [Bounded connections for parallel database tests](0061-bounded-connections-for-parallel-database-tests.md) (extends 0019) | Accepted |
| 0062 | [Project steps unlock from run state behind a route guard](0062-project-steps-unlock-from-run-state-behind-a-route-guard.md) (extends 0035) | Proposed |
| 0063 | [Owner-checked document file endpoint and Word preview blocks](0063-owner-checked-document-file-endpoint-and-word-preview-blocks.md) (extends 0011, 0012, 0026) | Accepted |
| 0064 | [PDF preview renders with pdf.js (pdfjs-dist)](0064-pdf-preview-with-pdfjs.md) (extends 0063) | Accepted |
| 0065 | [Rename the product to PlanForge](0065-rename-the-product-to-planforge.md) (extends 0019, 0020, 0027) | Accepted |
| 0066 | [Intake check also judges one product and conflicts between documents](0066-intake-check-judges-one-product-and-cross-document-conflicts.md) (extends 0053) | Accepted |
| 0067 | [Hand-built C4 container diagram with a banded layout](0067-hand-built-c4-container-diagram-with-banded-layout.md) (extends 0014, 0040; revisions 2-3: C4 shapes, numbered steps, grid A* routing, delivery band) | Superseded in part by 0069 |
| 0068 | [Scaled external call budget and configured citation limits](0068-scaled-external-call-budget-and-configured-citation-limits.md) (extends 0015, 0047) | Proposed |
| 0069 | [ELK layered layout and cloud reference style for the C4 container diagram](0069-elk-layered-layout-for-the-c4-container-diagram.md) (supersedes in part 0067; revision 5: tier partitions, vendored logos) | Accepted |
| 0070 | [Sequence flows in the blueprint, verified in C#](0070-sequence-flows-in-the-blueprint-verified-in-csharp.md) (extends 0014, 0067; replaces item B) | Accepted |
