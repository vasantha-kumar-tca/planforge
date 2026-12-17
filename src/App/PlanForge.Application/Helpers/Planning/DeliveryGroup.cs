namespace PlanForge.Application.Helpers.Planning;

/// <summary>The group a tooling choice is listed under in "Built and run with".</summary>
internal enum DeliveryGroup
{
    /// <summary>Source control, build, release and CI/CD pipelines.</summary>
    SourceAndCiCd,

    /// <summary>Test frameworks and code quality tools.</summary>
    Testing,

    /// <summary>Hosting, registries, monitoring, logging and configuration.</summary>
    HostingAndOps,

    /// <summary>Secrets, scanning and dependency updates.</summary>
    Security,

    /// <summary>Anything else.</summary>
    OtherTooling,
}
