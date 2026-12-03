namespace ReqMapper.Agents.Allocation;

/// <summary>The one place a task id written by the model is cleaned before it is compared or pinned, so the tool and the reviewer agree.</summary>
internal static class TaskIdNormaliser
{
    /// <summary>The id without surrounding white space.</summary>
    public static string Normalise(string taskId)
    {
        ArgumentNullException.ThrowIfNull(taskId);

        return taskId.Trim();
    }
}
