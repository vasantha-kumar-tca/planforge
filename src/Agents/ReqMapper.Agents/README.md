# ReqMapper.Agents

Microsoft Agent Framework agents that turn a functional requirements document into a
technology blueprint, technical tasks, resource assignments and a skill-gap review.

```csharp
services.AddChatClient(/* any IChatClient: GitHub Models, Ollama, Azure AI Foundry */);
services.AddReqMapperAgents();
// and register your implementations of the ports in ReqMapper.Agents.Abstractions
```
