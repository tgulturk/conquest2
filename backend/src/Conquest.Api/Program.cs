using Conquest.Api;
using Conquest.Infrastructure;
using Conquest.Worker;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservability();
builder.Services.AddOpenApi();
builder.Services.AddInfrastructure();
builder.Services.AddWorker();

var app = builder.Build();

app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapHealth();

app.Run();
