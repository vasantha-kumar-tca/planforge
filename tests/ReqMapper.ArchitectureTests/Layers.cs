using System.Reflection;

namespace ReqMapper.ArchitectureTests;

/// <summary>
/// Every ReqMapper assembly, by name, so rules read like the architecture diagram.
/// </summary>
internal static class Layers
{
    public static readonly Assembly AgentsAbstractions = ReqMapper.Agents.Abstractions.AssemblyReference.Assembly;
    public static readonly Assembly Agents = ReqMapper.Agents.AssemblyReference.Assembly;
    public static readonly Assembly AgentsPresentation = ReqMapper.Agents.Presentation.AssemblyReference.Assembly;
    public static readonly Assembly Domain = ReqMapper.Domain.AssemblyReference.Assembly;
    public static readonly Assembly Application = ReqMapper.Application.AssemblyReference.Assembly;
    public static readonly Assembly ApplicationContracts = ReqMapper.Application.Contracts.AssemblyReference.Assembly;
    public static readonly Assembly Infrastructure = ReqMapper.Infrastructure.AssemblyReference.Assembly;
    public static readonly Assembly Api = ReqMapper.Api.AssemblyReference.Assembly;

    public static readonly Assembly[] AgentsLibrary = [AgentsAbstractions, Agents, AgentsPresentation];

    public static readonly Assembly[] All = [.. AgentsLibrary, Domain, ApplicationContracts, Application, Infrastructure, Api];
}
