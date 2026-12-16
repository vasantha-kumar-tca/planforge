using Microsoft.Extensions.DependencyInjection;
using PlanForge.Application.Contracts.Handlers.Documents;
using PlanForge.Application.Contracts.Handlers.Planning;
using PlanForge.Application.Services.Documents;
using PlanForge.Application.Services.Planning;

namespace PlanForge.Application.Tests;

public sealed class ApplicationRegistrationTests
{
    public static TheoryData<Type, Type> InboundPorts => new()
    {
        { typeof(IProcessRequirementsDocumentHandler), typeof(ProcessRequirementsDocumentHandler) },
        { typeof(IFailUnprocessedDocumentHandler), typeof(FailUnprocessedDocumentHandler) },
        { typeof(IRecoverInterruptedDocumentHandler), typeof(RecoverInterruptedDocumentHandler) },
        { typeof(IRunPlanningJobHandler), typeof(RunPlanningJobHandler) },
        { typeof(IFailPlanningRunHandler), typeof(FailPlanningRunHandler) },
        { typeof(IRecoverInterruptedPlanningRunHandler), typeof(RecoverInterruptedPlanningRunHandler) },
    };

    [Theory]
    [MemberData(nameof(InboundPorts))]
    public void Inbound_port_is_registered_scoped_to_its_handler(Type port, Type handler)
    {
        var services = new ServiceCollection();

        services.AddApplication();

        ServiceDescriptor descriptor = services.Single(item => item.ServiceType == port);
        descriptor.ImplementationType.ShouldBe(handler);
        descriptor.Lifetime.ShouldBe(ServiceLifetime.Scoped);
    }
}
