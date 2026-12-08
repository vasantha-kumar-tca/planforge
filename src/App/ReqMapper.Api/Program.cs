using ReqMapper.Api;
using ReqMapper.Api.Telemetry;
using ReqMapper.Application;
using ReqMapper.Infrastructure;
using ReqMapper.Infrastructure.Ai;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddReqMapperLlm(builder.Configuration)
    .AddApi()
    .AddReqMapperTelemetry(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapApiEndpoints();

await app.RunAsync();
