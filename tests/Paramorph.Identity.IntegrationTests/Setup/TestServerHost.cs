using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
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
    internal const string StaffContactEmail = "staff@example.invalid";

    private const string AnyFreePort = "http://127.0.0.1:0";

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

    internal FakeMailbox Mailbox => (FakeMailbox)Services.GetRequiredService<IAccountEmailSender>();

    internal Uri NetworkAddress => new(_server.Urls.Single());

    internal IServiceProvider Services => _server.Services;

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    internal static async Task<TestServerHost> StartAsync(
        DatabaseFixture fixture, Action<IServiceCollection>? configure = null)
    {
        string database = await fixture.CreateDatabaseAsync();
        return await StartAsync(fixture, database, fixture.ConnectAsServer(database), configure);
    }

    /// <summary>
    /// Starts a server on a real port of this computer. Only there the limit for the size of a body holds.
    /// </summary>
    internal static async Task<TestServerHost> StartOnNetworkAsync(DatabaseFixture fixture)
    {
        string database = await fixture.CreateDatabaseAsync();
        return await StartAsync(
            fixture, database, fixture.ConnectAsServer(database), configure: null, isOnNetwork: true);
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

    internal Task<object?> QueryAsync(string sql, params object[] values) =>
        _fixture.ExecuteAsAdministratorAsync(_database, sql, values);

    private static async Task<TestServerHost> StartAsync(
        DatabaseFixture fixture,
        string database,
        string connection,
        Action<IServiceCollection>? configure,
        bool isOnNetwork = false)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        if (isOnNetwork)
        {
            builder.WebHost.UseUrls(AnyFreePort);
        }
        else
        {
            builder.WebHost.UseTestServer();
        }

        builder.Services.AddParamorphIdentity(new IdentitySettings
        {
            AppUrl = new Uri(AppOrigin),
            DatabaseConnection = connection,
            EmailLimits = new EmailLimits(PasswordLinksPerDay: 20, SignUpLinksPerDay: 40),
            StaffContactEmail = StaffContactEmail,
        });
        builder.Services.Replace(ServiceDescriptor.Singleton<IAccountEmailSender, FakeMailbox>());
        builder.Services.Replace(ServiceDescriptor.Singleton<TimeProvider, ShiftedClock>());
        builder.Services.Replace(ServiceDescriptor.Scoped<IPasswordHasher<Account>, CountingPasswordHasher>());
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
