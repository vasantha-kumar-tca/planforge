# ReqMapper.Agents.Abstractions

Contracts for the ReqMapper planning agents: input and output models, and the **ports**
(interfaces) that a host application implements, such as the resource-pool source and the
checkpoint store. It has no dependencies on any host, database or web framework.

## Agent names and the agent catalog

[`AgentNames`](AgentNames.cs) holds one stable name per agent. A host uses the name as the key of
the keyed `IChatClient` it registers for that agent and as its configuration key (for example
`Llm:Agents:SolutionArchitect`). [`AgentCatalog.All`](AgentCatalog.cs) publishes one
[`AgentDescriptor`](AgentDescriptor.cs) per name, saying whether the agent requires tool calling
and whether it accepts external tools. Validate per-agent configuration against the catalog
instead of declaring these facts in the host.
