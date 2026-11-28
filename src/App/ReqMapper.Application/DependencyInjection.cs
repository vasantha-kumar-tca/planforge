using Microsoft.Extensions.DependencyInjection;
using ReqMapper.Application.Integrations.GetLlmEndpointStatus;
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
