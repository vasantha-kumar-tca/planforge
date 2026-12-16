using PlanForge.Api;
using PlanForge.Api.Telemetry;
using PlanForge.Application;
using PlanForge.Infrastructure;
using PlanForge.Infrastructure.Ai;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddPlanForgeLlm(builder.Configuration)
    .AddApi()
    .AddPlanForgeTelemetry(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapApiEndpoints();

await app.RunAsync();
