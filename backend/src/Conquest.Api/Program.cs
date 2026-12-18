using System.Reflection;
using Conquest.Api;
using Conquest.Infrastructure;
using Conquest.Worker;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// The build runs this file to generate the OpenAPI document, with no database around.
var generatingDocument = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";

builder.AddObservability();
builder.Services.AddOpenApi();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddCookieSecurity(builder.Environment);
builder.Services.AddAdminSecurity(builder.Environment);
builder.Services.AddRateLimits();
builder.Services.AddHttpClient<TurnstileVerifier>(client => client.Timeout = TimeSpan.FromSeconds(5));
builder.Services.AddTransient<TurnstileFilter>();
builder.Services.AddSingleton<DecoyBait>();
builder.Services.AddTransient<DecoyFilter>();
builder.Services.AddSingleton<ChallengeGate>();
builder.Services.AddTransient<ChallengeFilter>();
builder.Services.AddRealtime();

if (!generatingDocument)
{
    builder.Services.AddPersistedDataProtection();
    builder.Services.AddWorker();
}

var app = builder.Build();

// Deployed environments are migrated as part of the release: deploy/compose.yml runs this
// image once with the "migrate" argument and starts the API only when it has succeeded.
if (args is ["migrate"])
{
    await app.Services.MigrateDatabaseAsync();
    return;
}

if (app.Environment.IsDevelopment() && !generatingDocument)
{
    await app.Services.MigrateDatabaseAsync();
}

// Ahead of logging and the rate limiter: one screen of the map is many picture requests.
var servesFrontend = app.UseFrontend();

app.UseSerilogRequestLogging();
app.UseRateLimiter();
app.UseHubOriginCheck(app.Configuration["Email:PublicUrl"]);
app.UseLaunchGate();
app.UseAuthentication();
app.UseAuthorization();
app.UsePlayerRateLimit();
app.UseCsrfProtection();
app.UseBotSignals();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapHealth();
app.MapLaunch();
app.MapAuth();
app.MapVillages();
app.MapPlayers();
app.MapClans();
app.MapPush();
app.MapTelemetry();
app.MapChallenge();
app.MapAdmin();
app.MapHub<GameHub>(GameHub.Path);

if (servesFrontend)
{
    app.MapFrontendFallback();
}

app.Run();
