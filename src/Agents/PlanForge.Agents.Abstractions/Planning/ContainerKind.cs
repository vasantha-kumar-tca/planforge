namespace PlanForge.Agents.Abstractions.Planning;

/// <summary>The C4 shape of a choice. It is display-only: no hours, capacity or matching depend on it.</summary>
public enum ContainerKind
{
    /// <summary>A web application the user opens in a browser.</summary>
    WebApp,

    /// <summary>A mobile application.</summary>
    MobileApp,

    /// <summary>An API other parts call.</summary>
    Api,

    /// <summary>A background or business service.</summary>
    Service,

    /// <summary>A database.</summary>
    Database,

    /// <summary>A message queue or broker.</summary>
    Queue,

    /// <summary>A file or object store.</summary>
    FileStorage,

    /// <summary>Anything else, and the default for choices stored before diagrams.</summary>
    Other,

    /// <summary>A cache such as Redis. Appended after Other so stored values stay stable.</summary>
    Cache,

    /// <summary>An identity provider or sign-in service. Appended after Other so stored values stay stable.</summary>
    Identity,
}
