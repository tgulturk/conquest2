using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Conquest.Application;
using Conquest.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.PostgreSql;

namespace Conquest.Api.IntegrationTests;

/// <summary>The API on a real PostgreSQL, with a clock that only moves when a test moves it.</summary>
public abstract class ApiTest : IAsyncLifetime
{
    protected const string Password = "correct horse battery";
    protected const string AdminUserName = "keeper";
    protected const string AdminPassword = "keeper of the keys";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();
    protected WebApplicationFactory<Program> _factory = null!;

    protected FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);
    protected RecordingNotifier Notifier { get; } = new();

    /// <summary>Off by default, so that a test decides when events are processed.</summary>
    protected virtual bool RunEventWorker => false;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _factory = CreateFactory(authRequestsPerMinute: 1000);
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected WebApplicationFactory<Program> CreateFactory(
        int authRequestsPerMinute, string adminPassword = AdminPassword) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Conquest", _postgres.GetConnectionString());
            builder.UseSetting("Seq:Url", "");
            builder.UseSetting("Email:Enabled", "false");
            builder.UseSetting("Admin:UserName", AdminUserName);
            builder.UseSetting("Admin:Password", adminPassword);
            builder.UseSetting("RateLimiting:AuthRequestsPerMinute", authRequestsPerMinute.ToString());
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<TimeProvider>(Clock);
                services.AddSingleton<IVillageNotifier>(Notifier);
                ConfigureServices(services);

                // Tests send queued notifications themselves.
                services.Remove(services.Single(s =>
                    s.ServiceType == typeof(IHostedService) && s.ImplementationType?.Name == "PushWorker"));

                if (!RunEventWorker)
                {
                    services.Remove(services.Single(s =>
                        s.ServiceType == typeof(IHostedService) && s.ImplementationType?.Name == "EventWorker"));
                }
            });
        });

    /// <summary>For a test class that has to replace a service of the API.</summary>
    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    protected static Task<HttpResponseMessage> Post<T>(HttpClient client, string url, T body) =>
        Send(client, HttpMethod.Post, url, JsonContent.Create(body));

    protected static async Task<string> CsrfToken(HttpClient client) =>
        (await client.GetFromJsonAsync<CsrfResponse>("/api/auth/csrf"))!.Token;

    protected static async Task<HttpResponseMessage> Send(
        HttpClient client, HttpMethod method, string url, HttpContent? content = null, string? token = null)
    {
        token ??= await CsrfToken(client);
        using var request = new HttpRequestMessage(method, url) { Content = content };
        request.Headers.Add(CookieSecurity.CsrfHeader, token);
        return await client.SendAsync(request);
    }

    protected static Task<HttpResponseMessage> Register(HttpClient client, string userName) =>
        Post(client, "/api/auth/register", new RegisterRequest(userName, $"{userName}@example.test", Password));

    protected static Task<HttpResponseMessage> Login(HttpClient client, string name, string password = Password) =>
        Post(client, "/api/auth/login", new LoginRequest(name, password));

    protected static async Task Succeeds(Task<HttpResponseMessage> sending)
    {
        var response = await sending;
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    protected static async Task Fails(Task<HttpResponseMessage> sending, HttpStatusCode status, string error)
    {
        var response = await sending;
        Assert.Equal(status, response.StatusCode);
        Assert.Contains(error, (await response.Content.ReadFromJsonAsync<ErrorResponse>())!.Errors);
    }

    protected async Task<(Guid UserId, string Token)> LastLink(string to)
    {
        var body = "";
        await Db(async db => body = (await db.OutboxEmails.Where(e => e.To == to).OrderBy(e => e.Id).LastAsync()).Body);
        var match = Regex.Match(body, @"userId=([0-9a-f-]+)&token=([A-Za-z0-9_-]+)");
        return (Guid.Parse(match.Groups[1].Value), match.Groups[2].Value);
    }

    protected async Task Db(Func<ConquestDbContext, Task> work)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await work(scope.ServiceProvider.GetRequiredService<ConquestDbContext>());
    }
}

public sealed class RecordingNotifier : IVillageNotifier
{
    public ConcurrentQueue<Guid> Villages { get; } = new();

    public Task VillageChangedAsync(Guid ownerId, Guid villageId, CancellationToken cancellationToken)
    {
        Villages.Enqueue(villageId);
        Owners.Enqueue((ownerId, villageId));
        return Task.CompletedTask;
    }

    public ConcurrentQueue<(Guid Owner, Guid Village)> Owners { get; } = new();

    public ConcurrentQueue<Guid> Inboxes { get; } = new();

    public ConcurrentQueue<Guid> ClanUsers { get; } = new();

    public Task ClanChangedAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        foreach (var id in userIds)
        {
            ClanUsers.Enqueue(id);
        }

        return Task.CompletedTask;
    }

    public Task MessageReceivedAsync(Guid userId, CancellationToken cancellationToken)
    {
        Inboxes.Enqueue(userId);
        return Task.CompletedTask;
    }
}
