namespace ReqMapper.Infrastructure.Tests.Telemetry;

/// <summary>Tests that set a process environment variable run alone, so no other test sees the value.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SerialProcessEnvironment
{
    public const string Name = "Process environment";
}
