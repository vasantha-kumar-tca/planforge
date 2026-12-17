# Codebase tour

Read in this order. Each entry is one place worth opening, with why.

## 1. The big picture

- [README](../README.md): what the product does and how to run it.
- [Product blueprint](product/blueprint.md): the workflow, modules and roadmap.
- [Architecture](architecture.md): projects, dependency rules, the agent workflow.
- [End-to-end flow](flow/end-to-end.md): one user journey from project to deck, step by step, plus a catalogue of every endpoint.

## 2. How the backend starts

- [Program.cs](../src/App/PlanForge.Api/Program.cs): the composition root. Each layer adds itself
  with one `Add<Layer>()` call.
- [EndpointRouteBuilderExtensions.cs](../src/App/PlanForge.Api/EndpointRouteBuilderExtensions.cs):
  every HTTP endpoint group is registered here, explicitly.
- [Infrastructure DependencyInjection.cs](../src/App/PlanForge.Infrastructure/DependencyInjection.cs):
  where the agents library is plugged into this app.

### Running it in Docker

- [compose.yaml](../compose.yaml): starts PostgreSQL and the trace dashboard by default; the `app` profile adds the API and web containers.
- [API Dockerfile](../src/App/PlanForge.Api/Dockerfile): builds the API image that the `app` profile runs.
- [Web Dockerfile](../src/web/Dockerfile): builds the Angular app and serves it from an nginx image.
- [nginx template](../src/web/nginx/default.conf.template): the web server settings the web container starts with.
- [LiteLLM setup script](../docker/litellm/setup.sh): the one-shot job that checks the LiteLLM keys and creates its database role before the proxy starts.
- [README LiteLLM section](../README.md#litellm-proxy): how to fill in the LiteLLM settings and point the app at the proxy.
- [Docker smoke test](../tests/Docker/Invoke-DockerSmokeTest.ps1): starts the demo stack and checks it answers; run it after changing a Dockerfile, the template or `compose.yaml`.
- Trace dashboard: plain `docker compose up -d --wait` also starts the Aspire dashboard at http://127.0.0.1:18888; the API sends it spans and Information logs over OTLP (see [Tracing a planning run](architecture.md#tracing-a-planning-run)).
- Decisions: [ADR 0048](adr/0048-traces-export-over-otlp-to-a-standalone-aspire-dashboard.md) explains the dashboard and the OTLP export, [ADR 0052](adr/0052-information-logs-export-over-otlp-and-agent-tagged-llm-spans.md) adds logs and agent-tagged LLM spans; [ADR 0027](adr/0027-run-the-whole-app-from-docker-compose-for-demos.md) explains why the whole app can run from compose; [ADR 0029](adr/0029-litellm-proxy-in-the-app-compose-profile.md) explains the LiteLLM proxy in the `app` profile.

### The LLM provider

- [LlmServiceCollectionExtensions.cs](../src/App/PlanForge.Infrastructure/Ai/LlmServiceCollectionExtensions.cs): `AddPlanForgeLlm()`, which registers one keyed `IChatClient` per agent from `Llm:` config.
- [LlmChatClientFactory.cs](../src/App/PlanForge.Infrastructure/Ai/LlmChatClientFactory.cs): builds each agent's client chain from generic OpenAI-compatible endpoints.
- [LlmEndpointRegistry.cs](../src/App/PlanForge.Infrastructure/Ai/LlmEndpointRegistry.cs): the named endpoints and the model each one offers.
- [FallbackChatClient.cs](../src/App/PlanForge.Infrastructure/Ai/Middleware/FallbackChatClient.cs): tries the next endpoint in an agent's chain when one fails (FR-16).
- [StructuredOutputChatClient.cs](../src/App/PlanForge.Infrastructure/Ai/Middleware/StructuredOutputChatClient.cs): adapts each agent's structured-output request to what the endpoint supports.
- [LlmEndpointProbe.cs](../src/App/PlanForge.Infrastructure/Ai/LlmEndpointProbe.cs) and [LlmEndpointHealthCheck.cs](../src/App/PlanForge.Infrastructure/Ai/LlmEndpointHealthCheck.cs): the startup probe of each endpoint and its health check.
- [LlmOptions.cs](../src/App/PlanForge.Infrastructure/Ai/Options/LlmOptions.cs) and [LlmOptionsValidator.cs](../src/App/PlanForge.Infrastructure/Ai/Options/LlmOptionsValidator.cs): the typed `Llm:` settings and the checks that fail startup on bad values.
- [LlmModelProfileOptions.cs](../src/App/PlanForge.Infrastructure/Ai/Options/LlmModelProfileOptions.cs): the named model profiles (such as Fast and Reasoning) that each agent's chain refers to (ADR 0030).
- [appsettings.json](../src/App/PlanForge.Api/appsettings.json): the checked-in `Llm` section, with endpoints, profiles and chains; only the `ApiKey` is secret, set in user secrets or `.env.llm`.
- [LlmRegistrationTests.cs](../tests/PlanForge.Infrastructure.Tests/Ai/LlmRegistrationTests.cs): the tests that show how the per-agent clients are wired.
- Decisions: [ADR 0010](adr/0010-openai-compatible-endpoints-with-per-agent-models.md), [ADR 0017](adr/0017-opt-in-llm-configuration-outside-checked-in-settings.md) and [ADR 0030](adr/0030-named-model-profiles-and-checked-in-llm-settings.md).

## 3. The reusable agents library

- [Agentic architecture plan](plans/agentic-architecture.md): where to start for the agent workflow.
- [PlanForge.Agents README](../src/Agents/PlanForge.Agents/README.md): how any host registers it.
- [ServiceCollectionExtensions.cs](../src/Agents/PlanForge.Agents/ServiceCollectionExtensions.cs):
  `AddPlanForgeAgents()`.
- [IPlanningWorkflow.cs](../src/Agents/PlanForge.Agents.Abstractions/Planning/IPlanningWorkflow.cs): the planning contract the host calls to start, resume and retry a run.
- [IRequirementsDocumentSource.cs](../src/Agents/PlanForge.Agents.Abstractions/Planning/IRequirementsDocumentSource.cs): the port that pages a project's requirements chunks into the workflow.
- [IPlanningCheckpointStore.cs](../src/Agents/PlanForge.Agents.Abstractions/Planning/IPlanningCheckpointStore.cs): the port that saves and loads workflow checkpoints.
- [PlanningWorkflowFacade.cs](../src/Agents/PlanForge.Agents/Workflow/PlanningWorkflowFacade.cs): implements the planning contract and maps workflow events to `PlanningUpdate`.
- [PlanningWorkflowFactory.cs](../src/Agents/PlanForge.Agents/Workflow/PlanningWorkflowFactory.cs): builds the fixed graph of executors that one planning run follows.
- [IntakeVerdictPolicy.cs](../src/Agents/PlanForge.Agents/Agents/IntakeChecker/IntakeVerdictPolicy.cs): the C# decision behind the intake check: not buildable, different products, conflicting documents, or proceed, in that order; `IntakeCheckExecutor` runs it as the first workflow stage ([ADR 0053](adr/0053-intake-scope-check-as-first-workflow-stage.md), [ADR 0066](adr/0066-intake-check-judges-one-product-and-cross-document-conflicts.md)).
- [IntakeFindingValidator.cs](../src/Agents/PlanForge.Agents/Agents/IntakeChecker/IntakeFindingValidator.cs): checks the model's products and cross-document conflicts against the numbered sample; [IntakeClarificationComposer.cs](../src/Agents/PlanForge.Agents/Agents/IntakeChecker/IntakeClarificationComposer.cs) then writes the summary and questions from fixed templates that name the files.
- [ClarificationPanel](../src/web/src/app/features/projects/components/clarification-panel/clarification-panel.component.ts): shows the summary and questions of a run that ended in `NeedsClarification`, on the Requirements step.
- [RequirementsAnalystStep.cs](../src/Agents/PlanForge.Agents/Agents/RequirementsAnalyst/RequirementsAnalystStep.cs): the one agent step that reads a batch of requirements chunks.
- [RequirementsAnalyst prompt](../src/Agents/PlanForge.Agents/Prompts/RequirementsAnalyst.md): the instructions the analyst follows when it reads a batch.
- [QuoteVerifier.cs](../src/Agents/PlanForge.Agents/Analysis/QuoteVerifier.cs): checks in C# that each quote the model returned appears in the source text.
- [EvidenceReducer.cs](../src/Agents/PlanForge.Agents/Analysis/EvidenceReducer.cs): merges verified findings from all batches into one `RequirementsDigest`.
- [SolutionArchitectStep.cs](../src/Agents/PlanForge.Agents/Agents/SolutionArchitect/SolutionArchitectStep.cs): the agent step that proposes the technology blueprint for the user to review.
- [SolutionArchitect prompt](../src/Agents/PlanForge.Agents/Prompts/SolutionArchitect.md): the instructions the architect follows when it proposes the blueprint.
- [Blueprint checks](../src/Agents/PlanForge.Agents/Blueprint/): the C# code that verifies each proposed technology and applies the user's decision.
- [SystemContextVerifier.cs](../src/Agents/PlanForge.Agents/Blueprint/SystemContextVerifier.cs): keeps only the people, external systems and arrows of the architecture diagram that C# can verify; it drops the rest and never fails the run (ADR 0067).
- [Tools](../src/Agents/PlanForge.Agents/Tools/): the in-process functions the agents may call, such as listing pool skills and counting skill holders.
- [TaskDecomposerStep.cs](../src/Agents/PlanForge.Agents/Agents/TaskDecomposer/TaskDecomposerStep.cs): the Task Decomposer agent step that breaks the approved blueprint into technical tasks.
- [TaskDecomposer prompt](../src/Agents/PlanForge.Agents/Prompts/TaskDecomposer.md): the instructions the decomposer follows when it proposes tasks.
- [PlanHierarchyVerifier.cs](../src/Agents/PlanForge.Agents/Tasks/PlanHierarchyVerifier.cs): checks the proposed epic, story and task hierarchy in C# (ADR 0040).
- [ValidatePlanHierarchyTool.cs](../src/Agents/PlanForge.Agents/Tools/ValidatePlanHierarchyTool.cs) and [ListSkillVocabularyTool.cs](../src/Agents/PlanForge.Agents/Tools/ListSkillVocabularyTool.cs): the tools the decomposer calls to check its plan hierarchy and to see the allowed skills.
- [PlanAllocator.cs](../src/Agents/PlanForge.Agents/Allocation/PlanAllocator.cs): the deterministic allocator behind `IPlanAllocator`; C# makes every assignment and no model is called.
- [StoryOwnerSelector.cs](../src/Agents/PlanForge.Agents/Allocation/StoryOwnerSelector.cs): picks each story's owner in C# after the tasks are allocated (ADR 0040).
- [CapacityAllocator.cs](../src/Agents/PlanForge.Agents/Allocation/CapacityAllocator.cs): the allocation rule that assigns each task within the members' available hours.
- [IPlanAllocator.cs](../src/Agents/PlanForge.Agents.Abstractions/Allocation/IPlanAllocator.cs): the allocator contract the host calls on demand.
- [ResourceMatcherStep.cs](../src/Agents/PlanForge.Agents/Agents/ResourceMatcher/ResourceMatcherStep.cs): the Resource Matcher agent step that explains a plan version's allocation and proposes pin suggestions.
- [ResourceMatcher prompt](../src/Agents/PlanForge.Agents/Prompts/ResourceMatcher.md): the instructions the matcher follows; it never does arithmetic.
- [CheckAllocationAdjustmentTool.cs](../src/Agents/PlanForge.Agents/Tools/CheckAllocationAdjustmentTool.cs): the tool the matcher calls to ask C# whether a pin would fit before it suggests one.
- [AllocationSuggestionChecker.cs](../src/Agents/PlanForge.Agents/Allocation/AllocationSuggestionChecker.cs): re-runs each suggested pin through the allocator and records it as accepted, or rejected with a reason (ADR 0039).
- [AllocationCommentaryVerifier.cs](../src/Agents/PlanForge.Agents/Allocation/AllocationCommentaryVerifier.cs): checks in C# that the matcher's commentary names only tasks and members that exist in the plan.
- [TaskIdNormaliser.cs](../src/Agents/PlanForge.Agents/Allocation/TaskIdNormaliser.cs): maps the task ids the model writes onto the plan's own ids before they are checked.
- [AllocationReviewer.cs](../src/Agents/PlanForge.Agents/Allocation/AllocationReviewer.cs): the facade behind `IAllocationReviewer`; it runs the matcher, then the checks, and returns the reviewed result.
- [IAllocationReviewer.cs](../src/Agents/PlanForge.Agents.Abstractions/Allocation/IAllocationReviewer.cs): the on-demand review contract the host calls for one plan version; it is outside the planning workflow (ADR 0039).
- [PlanRiskAnalyzer.cs](../src/Agents/PlanForge.Agents/Risk/PlanRiskAnalyzer.cs): finds a plan's unassignable tasks, overloaded people, bus-factor skills and bottleneck tasks; pure C#, run on every read (ADR 0042).
- [GapRiskReviewerStep.cs](../src/Agents/PlanForge.Agents/Agents/GapRiskReviewer/GapRiskReviewerStep.cs) and its [prompt](../src/Agents/PlanForge.Agents/Prompts/GapRiskReviewer.md): the Gap & Risk Reviewer explains each finding and picks Hire or Upskill; it never finds a risk itself.
- [RiskReviewVerifier.cs](../src/Agents/PlanForge.Agents/Risk/RiskReviewVerifier.cs): drops explanations and recommendations C# cannot verify.
- [RiskReviewer.cs](../src/Agents/PlanForge.Agents/Risk/RiskReviewer.cs): the facade behind `IRiskReviewer`; with no findings it makes no model call.
- [IRiskReviewer.cs](../src/Agents/PlanForge.Agents.Abstractions/Risk/IRiskReviewer.cs): the on-demand risk review contract, also used by the planning run's `ReviewingRisks` stage.
- [AllocationPolicy.cs](../src/Agents/PlanForge.Agents.Abstractions/Planning/AllocationPolicy.cs): the capacity ceiling, minimum split and maximum task hours that the host configures.
- [ExternalToolGuard.cs](../src/Agents/PlanForge.Agents/ExternalTools/ExternalToolGuard.cs): wraps every external tool before an agent sees it; it checks URL arguments, counts calls and caps sizes (ADR 0015).
- [ExternalCallBudget.cs](../src/Agents/PlanForge.Agents/ExternalTools/ExternalCallBudget.cs): scales the Solution Architect's call budget with the number of capabilities the documents state (at most 12), up to a configured ceiling (ADR 0068).
- [ExternalReferenceVerifier.cs](../src/Agents/PlanForge.Agents/ExternalTools/ExternalReferenceVerifier.cs): keeps only the cited pages that a tool returned in the same step.
- [IExternalToolSource.cs](../src/Agents/PlanForge.Agents.Abstractions/ExternalTools/IExternalToolSource.cs): the port a host implements to offer external tools; without one the library uses `NoExternalToolSource`.
- [McpExternalToolSource.cs](../src/App/PlanForge.Infrastructure/Agents/ExternalTools/McpExternalToolSource.cs): the host adapter that opens the MCP sessions for one agent step and hands over the tools on each agent's allow-list.
- [McpServerCatalog.cs](../src/App/PlanForge.Infrastructure/Agents/ExternalTools/McpServerCatalog.cs) and [ExternalToolsOptionsValidator.cs](../src/App/PlanForge.Infrastructure/Agents/ExternalTools/ExternalToolsOptionsValidator.cs): connect to a server within its timeout, and the startup checks of the `ExternalTools:` settings.
- [ExternalCallReporter.cs](../src/Agents/PlanForge.Agents/ExternalTools/ExternalCallReporter.cs) and [IExternalToolCallSink.cs](../src/Agents/PlanForge.Agents.Abstractions/Streaming/IExternalToolCallSink.cs): the guard reports each external call (tool, short search phrase, outcome, never the result text) to this optional sink; [ExternalToolUsageBuilder.cs](../src/Agents/PlanForge.Agents/ExternalTools/ExternalToolUsageBuilder.cs) sums the step's ledger into the usage stored with the blueprint and risk review (ADR 0047).
- [ExternalToolsProbeResults.cs](../src/App/PlanForge.Infrastructure/Agents/ExternalTools/ExternalToolsProbeResults.cs) and [GetExternalToolsStatusHandler.cs](../src/App/PlanForge.Application/Services/Integrations/GetExternalToolsStatusHandler.cs): the startup probe's result and the use case behind `GET /api/integrations/external-tools`, which the Settings page shows.
- [PlanningRunStream.cs](../src/Agents/PlanForge.Agents/Workflow/PlanningRunStream.cs): the stream of progress updates that one planning run produces.
- [DeckGenerator.cs](../src/Agents/PlanForge.Agents.Presentation/DeckGenerator.cs): the facade behind `IDeckGenerator`; it plans the slides in C#, asks the narrative agent for wording, falls back to fixed text, then renders the .pptx (ADR 0051).
- [DeckPlanner.cs](../src/Agents/PlanForge.Agents.Presentation/Planning/DeckPlanner.cs): decides in C# which slides a plan needs and which figures go on them, so the slide count follows the content.
- [PptxDeckRenderer.cs](../src/Agents/PlanForge.Agents.Presentation/Rendering/PptxDeckRenderer.cs) and [DeckTheme.cs](../src/Agents/PlanForge.Agents.Presentation/Rendering/DeckTheme.cs): draw the planned slides with Open XML in an in-code theme.
- [Fitting/](../src/Agents/PlanForge.Agents.Presentation/Fitting/TextMeasure.cs): the deterministic text-fitting rule (character widths, word wrap, font steps, table column widths and row heights) that keeps every slide text inside its box; no autofit (ADR 0056).
- [ChartXml.cs](../src/Agents/PlanForge.Agents.Presentation/Rendering/ChartXml.cs): the editable native bar charts with their embedded workbook, so "Edit Data" works in PowerPoint.
- [PresentationAgent.cs](../src/Agents/PlanForge.Agents.Presentation/Narrative/PresentationAgent.cs), [DeckNarrativeVerifier.cs](../src/Agents/PlanForge.Agents.Presentation/Narrative/DeckNarrativeVerifier.cs) and its [skill](../src/Agents/PlanForge.Agents.Presentation/Skills/PlanDeck/SKILL.md): the LLM writes only the narrative; C# rejects text with a number that is not in the request.

## 4. Projects and document ingestion

A project holds requirements documents. Each upload or pasted text becomes a document whose row
is also its ingestion job (ADR 0026). Read the domain first, then the use cases, then the worker.

- [PlanForge.Application.Contracts](../src/App/PlanForge.Application.Contracts/): the ports Infrastructure implements, the inbound handler interfaces it calls, and the records that cross the boundary; open it before the use cases (ADR 0038).
- [Project.cs](../src/App/PlanForge.Domain/Projects/Project.cs): the project aggregate and the rules for its name and details.
- [ProjectLimits.cs](../src/App/PlanForge.Domain/Projects/ProjectLimits.cs): the bounds a project's values must stay within.
- [RequirementsDocument.cs](../src/App/PlanForge.Domain/Documents/RequirementsDocument.cs): the status machine that a document moves through from Queued to Ready or Failed.
- [DocumentChunk.cs](../src/App/PlanForge.Domain/Documents/DocumentChunk.cs): one chunk of text, with the source location it came from.
- [ChunkSection.cs](../src/App/PlanForge.Domain/Documents/ChunkSection.cs): the section heading a chunk belongs to; planning evidence cites it.
- [UploadRequirementsDocumentHandler.cs](../src/App/PlanForge.Application/Services/Documents/UploadRequirementsDocumentHandler.cs): stores the file first, then saves the row as Queued and schedules the job.
- [ProcessRequirementsDocumentHandler.cs](../src/App/PlanForge.Application/Services/Documents/ProcessRequirementsDocumentHandler.cs): the use case that checks, extracts and chunks one document.
- [DocumentContentInspector.cs](../src/App/PlanForge.Application/Helpers/Documents/DocumentContentInspector.cs): the Checking stage; it reads the file's first bytes and rejects old Office (OLE) files before any parser runs.
- [OfficePackageInspector.cs](../src/App/PlanForge.Application/Helpers/Documents/OfficePackageInspector.cs): counts ZIP entries and part sizes against the limits, then tells Word, PowerPoint and other ZIP files apart by content type.
- [MarkdownExtractor.cs](../src/App/PlanForge.Infrastructure/Documents/MarkdownExtractor.cs) and [PlainTextExtractor.cs](../src/App/PlanForge.Infrastructure/Documents/PlainTextExtractor.cs): read the text of the formats accepted in Day 3a.
- [PdfTextExtractor.cs](../src/App/PlanForge.Infrastructure/Documents/PdfTextExtractor.cs): reads a PDF page by page with PdfPig and fails encrypted or scanned PDFs with a reason.
- [WordDocumentExtractor.cs](../src/App/PlanForge.Infrastructure/Documents/WordDocumentExtractor.cs): reads a .docx paragraph by paragraph, with heading levels from its styles.
- [PowerPointExtractor.cs](../src/App/PlanForge.Infrastructure/Documents/PowerPointExtractor.cs): reads a .pptx slide by slide, with each slide title as a heading.
- [BoundedElementWriter.cs](../src/App/PlanForge.Infrastructure/Documents/BoundedElementWriter.cs): caps the size of one Word paragraph or PowerPoint shape, so one huge element cannot exhaust memory.
- [Document test fixtures](../tests/PlanForge.Testing.Documents/): builders for PDF, Word and PowerPoint files, shared by the Infrastructure and Api tests.
- [ChannelIngestionJobScheduler.cs](../src/App/PlanForge.Infrastructure/Documents/ChannelIngestionJobScheduler.cs): the in-memory queue that wakes the worker; losing it loses no data.
- [IngestionWorker.cs](../src/App/PlanForge.Infrastructure/Documents/IngestionWorker.cs): runs one job at a time as the document's owner.
- [IngestionRecoveryService.cs](../src/App/PlanForge.Infrastructure/Documents/IngestionRecoveryService.cs): at startup, re-queues unfinished documents and deletes orphan files.
- [IngestionRecoveryQueries.cs](../src/App/PlanForge.Infrastructure/Documents/IngestionRecoveryQueries.cs): the one query that ignores the owner filter, used only by recovery.
- [DocumentEndpoints.cs](../src/App/PlanForge.Api/Endpoints/Documents/DocumentEndpoints.cs): the upload, delete and progress stream routes for documents.
- [ProjectEndpoints.cs](../src/App/PlanForge.Api/Endpoints/Projects/ProjectEndpoints.cs): the project routes.
- [projects.routes.ts](../src/web/src/app/features/projects/projects.routes.ts): the Angular routes for the projects pages.
- [ProjectsPage](../src/web/src/app/features/projects/pages/projects-page/projects-page.component.ts): the list of projects.
- [ProjectFramePage](../src/web/src/app/features/projects/pages/project-frame-page/project-frame-page.component.ts): one project's frame, whose sections are child routes (ADR 0035).
- [project-steps.ts](../src/web/src/app/features/projects/project-steps.ts): the pure rules for the three project steps (Requirements, Blueprint, Plan): which are done, open or locked, from the latest run and whether a plan exists (ADR 0062).
- [project-step.guard.ts](../src/web/src/app/features/projects/project-step.guard.ts): the `canActivate` guard that sends a typed address of a locked step to the current step.
- [StepNav](../src/web/src/app/shared/ui/step-nav/step-nav.ts): the numbered step navigation, with a check for done steps and a lock and reason for locked ones.
- [DocumentLiveProgressStore](../src/web/src/app/features/projects/data-access/document-live-progress.store.ts): the signal store that applies progress events to the document list.
- [GetDocumentPreviewHandler.cs](../src/App/PlanForge.Application/Services/Documents/GetDocumentPreviewHandler.cs) and [OpenDocumentFileHandler.cs](../src/App/PlanForge.Application/Services/Documents/OpenDocumentFileHandler.cs): the preview use cases; both check that the document belongs to the project, and a missing file is a clear 404 (ADR 0063).
- [OpenXmlWordPreviewReader.cs](../src/App/PlanForge.Infrastructure/Documents/OpenXmlWordPreviewReader.cs): turns a .docx into headings, paragraphs, list items and tables, bounded by [DocumentPreviewOptions.cs](../src/App/PlanForge.Infrastructure/Documents/DocumentPreviewOptions.cs).
- [AttachmentHeaders.cs](../src/App/PlanForge.Api/Http/AttachmentHeaders.cs): the headers every served file gets (nosniff, attachment, CSP sandbox, no-store, same-origin), so a file never runs as a page.
- [DocumentPreviewStore](../src/web/src/app/features/projects/data-access/document-preview.store.ts): the signal store behind the preview dialog; [DocumentPreviewDialogComponent](../src/web/src/app/features/projects/components/document-preview-dialog/document-preview-dialog.component.ts) draws its state, and [PdfPagesComponent](../src/web/src/app/features/projects/components/pdf-pages/pdf-pages.component.ts) draws PDF pages through the lazy-loaded [PdfEngine](../src/web/src/app/features/projects/data-access/pdf-engine.ts) (ADR 0064).
- [ViewDocumentsMenuComponent](../src/web/src/app/features/projects/pages/view-documents-menu/view-documents-menu.component.ts): the Blueprint step's "View documents" menu; it opens the same preview dialog without leaving the blueprint.
- Decisions and plans: [ADR 0011](adr/0011-large-document-ingestion-pipeline.md), [ADR 0012](adr/0012-single-user-v1-with-ownership-seam.md), [ADR 0026](adr/0026-ingestion-job-state-on-the-document-row.md), [ADR 0063](adr/0063-owner-checked-document-file-endpoint-and-word-preview-blocks.md), [ADR 0064](adr/0064-pdf-preview-with-pdfjs.md) and the [projects ingestion plan](plans/projects-ingestion.md) with its [UX spec](ux/projects.md).

## 5. Planning runs

A planning run reads a project's documents with the Requirements Analyst and stores the cited
evidence. Read the domain first, then the use cases, then the worker and the endpoints.

- [PlanningRun.cs](../src/App/PlanForge.Domain/Planning/PlanningRun.cs): the run aggregate, with its status and stage.
- [PlanningScope.cs](../src/App/PlanForge.Domain/Planning/PlanningScope.cs): the pool scope a run is planned for (entire pool, picked teams or best technology), stored as a snapshot on the run (ADR 0060).
- [PlanningScopeResolver.cs](../src/App/PlanForge.Application/Helpers/Planning/PlanningScopeResolver.cs): turns the start request into that snapshot and rejects teams without members.
- [PlanningPoolScope.cs](../src/Agents/PlanForge.Agents.Abstractions/Matching/PlanningPoolScope.cs): the library-side scope: the member ids to read and the blueprint strategy (ADR 0059).
- [StartPlanningRunHandler.cs](../src/App/PlanForge.Application/Services/Planning/StartPlanningRunHandler.cs): creates the run and queues its planning job.
- [RunPlanningJobHandler.cs](../src/App/PlanForge.Application/Services/Planning/RunPlanningJobHandler.cs): runs the planning workflow for one queued job.
- [RecoverInterruptedPlanningRunHandler.cs](../src/App/PlanForge.Application/Services/Planning/RecoverInterruptedPlanningRunHandler.cs): resumes a run that a restart interrupted.
- [FailPlanningRunHandler.cs](../src/App/PlanForge.Application/Services/Planning/FailPlanningRunHandler.cs): marks a run as failed, with the reason.
- [GetPlanningRunHandler.cs](../src/App/PlanForge.Application/Services/Planning/GetPlanningRunHandler.cs): returns a run and its status for the owner.
- [GetPlanningRunEvidenceHandler.cs](../src/App/PlanForge.Application/Services/Planning/GetPlanningRunEvidenceHandler.cs): returns the evidence a run cited, with its sections.
- [DecideBlueprintHandler.cs](../src/App/PlanForge.Application/Services/Planning/DecideBlueprintHandler.cs): validates the user's approval or override of the blueprint and queues the resume job.
- [RetryPlanningRunHandler.cs](../src/App/PlanForge.Application/Services/Planning/RetryPlanningRunHandler.cs): queues a retry for a failed run.
- [GetLatestPlanningRunHandler.cs](../src/App/PlanForge.Application/Services/Planning/GetLatestPlanningRunHandler.cs): returns the owner's latest run for a project.
- [GetPlanningRunBlueprintHandler.cs](../src/App/PlanForge.Application/Services/Planning/GetPlanningRunBlueprintHandler.cs): returns the blueprint a run is waiting on or has produced.
- [ArchitectureViewBuilder.cs](../src/App/PlanForge.Application/Helpers/Planning/ArchitectureViewBuilder.cs): turns the stored blueprint into the diagram nodes and arrows the Blueprint tab draws; an older blueprint gets containers only. [ArrowStepNumberer.cs](../src/App/PlanForge.Application/Helpers/Planning/ArrowStepNumberer.cs) numbers the arrows in flow order. [DeliveryLayerClassifier.cs](../src/App/PlanForge.Application/Helpers/Planning/DeliveryLayerClassifier.cs) decides which choices are tooling, drawn outside the boundary without arrows.
- [WatchPlanningRunHandler.cs](../src/App/PlanForge.Application/Services/Planning/WatchPlanningRunHandler.cs): streams one run's live progress to the API.
- [ProgressHub.cs](../src/App/PlanForge.Infrastructure/Progress/ProgressHub.cs): the generic hub that sends progress events to subscribers; planning and document ingestion both use it.
- [EfRequirementsDocumentSource.cs](../src/App/PlanForge.Infrastructure/Agents/EfRequirementsDocumentSource.cs): the adapter that pages a project's chunks into the workflow.
- [EfResourcePoolSource.cs](../src/App/PlanForge.Infrastructure/Agents/EfResourcePoolSource.cs): the adapter that gives the workflow the owner's resource pool.
- [EfSkillAliasSource.cs](../src/App/PlanForge.Infrastructure/Agents/EfSkillAliasSource.cs): the adapter that gives the workflow the owner's confirmed skill alias groups.
- [EfPlanningCheckpointStore.cs](../src/App/PlanForge.Infrastructure/Agents/EfPlanningCheckpointStore.cs): the adapter that saves workflow checkpoints to PostgreSQL.
- [ChannelPlanningJobScheduler.cs](../src/App/PlanForge.Infrastructure/Planning/ChannelPlanningJobScheduler.cs): the in-memory queue that wakes the planning worker.
- [PlanningJobWorker.cs](../src/App/PlanForge.Infrastructure/Planning/PlanningJobWorker.cs): runs one planning job at a time as the run's owner.
- [PlanningRecoveryService.cs](../src/App/PlanForge.Infrastructure/Planning/PlanningRecoveryService.cs): at startup, re-queues the planning runs that were interrupted.
- [PlanningRecoveryQueries.cs](../src/App/PlanForge.Infrastructure/Planning/PlanningRecoveryQueries.cs): the one query that finds interrupted runs across owners, used only by recovery.
- [Team.cs](../src/App/PlanForge.Domain/ResourcePool/Team.cs): a named group of pool members; a member is in zero or one team.
- [TeamEndpoints.cs](../src/App/PlanForge.Api/Endpoints/ResourcePool/TeamEndpoints.cs): the routes that list, create, rename and delete teams and set a team's members.
- [PlanningRunEndpoints.cs](../src/App/PlanForge.Api/Endpoints/Planning/PlanningRunEndpoints.cs): the routes that start a run, read a run, its evidence and its blueprint, decide the blueprint, retry a run and watch it live.
- [PlanningRunPanel](../src/web/src/app/features/projects/components/planning-run-panel/planning-run-panel.component.ts): shows a run's status and live progress.
- [run-warnings component](../src/web/src/app/features/projects/components/run-warnings/run-warnings.component.ts) and [source-links component](../src/web/src/app/features/projects/components/source-links/source-links.component.ts): the warnings under the run heading, and the cited documentation links shown in choice details and risk explanations.
- [external-call-lines component](../src/web/src/app/features/projects/components/external-call-lines/external-call-lines.component.ts): the live "External calls" lines under an agent's draft, fed by the `external-call` stream event and never saved.
- [external-tools-summary component](../src/web/src/app/features/projects/components/external-tools-summary/external-tools-summary.component.ts) and [external-source-badge component](../src/web/src/app/shared/ui/external-source-badge/external-source-badge.ts): the stored "References" usage (collapsible) above the blueprint and risk findings, and the badge beside cited pages.
- [SettingsPage](../src/web/src/app/features/settings/pages/settings-page/settings-page.component.ts): the Settings page with the LLM endpoints card and the external tools card ([store](../src/web/src/app/features/settings/data-access/settings.store.ts)).
- [BlueprintTabPage](../src/web/src/app/features/projects/pages/blueprint-tab-page/blueprint-tab-page.component.ts): where the user approves or overrides the proposed technology blueprint.
- [architecture-diagram component](../src/web/src/app/features/projects/components/architecture-diagram/architecture-diagram.component.ts): the cloud-reference-style diagram above the choices table: logo tiles in three tier boxes, people left, external systems right, numbered arrows. [layout-architecture.ts](../src/web/src/app/features/projects/components/architecture-diagram/layout-architecture.ts) loads ELK as a lazy chunk and places everything ([to-elk-graph.ts](../src/web/src/app/features/projects/components/architecture-diagram/to-elk-graph.ts) builds the graph, [to-scene.ts](../src/web/src/app/features/projects/components/architecture-diagram/to-scene.ts) turns the result into rectangles and orthogonal lines); the component only draws the scene. Clicking a tile highlights its row (ADR 0069, [plan](plans/architecture-diagram.md), [UX spec](ux/architecture-diagram.md)).
- [architecture-flow-list component](../src/web/src/app/features/projects/components/architecture-flow-list/architecture-flow-list.component.ts): the numbered "n. From → To: label" steps under the diagram, with the people and external systems behind a toggle; it is the text alternative of the drawing.
- [architecture-tooling component](../src/web/src/app/features/projects/components/architecture-tooling/architecture-tooling.component.ts): the collapsible "Delivery tooling (n)" list of tooling choices, grouped Source and CI/CD, Testing, Hosting and operations, Security, Other tooling; below the diagram, or beside it at wide widths.
- [tech-logos.ts](../src/web/src/app/features/projects/components/tech-logo/tech-logos.ts) and [tech-logo.ts](../src/web/src/app/features/projects/components/tech-logo/tech-logo.ts): the vendored logo table (simple-icons and Azure icons, each with source, version and licence) and `logoFor`, which finds a logo from the technology text (exact, alias, longest whole word) and falls back to a generic icon of the container kind or tooling group ([diagram-icons.ts](../src/web/src/app/features/projects/components/tech-logo/diagram-icons.ts)). To add a logo, add one entry with its licence.
- [PlanVersion.cs](../src/App/PlanForge.Domain/Planning/PlanVersion.cs): one numbered plan version; each estimate edit, pin change, applied suggestion or restore creates the next one.
- [EstimateChange.cs](../src/App/PlanForge.Domain/Planning/EstimateChange.cs): the change from one task estimate to another that a version records.
- [ChangeTaskEstimateHandler.cs](../src/App/PlanForge.Application/Services/Plans/ChangeTaskEstimateHandler.cs): validates an estimate edit, recomputes the allocation with `IPlanAllocator` and saves the next version.
- [PlanFilterRequestValidator.cs](../src/App/PlanForge.Application/Services/Plans/PlanFilterRequestValidator.cs): checks the plan filter values from the request before any view is built.
- [PlanBreakdownBuilder.cs](../src/App/PlanForge.Application/Helpers/Plans/PlanBreakdownBuilder.cs): builds the epic, story and task breakdown with its roll-up totals (ADR 0040).
- [PlanChartsBuilder.cs](../src/App/PlanForge.Application/Helpers/Plans/PlanChartsBuilder.cs): computes the chart series the plan charts show.
- [PlanVersionPresenter.cs](../src/App/PlanForge.Application/Helpers/Plans/PlanVersionPresenter.cs): builds the plan response, with member names and utilisation computed here.
- [IPlanVersionRepository.cs](../src/App/PlanForge.Application.Contracts/Repositories/Plans/IPlanVersionRepository.cs): the persistence port for plan versions.
- [PlanVersionRepository.cs](../src/App/PlanForge.Infrastructure/Persistence/Repositories/PlanVersionRepository.cs): saves versions to PostgreSQL; a duplicate number is reported as a conflict, not an error.
- [PlanVersionEndpoints.cs](../src/App/PlanForge.Api/Endpoints/Plans/PlanVersionEndpoints.cs): the routes that read, list, compare and restore plan versions, post an estimate change, pin a task, apply a matcher suggestion and request matcher commentary.
- [ReviewPlanVersionHandler.cs](../src/App/PlanForge.Application/Services/Plans/ReviewPlanVersionHandler.cs): runs the Resource Matcher review for one plan version through `IAllocationReviewer` (ADR 0039).
- [ChangeTaskPinHandler.cs](../src/App/PlanForge.Application/Services/Plans/ChangeTaskPinHandler.cs): validates a pin change and saves it as the next plan version.
- [ApplyAllocationSuggestionHandler.cs](../src/App/PlanForge.Application/Services/Plans/ApplyAllocationSuggestionHandler.cs): applies one accepted matcher suggestion, only when the user asks for it, as a new plan version.
- [NextPlanVersionWriter.cs](../src/App/PlanForge.Application/Helpers/Plans/NextPlanVersionWriter.cs): numbers and saves the next plan version for every change that creates one.
- [ListPlanVersionsHandler.cs](../src/App/PlanForge.Application/Services/Plans/ListPlanVersionsHandler.cs): lists the versions of a project, newest first, with where each came from (ADR 0043).
- [PlanVersionComparer.cs](../src/App/PlanForge.Application/Helpers/Plans/PlanVersionComparer.cs) and [ComparePlanVersionsHandler.cs](../src/App/PlanForge.Application/Services/Plans/ComparePlanVersionsHandler.cs): compute in C# what changed between two versions: tasks, hours per person, risks added and removed.
- [RestorePlanVersionHandler.cs](../src/App/PlanForge.Application/Services/Plans/RestorePlanVersionHandler.cs): restores an older version as a new, frozen copy; nothing is re-allocated and no version is deleted.
- [ReviewPlanRisksHandler.cs](../src/App/PlanForge.Application/Services/Plans/ReviewPlanRisksHandler.cs): returns a version's gaps and risks, writing the reviewer's explanations first when none are stored (ADR 0042).
- [PlanRiskFinder.cs](../src/App/PlanForge.Application/Helpers/Plans/PlanRiskFinder.cs): runs the analyzer on a version's content with the thresholds frozen on that version.
- [PlanRisksBuilder.cs](../src/App/PlanForge.Application/Helpers/Plans/PlanRisksBuilder.cs): builds the risks response from the findings, the stored review and member names.
- [PlanCommentaryBuilder.cs](../src/App/PlanForge.Application/Helpers/Plans/PlanCommentaryBuilder.cs): builds the commentary response the UI shows, from the review result.
- [plan-tree component](../src/web/src/app/features/projects/components/plan-tree/plan-tree.component.ts): the epic, story and task tree, with filters applied and the inline estimate editor.
- [plan-filter-bar component](../src/web/src/app/features/projects/components/plan-filter-bar/plan-filter-bar.component.ts): the filters above the plan tree and charts.
- [plan-charts component](../src/web/src/app/features/projects/components/plan-charts/plan-charts.component.ts): the charts of the plan's hierarchy, drawn from the series the API returns.
- [stacked-bar-chart component](../src/web/src/app/shared/ui/stacked-bar-chart/stacked-bar-chart.ts) and [load-chart component](../src/web/src/app/shared/ui/load-chart/load-chart.ts): the shared chart components the plan charts reuse.
- [segmented-control component](../src/web/src/app/shared/ui/segmented-control/segmented-control.ts): the shared two-or-more option switch the plan filters use.
- [task-details component](../src/web/src/app/features/projects/components/task-details/task-details.component.ts) fills the details panel for the selected task.
- [plan-summary component](../src/web/src/app/features/projects/components/plan-summary/plan-summary.component.ts): the one-line summary of the plan (tasks, unassigned, hours).
- [people-table component](../src/web/src/app/features/projects/components/people-table/people-table.component.ts): each member's assigned hours against available hours.
- [PlanStore](../src/web/src/app/features/projects/data-access/plan.store.ts): the signal store that loads the latest plan and applies estimate changes.
- [PlanCommentaryStore](../src/web/src/app/features/projects/data-access/plan-commentary.store.ts): the signal store that requests the matcher's commentary and holds its suggestions.
- [PlanVersionsStore](../src/web/src/app/features/projects/data-access/plan-versions.store.ts): the signal store for the version list, one comparison and a restore.
- [PlanVersionsFlow](../src/web/src/app/features/projects/pages/plan-tab-page/plan-versions-flow.ts): the steps of the Versions dialog, the comparison, viewing an older version (`?version=` in the address) and restoring one, with focus.
- [plan-versions-dialog component](../src/web/src/app/features/projects/components/plan-versions-dialog/plan-versions-dialog.component.ts), [plan-version-comparison component](../src/web/src/app/features/projects/components/plan-version-comparison/plan-version-comparison.component.ts) and [read-only-version-banner component](../src/web/src/app/features/projects/components/read-only-version-banner/read-only-version-banner.component.ts): the list with compare and restore, the comparison, and the banner shown above an older version.
- [plan-page-focus](../src/web/src/app/features/projects/pages/plan-tab-page/plan-page-focus.ts): decides which part of the plan page has focus after a pin or suggestion action.
- [plan-pin-flow](../src/web/src/app/features/projects/pages/plan-tab-page/plan-pin-flow.ts): the steps of pinning a task to a member, from choosing the member to saving the pin.
- [pin-control component](../src/web/src/app/features/projects/components/pin-control/pin-control.component.ts): the control on a task row that shows its pin and opens the pin dialog.
- [pin-member-dialog component](../src/web/src/app/features/projects/components/pin-member-dialog/pin-member-dialog.component.ts): the dialog where the user picks the member a task is pinned to.
- [allocation-commentary component](../src/web/src/app/features/projects/components/allocation-commentary/allocation-commentary.component.ts): shows the matcher's explanations and suggestions, each with a button to apply it.
- [WhatIfEndpoints.cs](../src/App/PlanForge.Api/Endpoints/Plans/WhatIfEndpoints.cs): the three What-If routes on a plan version: parse a sentence, check a change set, apply it (ADR 0044).
- [ParseWhatIfHandler.cs](../src/App/PlanForge.Application/Services/WhatIf/ParseWhatIfHandler.cs), [CheckWhatIfHandler.cs](../src/App/PlanForge.Application/Services/WhatIf/CheckWhatIfHandler.cs) and [ApplyWhatIfHandler.cs](../src/App/PlanForge.Application/Services/WhatIf/ApplyWhatIfHandler.cs): the parser proposes changes, C# resolves people and checks them into a preview, and apply saves the next plan version only if the preview is still current.
- [WhatIfChangeChecker.cs](../src/App/PlanForge.Application/Helpers/WhatIf/WhatIfChangeChecker.cs), [WhatIfDryRun.cs](../src/App/PlanForge.Application/Helpers/WhatIf/WhatIfDryRun.cs) and [WhatIfImpactCalculator.cs](../src/App/PlanForge.Application/Helpers/WhatIf/WhatIfImpactCalculator.cs): the deterministic checks, the re-allocation on a copy of the plan, and the hours and unassigned-task effect shown in the preview.
- [WhatIfParser.cs](../src/Agents/PlanForge.Agents/Agents/WhatIfParser/WhatIfParser.cs) and [WhatIfProposalVerifier.cs](../src/Agents/PlanForge.Agents/Agents/WhatIfParser/WhatIfProposalVerifier.cs): the What-If Parser agent and the check of the model's answer: one broken rule (unknown kind, a number out of range, a task ID not in the request) rejects the whole answer. It does not look at names; the app resolves those against the plan's people.
- [what-if.store.ts](../src/web/src/app/features/projects/data-access/what-if.store.ts), [WhatIfFlow](../src/web/src/app/features/projects/pages/plan-tab-page/what-if-flow.ts) and the [what-if-dialog component](../src/web/src/app/features/projects/components/what-if-dialog/what-if-dialog.component.ts) with its [preview](../src/web/src/app/features/projects/components/what-if-preview/what-if-preview.component.ts) and [question](../src/web/src/app/features/projects/components/what-if-question/what-if-question.component.ts) components: the chat on the plan tab; the log lives in the browser only.
- Decision: [ADR 0044](adr/0044-what-if-changes-parsed-by-a-facade-checked-and-applied-in-csharp.md) explains why changes are parsed by a facade and checked and applied in C#; the [day 7b plan](plans/day7b-what-if-chat.md) has the contracts.
- [SwapSuggester.cs](../src/Agents/PlanForge.Agents/Agents/SwapSuggester/SwapSuggester.cs) and [SwapSuggestionPolicy.cs](../src/Agents/PlanForge.Agents/Agents/SwapSuggester/SwapSuggestionPolicy.cs): the Swap Suggester agent and the C# that cleans its answer (blank, duplicate and current-choice entries dropped, at most three kept).
- [SuggestSwapsHandler.cs](../src/App/PlanForge.Application/Services/SwapSuggestions/SuggestSwapsHandler.cs): the use case behind `POST .../blueprint/swap-suggestions`; it enforces the turn and message limits from [SwapChatOptions](../src/App/PlanForge.Infrastructure/SwapChat/SwapChatOptions.cs), calls the facade and adds the pool holder count to each suggestion.
- [swap-suggestions.store.ts](../src/web/src/app/features/projects/data-access/swap-suggestions.store.ts) and the [swap-suggestion-chat component](../src/web/src/app/features/projects/components/swap-suggestion-chat/swap-suggestion-chat.component.ts): the conversation inside the swap dialog; it lives in the browser only and is dropped when the dialog closes.
- Decision: [ADR 0054](adr/0054-swap-suggestions-from-an-on-demand-agent-with-a-client-held-conversation.md) explains the on-demand agent and the client-held conversation; the [plan](plans/swap-suggestions.md) and [UX spec](ux/swap-suggestions.md) have the contracts and screens.
- [BlueprintAdvisor.cs](../src/Agents/PlanForge.Agents/Agents/BlueprintAdvisor/BlueprintAdvisor.cs) and [BlueprintAdvicePolicy.cs](../src/Agents/PlanForge.Agents/Agents/BlueprintAdvisor/BlueprintAdvicePolicy.cs): the Blueprint Advisor agent and the C# that cleans its answer (Mandated layers never become changes; at most three kept).
- [DiscussBlueprintHandler.cs](../src/App/PlanForge.Application/Services/BlueprintDiscussion/DiscussBlueprintHandler.cs): the use case behind `POST .../blueprint/discussion`; it enforces the limits from [BlueprintChatOptions](../src/App/PlanForge.Infrastructure/BlueprintChat/BlueprintChatOptions.cs) and adds pool holder counts.
- [blueprint-discussion.store.ts](../src/web/src/app/features/projects/data-access/blueprint-discussion.store.ts) and the [discussion dialog](../src/web/src/app/features/projects/components/blueprint-discussion-dialog/blueprint-discussion-dialog.component.ts): the "Give feedback" chat; Accept turns a change into an ordinary pending swap.
- Decision: [ADR 0055](adr/0055-blueprint-discussion-through-an-advisor-agent-whose-changes-become-swaps.md) explains the advisor and the swap hand-off; the [plan](plans/blueprint-discussion.md) and [UX spec](ux/blueprint-discussion.md) have the contracts and screens.
- [ExportPlanDeckHandler.cs](../src/App/PlanForge.Application/Services/Plans/ExportPlanDeckHandler.cs): the use case that maps a plan version to a deck request and returns the file, or `Plans.DeckExportNotAvailable` when the add-on is not installed.
- [PlanVersionEndpoints.cs](../src/App/PlanForge.Api/Endpoints/Plans/PlanVersionEndpoints.cs): `GET .../deck?tone=` streams the .pptx with its file name and a `PlanForge-Deck-Narrative` header.
- [deck-export-flow.ts](../src/web/src/app/features/projects/pages/plan-tab-page/deck-export-flow.ts): the Plan tab's "Export deck" steps: busy text, saving the file, the toast, the fixed-wording notice and the error messages.
- [overflow-menu](../src/web/src/app/shared/ui/overflow-menu/overflow-menu.ts): the menu button; with `triggerText` it is the labelled trigger used by Export deck.
- Decisions and plans: [ADR 0051](adr/0051-deck-rendering-with-openxml-in-the-presentation-add-on.md), [ADR 0056](adr/0056-deck-slide-types-native-charts-and-measured-text-fit.md), [deck redesign plan](plans/deck-redesign.md), [Day 10 plan](plans/day10-presentation-deck.md) and the [deck UX spec](ux/presentation-deck.md).
- Decisions and plans: [ADR 0039](adr/0039-resource-matcher-reviews-each-plan-version-on-demand.md) explains why the matcher reviews each version on demand; the [day 5b matcher suggestions plan](plans/day5b-matcher-suggestions.md) describes the pins and suggestions.
- [Demo requirements](../samples/requirements/README.md): three synthetic PDFs (a 3-page library spec with an implicit Azure mandate on page 2, a 151-page council portal with one mandate sentence on page 6, and a payments spec with a Go ledger nobody on the team can build), each with a scenario to try.
- [generate-samples.cs](../samples/requirements/generate-samples.cs), [sources/](../samples/requirements/sources) and [SampleDocumentRenderer.cs](../tests/PlanForge.Testing.Documents/Samples/SampleDocumentRenderer.cs): the PDFs are rendered from Markdown sources by a small generator; a test fails when a committed PDF no longer matches its source (ADR 0049).
- [SampleScenarioTests.cs](../tests/PlanForge.Api.IntegrationTests/Planning/SampleScenarioTests.cs): plans each sample end to end with a fake model, checks the progress stream, the evidence page, the Go skill gap and that no span holds document text.
- Decisions and plans: [ADR 0053](adr/0053-intake-scope-check-as-first-workflow-stage.md) with its [plan](plans/intake-clarification.md) and [UX spec](ux/intake-clarification.md), [ADR 0014](adr/0014-deterministic-planning-workflow-with-csharp-allocation.md), [ADR 0032](adr/0032-evidence-cites-the-section-where-the-quote-starts.md), [ADR 0040](adr/0040-plan-hierarchy-checked-in-csharp-with-derived-owners-and-rollups.md), the [plan hierarchy plan](plans/plan-hierarchy.md), the [day 4 workflow analyst plan](plans/day4-workflow-analyst.md), the [day 4 architect checkpoint plan](plans/day4-architect-checkpoint.md) and its [planning run UX spec](ux/planning-run.md).

## 6. Skill aliases

Free-text skills count as one skill only when the user has confirmed an alias group (ADR 0013).
Read the domain first, then the library facade, then the request path.

- [SkillAliasGroup.cs](../src/App/PlanForge.Domain/SkillAliases/SkillAliasGroup.cs): the aggregate: skill names that mean the same skill, with a status of Suggested, Confirmed or Rejected; only confirmed groups change matching.
- [ConfirmedAliasGroups.cs](../src/App/PlanForge.Domain/SkillAliases/ConfirmedAliasGroups.cs): one owner's confirmed groups, used to check that a group being confirmed, created or edited shares no skill with another confirmed group.
- [AliasGroupDefinition.cs](../src/App/PlanForge.Domain/SkillAliases/AliasGroupDefinition.cs): a validated canonical name and aliases; `Create` reports every broken rule at once (no aliases, too many, two names with the same key).
- [ISkillHolderCounter.cs](../src/Agents/PlanForge.Agents.Abstractions/Matching/ISkillHolderCounter.cs): the library contract that counts pool members per skill, with each confirmed group counted as one skill.
- [ISkillAliasSuggester.cs](../src/Agents/PlanForge.Agents.Abstractions/SkillAliases/ISkillAliasSuggester.cs) and [AliasSuggestions.cs](../src/Agents/PlanForge.Agents.Abstractions/SkillAliases/AliasSuggestions.cs): the facade that proposes alias groups, and the result it returns.
- [SkillMatcher.cs](../src/Agents/PlanForge.Agents/Matching/SkillMatcher.cs): matches requirement skills to pool members through the confirmed groups.
- [SkillHolderCounter.cs](../src/Agents/PlanForge.Agents/Matching/SkillHolderCounter.cs): the deterministic counts behind the holder numbers.
- [SkillAliasSuggester.cs](../src/Agents/PlanForge.Agents/Agents/SkillAliasSuggester/SkillAliasSuggester.cs): the facade that asks the model for alias proposals.
- [AliasProposalVerifier.cs](../src/Agents/PlanForge.Agents/Agents/SkillAliasSuggester/AliasProposalVerifier.cs): checks each proposed group in C#, because the LLM proposes and C# decides.
- [SkillAliasSuggester prompt](../src/Agents/PlanForge.Agents/Prompts/SkillAliasSuggester.md): the instructions the model follows when it suggests alias groups.
- [Skill alias use cases](../src/App/PlanForge.Application/Services/SkillAliases/): the eight use cases that list, suggest, create, confirm, reject, update and delete groups, and list pool skills.
- [IConfirmedGroupsChange.cs](../src/App/PlanForge.Application.Contracts/Repositories/SkillAliases/IConfirmedGroupsChange.cs): the owner's exclusive right to change confirmed groups while the overlap check and save run; `CommitAsync` saves, disposing without it rolls back (ADR 0024).
- [ConfirmedGroupsChange.cs](../src/App/PlanForge.Infrastructure/Persistence/Repositories/ConfirmedGroupsChange.cs): the per-owner lock that stops two changes to one user's groups from racing.
- [SkillAliasEndpoints.cs](../src/App/PlanForge.Api/Endpoints/SkillAliases/SkillAliasEndpoints.cs): the HTTP routes for skill aliases.
- Decisions: [ADR 0013](adr/0013-confirmed-skill-aliases-for-matching.md), [ADR 0023](adr/0023-application-calls-on-demand-library-facades.md) and [ADR 0024](adr/0024-serialise-confirmed-alias-group-changes-per-owner.md).

## 7. The rules that keep it clean

- [DependencyRuleTests.cs](../tests/PlanForge.ArchitectureTests/DependencyRuleTests.cs): the
  layer rules, as executable tests.
- [DesignConventionTests.cs](../tests/PlanForge.ArchitectureTests/DesignConventionTests.cs):
  conventions the compiler cannot check.
- [ApplicationLayoutTests.cs](../tests/PlanForge.ArchitectureTests/ApplicationLayoutTests.cs): the folder rules for Application and Contracts (`Services/`, `Models/`, `Helpers/`, and the Contracts categories).
- [.editorconfig](../.editorconfig) and [Directory.Build.props](../Directory.Build.props): style
  and analyzer rules; warnings fail the build.
- [cleanup.ps1](../cleanup.ps1): the routine C# cleanup without an IDE; it runs `dotnet format`, checks that nothing is left to change, then builds the solution.

## 8. The frontend

- [app.config.ts](../src/web/src/app/app.config.ts) and [app.routes.ts](../src/web/src/app/app.routes.ts):
  providers and lazy-loaded feature routes.
- [Design system](ux/design-system.md): the visual source of truth for colours, type, spacing and components, in light and dark.
- [styles.scss](../src/web/src/styles.scss): the design tokens as CSS custom properties, for light and dark themes.
- [_data-table.scss](../src/web/src/styles/_data-table.scss) and [_control.scss](../src/web/src/styles/_control.scss): the shared table and form control styles that components reuse.
- [SelectField](../src/web/src/app/shared/ui/select-field/select-field.ts) and [ComboboxField](../src/web/src/app/shared/ui/combobox-field/combobox-field.ts): the themed dropdowns. A select picks one option; a combobox suggests values and keeps free text. Both are built on Angular Aria and the CDK overlay ([ADR 0045](adr/0045-themed-dropdowns-on-angular-aria-and-cdk-overlay.md), [dependency note](dependencies/angular-aria-and-cdk.md)); they share [FieldShell](../src/web/src/app/shared/ui/field-shell/field-shell.ts), [_option-list.scss](../src/web/src/styles/_option-list.scss) and [option-list.testing.ts](../src/web/src/app/shared/ui/testing/option-list.testing.ts) for specs. No native `<select>` or `<datalist>` is left.
- [media-query.ts](../src/web/src/app/shared/ui/media-query.ts): `matchesMedia`, which switches a component between a table and a card list.
- [viewport.testing.ts](../src/web/src/app/shared/ui/testing/viewport.testing.ts): `setViewport` for specs, which picks the narrow or wide layout; [test-setup.ts](../src/web/src/test-setup.ts) starts every spec on a narrow viewport.
- [SkillsPage](../src/web/src/app/features/resource-pool/pages/skills-page/skills-page.component.ts): the `/skills` page, a route in the resource pool feature, where users review and confirm skill alias groups.
- [Skills UX spec](ux/skills.md): the design of the Skills page, read before changing it.
- [SkillsFragmentGuard](../src/web/src/app/features/resource-pool/skills-fragment.guard.ts): redirects the old `/resource-pool#skills-aliases-heading` link to `/skills`.
- [FitPanel](../src/web/src/app/shared/ui/fit-panel/fit-panel.ts): a plain panel with header and body slots; it clips overflow and never scrolls, the page's `rm-view` scroll root does.
- [_fit-panel.scss](../src/web/src/styles/_fit-panel.scss): the header and body mixins that style a panel's two slots.
- [SkillsPanel](../src/web/src/app/features/resource-pool/components/skills-panel/skills-panel.component.ts): lists the pool's skills beside the alias groups.
- [AliasSuggestions](../src/web/src/app/features/resource-pool/components/alias-suggestions/alias-suggestions.component.ts): shows the model's proposed groups for the user to confirm or reject.
- [AliasGroupForm](../src/web/src/app/features/resource-pool/components/alias-group-form/alias-group-form.component.ts): the form that creates or edits one alias group.
- [SkillAliasStore](../src/web/src/app/features/resource-pool/data-access/skill-alias.store.ts): the signal store that holds alias state and calls the API.
- [eslint.config.js](../src/web/eslint.config.js): the frontend coding rules.

## 9. Decisions

- [ADR index](adr/README.md): why things are the way they are.
- [Visual direction](ux/visual-direction.md): the record of the chosen "Drafting Table" look, with its previews in [visual-directions](ux/visual-directions/).
- [Font evaluation](dependencies/fonts.md): why the web fonts come from Fontsource packages ([ADR 0028](adr/0028-self-hosted-web-fonts-from-fontsource-packages.md)).
- Dependency evaluations: why each third-party package was chosen, and where it may be used:
  - [document text extraction](dependencies/document-text-extraction.md)
  - [OpenAI-compatible chat client](dependencies/openai-compatible-client.md)
  - [Agent Framework workflows](dependencies/agent-framework-workflows.md)
  - [MCP client](dependencies/mcp-client.md)
  - [vector search](dependencies/vector-search.md) (next release)

## 10. The Claude workspace

How the Claude agent team is run. Start with the agents and rules, then the few hooks that remain.

- [Agent files](../.claude/agents/): one file per agent, with its model, tools and what it owns.
- [Skills](../.claude/skills/): the step-by-step recipes; each agent loads one on demand from the skill table in its file.
- [Rules](../.claude/rules/): the coding and documentation standards, loaded for the files they cover.
- [settings.json](../.claude/settings.json): which hooks run on which Claude Code events.
- [guard-protected-files.mjs](../.claude/hooks/guard-protected-files.mjs): blocks edits to secrets, generated output and lock files.
- [format-file.mjs](../.claude/hooks/format-file.mjs): formats each file Claude just edited, with dotnet format or Prettier.
- [lib.mjs](../.claude/hooks/lib.mjs): shared helpers that read hook input and map paths to the repository.
- [lib tests](../.claude/hooks/tests/lib.test.mjs): cover the shared hook helpers.
- [workspace budget tests](../.claude/hooks/tests/workspace-budget.test.mjs): check the size of the agent, skill and rule files.
- Checks: each dev agent runs the build, lint and tests itself and reports them under `Checks:`. There is no turn-end gate; the lead verifies those reports before review.
- [ADR 0022](adr/0022-token-budget-workflow-for-the-agent-team.md): why the agent team budgets its context and uses the devex-engineer; its hook parts are superseded.
- [ADR 0025](adr/0025-agents-report-their-own-checks-instead-of-gate-hooks.md): why agents run and report their own checks, with no gate hooks.
- [ADR 0041](adr/0041-lean-agent-team-and-on-demand-skills.md): why the team is five agents that load skills on demand, and how work is sized.
- [Credit optimisation plan](plans/credit-optimisation.md): the historical plan behind ADR 0022, partly superseded by ADR 0025.
