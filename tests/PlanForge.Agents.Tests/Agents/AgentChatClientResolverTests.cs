using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using PlanForge.Agents.Abstractions;
using PlanForge.Agents.Agents;
using PlanForge.Agents.Tests.TestDoubles;

namespace PlanForge.Agents.Tests.Agents;

public sealed class AgentChatClientResolverTests
{
    private const string AgentName = AgentNames.SkillAliasSuggester;

    private static IChatClient? Resolve(ServiceCollection services) =>
        new AgentChatClientResolver(services.BuildServiceProvider()).Resolve(AgentName);

    [Fact]
    public void The_client_keyed_by_the_agent_name_is_used()
    {
        ScriptedChatClient keyed = new();
        ServiceCollection services = [];
        services.AddKeyedSingleton<IChatClient>(AgentName, keyed);

        Resolve(services).ShouldBeSameAs(keyed);
    }

    [Fact]
    public void The_unkeyed_default_is_used_when_the_agent_has_no_keyed_client()
    {
        ScriptedChatClient fallback = new();
        ServiceCollection services = [];
        services.AddSingleton<IChatClient>(fallback);

        Resolve(services).ShouldBeSameAs(fallback);
    }

    [Fact]
    public void The_keyed_client_wins_over_the_unkeyed_default()
    {
        ScriptedChatClient keyed = new();
        ServiceCollection services = [];
        services.AddSingleton<IChatClient>(new ScriptedChatClient());
        services.AddKeyedSingleton<IChatClient>(AgentName, keyed);

        Resolve(services).ShouldBeSameAs(keyed);
    }

    [Fact]
    public void No_client_gives_null_not_an_exception()
    {
        Resolve([]).ShouldBeNull();
    }

    [Fact]
    public void A_client_keyed_for_another_agent_is_never_a_fallback()
    {
        // The resolver asks for its own key and the unkeyed default only. It never asks for AnyKey, which would
        // hand this agent a client the host configured for a different one.
        ServiceCollection services = [];
        services.AddKeyedSingleton<IChatClient>(AgentNames.ResourceMatcher, new ScriptedChatClient());
        services.AddKeyedSingleton<IChatClient>(AgentNames.WhatIfParser, new ScriptedChatClient());

        Resolve(services).ShouldBeNull();
    }

    [Fact]
    public void A_blank_agent_name_is_rejected()
    {
        AgentChatClientResolver resolver = new(new ServiceCollection().BuildServiceProvider());

        Should.Throw<ArgumentException>(() => resolver.Resolve(" "));
    }
}
