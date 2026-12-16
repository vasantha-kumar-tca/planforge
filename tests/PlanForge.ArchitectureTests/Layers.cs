using System.Reflection;

namespace PlanForge.ArchitectureTests;

/// <summary>
/// Every PlanForge assembly, by name, so rules read like the architecture diagram.
/// </summary>
internal static class Layers
{
    public static readonly Assembly AgentsAbstractions = PlanForge.Agents.Abstractions.AssemblyReference.Assembly;
    public static readonly Assembly Agents = PlanForge.Agents.AssemblyReference.Assembly;
    public static readonly Assembly AgentsPresentation = PlanForge.Agents.Presentation.AssemblyReference.Assembly;
    public static readonly Assembly Domain = PlanForge.Domain.AssemblyReference.Assembly;
    public static readonly Assembly Application = PlanForge.Application.AssemblyReference.Assembly;
    public static readonly Assembly ApplicationContracts = PlanForge.Application.Contracts.AssemblyReference.Assembly;
    public static readonly Assembly Infrastructure = PlanForge.Infrastructure.AssemblyReference.Assembly;
    public static readonly Assembly Api = PlanForge.Api.AssemblyReference.Assembly;

    public static readonly Assembly[] AgentsLibrary = [AgentsAbstractions, Agents, AgentsPresentation];

    public static readonly Assembly[] All = [.. AgentsLibrary, Domain, ApplicationContracts, Application, Infrastructure, Api];
}
