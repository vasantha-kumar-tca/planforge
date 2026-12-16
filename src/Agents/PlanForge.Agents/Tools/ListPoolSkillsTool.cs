using Microsoft.Extensions.AI;
using PlanForge.Agents.Blueprint;

namespace PlanForge.Agents.Tools;

/// <summary>
/// The tool <c>list_pool_skills</c>: lets the Solution Architect see which skills the resource pool holds, so it can
/// prefer technologies the team already knows. It only reads; counts come from <see cref="PoolSkillIndex"/>.
/// </summary>
internal static class ListPoolSkillsTool
{
    /// <summary>The name the model calls the tool by.</summary>
    public const string Name = "list_pool_skills";

    /// <summary>Creates the tool over one step's pool index.</summary>
    public static AIFunction Create(PoolSkillIndex pool)
    {
        ArgumentNullException.ThrowIfNull(pool);

        return AIFunctionFactory.Create(
            () => pool.Skills(),
            Name,
            "Lists every skill the resource pool holds, with how many members hold it. Call it once before choosing technologies, "
            + "to prefer technologies the team already knows. Takes no arguments. Returns a list of skillKey, skillDisplayName and holderCount.");
    }
}
