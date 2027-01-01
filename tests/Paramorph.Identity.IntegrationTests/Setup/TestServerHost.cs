using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Paramorph.Identity.Models;
using Paramorph.Identity.Services;
using System.Net;

namespace Paramorph.Identity.IntegrationTests.Setup;

/// <summary>A server with the real routes and a database of its own.</summary>
internal sealed class TestServerHost : IAsyncDisposable
{
    internal const string AppOrigin = "https://app.example.invalid";
    internal const int CreditsPerAccount = 20;
    internal const string StaffContactEmail = "staff@example.invalid";

    private readonly string _database;
    private readonly DatabaseFixture _fixture;
    private readonly WebApplication _server;
    private int _visitorCount;

    private TestServerHost(WebApplication server, DatabaseFixture fixture, string database)
    {
        _database = database;
        _fixture = fixture;
        _server = server;
    }

    internal ShiftedClock Clock => (ShiftedClock)Services.GetRequiredService<TimeProvider>();

    internal FakeProviders Providers => Services.GetRequiredService<FakeProviders>();

    internal FakeMailbox Mailbox => (FakeMailbox)Services.GetRequiredService<IAccountEmailSender>();

    internal IServiceProvider Services => _server.Services;

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    internal static async Task<TestServerHost> StartAsync(
        DatabaseFixture fixture, Action<IServiceCollection>? configure = null)
    {
        string database = await fixture.CreateDatabaseAsync();
        return await StartAsync(fixture, database, fixture.ConnectAsServer(database), configure);
    }

    /// <summary>Starts a server whose database does not answer.</summary>
    internal static Task<TestServerHost> StartWithoutDatabaseAsync(DatabaseFixture fixture) =>
        StartAsync(fixture, "none", "Host=127.0.0.1;Port=1;Username=nobody;Database=none", configure: null);

    /// <summary>Opens a browser with cookies of its own, at an internet address of its own.</summary>
    internal TestBrowser OpenBrowser()
    {
        int number = Interlocked.Increment(ref _visitorCount);
        return OpenBrowser(new IPAddress([10, 0, (byte)(number / 256), (byte)(number % 256)]));
    }

    internal TestBrowser OpenBrowser(IPAddress address) => new(_server.GetTestServer(), address);

    internal Task<object?> QueryAsync(string sql) => _fixture.ExecuteAsAdministratorAsync(_database, sql);

    private static async Task<TestServerHost> StartAsync(
        DatabaseFixture fixture, string database, string connection, Action<IServiceCollection>? configure)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services.AddParamorphIdentity(new IdentitySettings
        {
            AppUrl = new Uri(AppOrigin),
            CreditsPerAccount = CreditsPerAccount,
            DatabaseConnection = connection,
            EmailLimits = new EmailLimits(PasswordLinksPerDay: 30, SignUpLinksPerDay: 50),
            GitHub = new ExternalProviderSettings("github-client", "test-secret-not-real"),
            Google = new ExternalProviderSettings("google-client", "test-secret-not-real"),
            StaffContactEmail = StaffContactEmail,
        });
        builder.Services.Replace(ServiceDescriptor.Singleton<IAccountEmailSender, FakeMailbox>());
        builder.Services.Replace(ServiceDescriptor.Singleton<TimeProvider, ShiftedClock>());
        builder.Services.Replace(ServiceDescriptor.Scoped<IPasswordHasher<Account>, CountingPasswordHasher>());
        FakeProviders.Use(builder.Services);
        configure?.Invoke(builder.Services);
        WebApplication server = builder.Build();
        server.Use((context, next) =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers[TestBrowser.AddressHeader]!);
            return next(context);
        });
        server.UseParamorphIdentity();
        server.MapParamorphIdentity();
        await server.StartAsync();
        return new TestServerHost(server, fixture, database);
    }
}
