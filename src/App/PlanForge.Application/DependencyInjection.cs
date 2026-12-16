using Microsoft.Extensions.DependencyInjection;
using PlanForge.Application.Contracts.Handlers.Documents;
using PlanForge.Application.Contracts.Handlers.Planning;
using PlanForge.Application.Helpers.Documents;
using PlanForge.Application.Helpers.Planning;
using PlanForge.Application.Helpers.Plans;
using PlanForge.Application.Helpers.WhatIf;
using PlanForge.Application.Services.BlueprintDiscussion;
using PlanForge.Application.Services.Documents;
using PlanForge.Application.Services.Integrations;
using PlanForge.Application.Services.Planning;
using PlanForge.Application.Services.Plans;
using PlanForge.Application.Services.Projects;
using PlanForge.Application.Services.ResourcePool;
using PlanForge.Application.Services.SkillAliases;
using PlanForge.Application.Services.SwapSuggestions;
using PlanForge.Application.Services.WhatIf;

namespace PlanForge.Application;

/// <summary>
/// Registers the application layer: one handler per use case, each called directly (ADR 0005).
/// The ports the handlers need are registered by the infrastructure layer.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<ListTeamMembersHandler>();
        services.AddScoped<GetTeamMemberHandler>();
        services.AddScoped<AddTeamMemberHandler>();
        services.AddScoped<UpdateTeamMemberHandler>();
        services.AddScoped<DeleteTeamMemberHandler>();
        services.AddScoped<GetTeamMemberRulesHandler>();
        services.AddScoped<ListTeamsHandler>();
        services.AddScoped<CreateTeamHandler>();
        services.AddScoped<RenameTeamHandler>();
        services.AddScoped<DeleteTeamHandler>();
        services.AddScoped<SetTeamMembersHandler>();
        services.AddScoped<GetLlmEndpointStatusHandler>();
        services.AddScoped<GetExternalToolsStatusHandler>();

        services.AddScoped<ListProjectsHandler>();
        services.AddScoped<GetProjectHandler>();
        services.AddScoped<CreateProjectHandler>();
        services.AddScoped<UpdateProjectHandler>();
        services.AddScoped<DeleteProjectHandler>();
        services.AddScoped<GetProjectRulesHandler>();

        services.AddScoped<UploadRequirementsDocumentHandler>();
        services.AddScoped<IProcessRequirementsDocumentHandler, ProcessRequirementsDocumentHandler>();
        services.AddScoped<IRecoverInterruptedDocumentHandler, RecoverInterruptedDocumentHandler>();
        services.AddScoped<IFailUnprocessedDocumentHandler, FailUnprocessedDocumentHandler>();
        services.AddScoped<DeleteRequirementsDocumentHandler>();
        services.AddScoped<GetRequirementsDocumentHandler>();
        services.AddScoped<WatchDocumentProgressHandler>();
        services.AddScoped<OpenDocumentFileHandler>();
        services.AddScoped<GetDocumentPreviewHandler>();
        services.AddScoped<DocumentContentInspector>();
        services.AddScoped<DocumentExtractorSelector>();

        services.AddScoped<PlanningScopeResolver>();
        services.AddScoped<StartPlanningRunHandler>();
        services.AddScoped<IRunPlanningJobHandler, RunPlanningJobHandler>();
        services.AddScoped<IRecoverInterruptedPlanningRunHandler, RecoverInterruptedPlanningRunHandler>();
        services.AddScoped<IFailPlanningRunHandler, FailPlanningRunHandler>();
        services.AddScoped<GetPlanningRunHandler>();
        services.AddScoped<GetPlanningRunEvidenceHandler>();
        services.AddScoped<GetLatestPlanningRunHandler>();
        services.AddScoped<GetPlanningRunBlueprintHandler>();
        services.AddScoped<DecideBlueprintHandler>();
        services.AddScoped<RetryPlanningRunHandler>();
        services.AddScoped<WatchPlanningRunHandler>();
        services.AddScoped<PlanningRunPresenter>();

        services.AddScoped<GetLatestPlanVersionHandler>();
        services.AddScoped<GetPlanVersionHandler>();
        services.AddScoped<ListPlanVersionsHandler>();
        services.AddScoped<ComparePlanVersionsHandler>();
        services.AddScoped<ExportPlanDeckHandler>();
        services.AddScoped<RestorePlanVersionHandler>();
        services.AddScoped<ChangeTaskEstimateHandler>();
        services.AddScoped<ChangeTaskPinHandler>();
        services.AddScoped<ApplyAllocationSuggestionHandler>();
        services.AddScoped<ReviewPlanVersionHandler>();
        services.AddScoped<ReviewPlanRisksHandler>();
        services.AddScoped<WatchPlanCommentaryTextHandler>();
        services.AddScoped<NextPlanVersionWriter>();
        services.AddScoped<PlanRiskFinder>();
        services.AddScoped<PlanVersionPresenter>();

        services.AddScoped<SuggestSwapsHandler>();
        services.AddScoped<DiscussBlueprintHandler>();

        services.AddScoped<ParseWhatIfHandler>();
        services.AddScoped<CheckWhatIfHandler>();
        services.AddScoped<ApplyWhatIfHandler>();
        services.AddScoped<WhatIfBaseVersionLoader>();
        services.AddScoped<WhatIfPreviewBuilder>();
        services.AddScoped<WhatIfChangeChecker>();
        services.AddScoped<WhatIfContentEditor>();
        services.AddScoped<WhatIfImpactCalculator>();

        services.AddScoped<GetPoolSkillsHandler>();
        services.AddScoped<ListSkillAliasGroupsHandler>();
        services.AddScoped<CreateConfirmedSkillAliasGroupHandler>();
        services.AddScoped<UpdateSkillAliasGroupHandler>();
        services.AddScoped<DeleteSkillAliasGroupHandler>();
        services.AddScoped<ConfirmSkillAliasGroupHandler>();
        services.AddScoped<RejectSkillAliasGroupHandler>();
        services.AddScoped<SuggestSkillAliasesHandler>();

        return services;
    }
}
