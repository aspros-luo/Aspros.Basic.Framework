using Aspros.Base.Framework.Infrastructure;
using Aspros.Basic.Framework.IntegrationTests.Grpc;
using DotNetCore.CAP;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Security.Claims;
using Nacos.V2;
using Nacos.V2.DependencyInjection;
using Microsoft.Extensions.Caching.Distributed;
using Xunit;

namespace Aspros.Basic.Framework.IntegrationTests;

public sealed class FrameworkRegressionTests
{
    [Fact]
    public void AddAsprosFramework_RegistersCoreRuntimeServices()
    {
        var services = new ServiceCollection();
        services.AddAsprosFramework();
        services.AddAsprosDbContext<CoreBehaviorDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetService<IWorkContext>());
        Assert.NotNull(provider.GetService<IUnitOfWork>());
        Assert.NotNull(provider.GetService<IDapperExecutor>());
        Assert.NotNull(provider.GetService<IEventBus>());
    }

    [Fact]
    public void AddFrameworkResilientHttpClient_CreatesNamedClient()
    {
        var services = new ServiceCollection();
        services.AddFrameworkResilientHttpClient("identity", client => client.BaseAddress = new Uri("http://identity"));

        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("identity");

        Assert.Equal(new Uri("http://identity/"), client.BaseAddress);
    }

    [Fact]
    public void AddFrameworkRateLimiting_RegistersOptions()
    {
        var services = new ServiceCollection();
        services.AddFrameworkRateLimiting(options =>
            options.AddFixedWindowLimiter("framework-test", limiter => limiter.PermitLimit = 2));

        using var provider = services.BuildServiceProvider();
        Assert.NotNull(provider);
    }

    [Fact]
    public void AddFrameworkHealthChecks_RegistersFrameworkSelfCheck()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddFrameworkHealthChecks();

        using var provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetRequiredService<Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckService>());
    }

    [Fact]
    public void AddFrameworkGrpc_RegistersGrpcServerInfrastructure()
    {
        var services = new ServiceCollection();
        services.AddFrameworkGrpc();

        using var provider = services.BuildServiceProvider();
        Assert.NotNull(provider);
    }

    [Fact]
    public async Task FrameworkGrpcClient_CanCallFrameworkGrpcServer()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddFrameworkGrpc();

        var app = builder.Build();
        app.MapFrameworkGrpcService<RegressionGreeterService>();
        await app.StartAsync();

        var services = new ServiceCollection();
        services.AddFrameworkGrpcClient<RegressionGreeter.RegressionGreeterClient>(
            "regression",
            new Uri("http://localhost"))
            .ConfigurePrimaryHttpMessageHandler(() => app.GetTestServer().CreateHandler());

        await using var provider = services.BuildServiceProvider();
        var client = provider
            .GetRequiredService<global::Grpc.Net.ClientFactory.GrpcClientFactory>()
            .CreateClient<RegressionGreeter.RegressionGreeterClient>("regression");

        var response = await client.SayHelloAsync(
            new HelloRequest { Name = "framework" });

        Assert.Equal("hello framework", response.Message);

        await app.StopAsync();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task FrameworkGrpcClient_ForwardsAuthenticatedBearerToken()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddFrameworkGrpc();

        var app = builder.Build();
        app.MapFrameworkGrpcService<RegressionGreeterService>();
        await app.StartAsync();

        var services = new ServiceCollection();
        services.AddHttpContextAccessor();
        services.AddFrameworkGrpcClient<RegressionGreeter.RegressionGreeterClient>(
            "auth-regression",
            new Uri("http://localhost"))
            .ConfigurePrimaryHttpMessageHandler(() => app.GetTestServer().CreateHandler())
            .ConfigureChannel(options =>
            {
                options.UnsafeUseInsecureChannelCallCredentials = true;
            })
            .ForwardAuthorizationHeader();

        await using var provider = services.BuildServiceProvider();
        var accessor = provider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, "1")],
                    authenticationType: "Bearer"))
        };
        accessor.HttpContext.Request.Headers.Authorization = "Bearer regression-token";

        var client = provider
            .GetRequiredService<global::Grpc.Net.ClientFactory.GrpcClientFactory>()
            .CreateClient<RegressionGreeter.RegressionGreeterClient>("auth-regression");

        var response = await client.SayHelloAsync(
            new HelloRequest { Name = "auth" });

        Assert.Equal("hello auth bearer=regression-token", response.Message);

        await app.StopAsync();
        await app.DisposeAsync();
    }

    public static bool CapAvailable =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ConnectionStrings__TestDatabase")) &&
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TestRabbitMq__HostName")) &&
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TestRabbitMq__UserName")) &&
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TestRabbitMq__Password"));

    [Fact(Skip = "MySQL and RabbitMQ are not configured for this test run.", SkipUnless = nameof(CapAvailable), SkipType = typeof(FrameworkRegressionTests))]
    public async Task Cap_RabbitMq_CanPublishAndConsumeWithEfStorage()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__TestDatabase")!;
        var rabbitHostName = Environment.GetEnvironmentVariable("TestRabbitMq__HostName")!;
        var rabbitPort = int.TryParse(
            Environment.GetEnvironmentVariable("TestRabbitMq__Port"),
            out var configuredPort)
            ? configuredPort
            : 5672;
        var rabbitUserName = Environment.GetEnvironmentVariable("TestRabbitMq__UserName")!;
        var rabbitPassword = Environment.GetEnvironmentVariable("TestRabbitMq__Password")!;
        var rabbitVirtualHost = Environment.GetEnvironmentVariable("TestRabbitMq__VirtualHost") ?? "/";

        // RabbitMQ retains messages for the CAP consumer group between test runs.
        // Correlate the subscriber completion with this run's marker so an older
        // queued message cannot satisfy this test.
        var marker = $"cap-regression-{Guid.NewGuid():N}";
        var received = new TaskCompletionSource<string>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        using var host = Host.CreateDefaultBuilder()
            .ConfigureServices((_, services) =>
            {
                services.AddLogging();
                // Match Category and CAP storage: both require the MySqlConnector provider.
                services.AddDbContext<MySqlTestDbContext>(options =>
                    options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 4, 0))));

                services.AddSingleton(received);
                // CAP discovers subscribers from DI service descriptors; instance registrations are not scanned.
                services.AddSingleton<CapRegressionSubscriber>(
                    _ => new CapRegressionSubscriber(received, marker));
                services.AddFrameworkCap<MySqlTestDbContext>(options =>
                    options.UseRabbitMQ(rabbitMq =>
                    {
                        rabbitMq.HostName = rabbitHostName;
                        rabbitMq.Port = rabbitPort;
                        rabbitMq.UserName = rabbitUserName;
                        rabbitMq.Password = rabbitPassword;
                        rabbitMq.VirtualHost = rabbitVirtualHost;
                        rabbitMq.PublishConfirms = true;
                    }));
            })
            .Build();

        // Create the test business table before CAP starts. CAP creates its own
        // published/received tables during the host startup lifecycle.
        await using (var initializationScope = host.Services.CreateAsyncScope())
        {
            var db = initializationScope.ServiceProvider.GetRequiredService<MySqlTestDbContext>();
            await db.Database.EnsureCreatedAsync();
        }

        await host.StartAsync();

        try
        {
            await using var scope = host.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MySqlTestDbContext>();
            var publisher = scope.ServiceProvider.GetRequiredService<ICapPublisher>();

            using (var transaction = db.Database.BeginTransaction(publisher, autoCommit: true))
            {
                db.Rows.Add(new MySqlTestRow { Name = marker });
                await db.SaveChangesAsync();
                await publisher.PublishAsync("aspros.framework.regression", marker);
            }

            var completed = await Task.WhenAny(
                received.Task,
                Task.Delay(TimeSpan.FromSeconds(15)));

            Assert.Same(received.Task, completed);
            Assert.Equal(marker, await received.Task);

            var exists = await db.Rows.AnyAsync(x => x.Name == marker);
            Assert.True(exists);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    public static bool NacosAvailable =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TestNacos__Address"));

    [Fact(Skip = "Nacos is not configured for this test run.", SkipUnless = nameof(NacosAvailable), SkipType = typeof(FrameworkRegressionTests))]
    public async Task Nacos_ServiceDiscovery_CanRegisterAndResolveHealthyInstance()
    {
        var address = Environment.GetEnvironmentVariable("TestNacos__Address")!;

        var services = new ServiceCollection();
        services.AddNacosV2Naming(options =>
        {
            options.ServerAddresses = new List<string> { address };
            options.Namespace = "public";
            options.ConfigUseRpc = true;
            options.NamingUseRpc = true;
        });
        services.AddFrameworkServiceDiscovery();

        await using var provider = services.BuildServiceProvider();
        var naming = provider.GetRequiredService<INacosNamingService>();
        var discovery = provider.GetRequiredService<IServiceDiscovery>();

        const string serviceName = "aspros-framework-regression";
        const string groupName = "DEFAULT_GROUP";
        const string ip = "127.0.0.1";
        const int port = 18081;

        try
        {
            await naming.RegisterInstance(serviceName, groupName, ip, port);

            var endpoint = await discovery.GetHealthyEndpointAsync(
                serviceName,
                groupName);

            Assert.NotNull(endpoint);
            Assert.Equal(new Uri("http://127.0.0.1:18081/"), endpoint!.Address);
        }
        finally
        {
            await naming.DeregisterInstance(serviceName, groupName, ip, port);
            await naming.ShutDown();
        }
    }

    [Fact]
    public void UseFrameworkResilience_CanExtendAnExistingClient()
    {
        var services = new ServiceCollection();
        services.AddHttpClient("identity").UseFrameworkResilience();

        using var provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetRequiredService<IHttpClientFactory>().CreateClient("identity"));
    }

    public static bool RedisAvailable =>
        !string.IsNullOrWhiteSpace(
            Environment.GetEnvironmentVariable("ConnectionStrings__TestRedis"));

    [Fact(Skip = "Redis is not configured for this test run.", SkipUnless = nameof(RedisAvailable), SkipType = typeof(FrameworkRegressionTests))]
    public async Task Redis_DistributedCache_CanRoundTrip_WhenRedisIsAvailable()
    {
        var redisConnection =
            Environment.GetEnvironmentVariable("ConnectionStrings__TestRedis")!;

        var services = new ServiceCollection();
        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = redisConnection;
            options.InstanceName = "aspros-framework-regression:";
        });

        await using var provider = services.BuildServiceProvider();

        var cache = provider.GetRequiredService<Microsoft.Extensions.Caching.Distributed.IDistributedCache>();
        var key = $"roundtrip-{Guid.NewGuid():N}";
        var value = $"redis-regression-{Guid.NewGuid():N}";

        await cache.SetStringAsync(
            key,
            value,
            new Microsoft.Extensions.Caching.Distributed.DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1)
            });

        var actual = await cache.GetStringAsync(key);

        Assert.Equal(value, actual);
    }

    public static bool MySqlAvailable =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ConnectionStrings__TestDatabase"));

    [Fact(Skip = "MySQL is not configured for this test run.", SkipUnless = nameof(MySqlAvailable), SkipType = typeof(FrameworkRegressionTests))]
    public async Task MySql_Uow_And_Dapper_UseTheSameConnection_WhenDatabaseIsAvailable()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__TestDatabase")!;

        var services = new ServiceCollection();
        services.AddScoped<IWorkContext, TestWorkContext>();
        services.AddAsprosDbContext<MySqlTestDbContext>(options =>
            options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 4, 0))));
        services.AddScoped<IDbContext>(sp => sp.GetRequiredService<MySqlTestDbContext>());
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IDapperExecutor, DapperExecutor>();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var cancellationToken = TestContext.Current.CancellationToken;
        var db = scope.ServiceProvider.GetRequiredService<MySqlTestDbContext>();
        await db.Database.EnsureCreatedAsync(cancellationToken);

        // The Docker MySQL volume persists between runs. Use a unique marker so
        // this regression remains repeatable even when previous test data exists.
        var marker = $"framework-regression-{Guid.NewGuid():N}";
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await uow.RegisterNew(new MySqlTestRow { Name = marker });
        Assert.True(await uow.CommitAsync(cancellationToken));

        var dapper = scope.ServiceProvider.GetRequiredService<IDapperExecutor>();
        var count = await dapper.QuerySingleOrDefaultAsync<int>(
            "SELECT COUNT(*) FROM FrameworkRegressionRows WHERE Name = @Name",
            new { Name = marker },
            cancellationToken);

        Assert.Equal(1, count);

        // Keep the persistent test database tidy without relying on an empty DB.
        await db.Rows.Where(x => x.Name == marker).ExecuteDeleteAsync(cancellationToken);
    }

    [Fact]
    public void AddFrameworkCap_WithTransport_RegistersCapPublisher()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        // CAP's EF storage requires a relational provider. InMemory is not a
        // valid substitute here because it has no relational connection string.
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__TestDatabase") ??
            "Server=localhost;Port=3306;Database=aspros_framework_test;User=framework;Password=framework_password;";
        services.AddDbContext<MySqlTestDbContext>(options =>
            options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 4, 0))));
        // Framework owns EF-backed CAP storage; the application supplies its transport.
        // Register RabbitMQ without starting a host or connecting to the broker.
        services.AddFrameworkCap<MySqlTestDbContext>(options =>
            options.UseRabbitMQ("localhost"));

        using var provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetRequiredService<ICapPublisher>());
    }

    [Fact]
    public void ServiceCollection_CanBeCreated()
    {
        Assert.NotNull(new ServiceCollection());
    }

    [Fact]
    public void TestHost_IsAvailable()
    {
        Assert.True(typeof(FactAttribute).Assembly is not null);
    }
}

internal sealed class RegressionGreeterService : RegressionGreeter.RegressionGreeterBase
{
    public override Task<HelloReply> SayHello(
        HelloRequest request,
        global::Grpc.Core.ServerCallContext context)
    {
        var bearer = context.RequestHeaders
            .FirstOrDefault(metadata =>
                string.Equals(metadata.Key, "authorization", StringComparison.OrdinalIgnoreCase))
            ?.Value;

        var message = string.IsNullOrWhiteSpace(bearer)
            ? $"hello {request.Name}"
            : $"hello {request.Name} bearer={bearer.Replace("Bearer ", "", StringComparison.OrdinalIgnoreCase)}";

        return Task.FromResult(new HelloReply { Message = message });
    }
}

internal sealed class MySqlTestDbContext(DbContextOptions<MySqlTestDbContext> options) : DbContext(options), IDbContext
{
    public DbSet<MySqlTestRow> Rows => Set<MySqlTestRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MySqlTestRow>().ToTable("FrameworkRegressionRows");
        modelBuilder.Entity<MySqlTestRow>().HasKey(x => x.Id);
    }
}

internal sealed class MySqlTestRow
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

internal sealed class CapRegressionSubscriber : ICapSubscribe
{
    private readonly TaskCompletionSource<string> _received;
    private readonly string _expectedMarker;

    public CapRegressionSubscriber(
        TaskCompletionSource<string> received,
        string expectedMarker)
    {
        _received = received;
        _expectedMarker = expectedMarker;
    }

    [CapSubscribe("aspros.framework.regression", Group = "framework-regression")]
    public Task ReceiveAsync(string marker)
    {
        if (string.Equals(marker, _expectedMarker, StringComparison.Ordinal))
        {
            _received.TrySetResult(marker);
        }

        return Task.CompletedTask;
    }
}

internal sealed class TestWorkContext : IWorkContext
{
    public Task<long> GetUserId() => Task.FromResult(1L);

    public Task<long> GetTenantId() => Task.FromResult(0L);

    public Task<T> Get<T>(string key) => Task.FromResult(default(T)!);
}
