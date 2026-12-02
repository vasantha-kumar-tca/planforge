using Microsoft.Extensions.DependencyInjection;
using ReqMapper.Application.Documents;
using ReqMapper.Application.Documents.DeleteRequirementsDocument;
using ReqMapper.Application.Documents.FailUnprocessedDocument;
using ReqMapper.Application.Documents.GetRequirementsDocument;
using ReqMapper.Application.Documents.ProcessRequirementsDocument;
using ReqMapper.Application.Documents.RecoverInterruptedDocument;
using ReqMapper.Application.Documents.UploadRequirementsDocument;
using ReqMapper.Application.Documents.WatchDocumentProgress;
using ReqMapper.Application.Integrations.GetLlmEndpointStatus;
using ReqMapper.Application.Planning;
using ReqMapper.Application.Planning.DecideBlueprint;
using ReqMapper.Application.Planning.FailPlanningRun;
using ReqMapper.Application.Planning.GetLatestPlanningRun;
using ReqMapper.Application.Planning.GetPlanningRun;
using ReqMapper.Application.Planning.GetPlanningRunBlueprint;
using ReqMapper.Application.Planning.GetPlanningRunEvidence;
using ReqMapper.Application.Planning.RecoverInterruptedPlanningRun;
using ReqMapper.Application.Planning.RetryPlanningRun;
using ReqMapper.Application.Planning.RunPlanningJob;
using ReqMapper.Application.Planning.StartPlanningRun;
using ReqMapper.Application.Planning.WatchPlanningRun;
using ReqMapper.Application.Plans;
using ReqMapper.Application.Plans.ChangeTaskEstimate;
using ReqMapper.Application.Plans.GetLatestPlanVersion;
using ReqMapper.Application.Plans.GetPlanVersion;
using ReqMapper.Application.Projects.CreateProject;
using ReqMapper.Application.Projects.DeleteProject;
using ReqMapper.Application.Projects.GetProject;
using ReqMapper.Application.Projects.GetProjectRules;
using ReqMapper.Application.Projects.ListProjects;
using ReqMapper.Application.Projects.UpdateProject;
using ReqMapper.Application.ResourcePool.AddTeamMember;
using ReqMapper.Application.ResourcePool.DeleteTeamMember;
using ReqMapper.Application.ResourcePool.GetTeamMember;
using ReqMapper.Application.ResourcePool.GetTeamMemberRules;
using ReqMapper.Application.ResourcePool.ListTeamMembers;
using ReqMapper.Application.ResourcePool.UpdateTeamMember;
using ReqMapper.Application.SkillAliases.ConfirmSkillAliasGroup;
using ReqMapper.Application.SkillAliases.CreateConfirmedSkillAliasGroup;
using ReqMapper.Application.SkillAliases.DeleteSkillAliasGroup;
using ReqMapper.Application.SkillAliases.GetPoolSkills;
using ReqMapper.Application.SkillAliases.ListSkillAliasGroups;
using ReqMapper.Application.SkillAliases.RejectSkillAliasGroup;
using ReqMapper.Application.SkillAliases.SuggestSkillAliases;
using ReqMapper.Application.SkillAliases.UpdateSkillAliasGroup;

namespace ReqMapper.Application;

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
        services.AddScoped<GetLlmEndpointStatusHandler>();

        services.AddScoped<ListProjectsHandler>();
        services.AddScoped<GetProjectHandler>();
        services.AddScoped<CreateProjectHandler>();
        services.AddScoped<UpdateProjectHandler>();
        services.AddScoped<DeleteProjectHandler>();
        services.AddScoped<GetProjectRulesHandler>();

        services.AddScoped<UploadRequirementsDocumentHandler>();
        services.AddScoped<ProcessRequirementsDocumentHandler>();
        services.AddScoped<RecoverInterruptedDocumentHandler>();
        services.AddScoped<FailUnprocessedDocumentHandler>();
        services.AddScoped<DeleteRequirementsDocumentHandler>();
        services.AddScoped<GetRequirementsDocumentHandler>();
        services.AddScoped<WatchDocumentProgressHandler>();
        services.AddScoped<DocumentContentInspector>();
        services.AddScoped<DocumentExtractorSelector>();

        services.AddScoped<StartPlanningRunHandler>();
        services.AddScoped<RunPlanningJobHandler>();
        services.AddScoped<RecoverInterruptedPlanningRunHandler>();
        services.AddScoped<FailPlanningRunHandler>();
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
        services.AddScoped<ChangeTaskEstimateHandler>();
        services.AddScoped<PlanVersionPresenter>();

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
