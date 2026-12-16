using System.Reflection;

namespace PlanForge.Application.Contracts;

/// <summary>
/// A stable handle on this assembly, used by architecture tests and composition code.
/// </summary>
public static class AssemblyReference
{
    /// <summary>The assembly that contains this type.</summary>
    public static readonly Assembly Assembly = typeof(AssemblyReference).Assembly;
}
