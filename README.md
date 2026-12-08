# Aspros Basic Framework

> **Release candidate:** `2.0.0-rc.1` targeting `.NET 10`. The intended stable 2.0.0 scope contains five Framework libraries; the database migration CLI is explicitly deferred to a later release. Current hardening evidence includes successful Category API CAP/ClickHouse validation, a passing standalone Framework Generic Host CAP test, a passing RC NuGet package-consumer check, and a complete 62-test integration run with 62 passed, 0 failed and 0 skipped, including Redis and Nacos. The Framework Release build completed successfully with 41 warnings; 41 warnings are concentrated in `RsaHelper.cs` (nullable API/input validation), `RewriteQueryStringMiddleware.cs` (nullable collection annotation), and `ModelBuilderExtensions.cs` (obsolete EF Core query-filter API). Triage/fix remains before release. The Category API solution result still needs explicit confirmation from its project output. The five-library stable `2.0.0` NuGet package consumer has passed, the run explicitly used `FRAMEWORK_PACKAGE_VERSION=2.0.0` and passed all consumer checks. Docker Compose is for infrastructure and sample API runtime, not a test runner. Migration is explicitly excluded.

面向 .NET 10 的轻量级业务基础框架，保持“少而够用”的工程边界。

升级决策、消费者迁移步骤和验收门槛：
- [REFACTORING_PLAN.md](REFACTORING_PLAN.md)
- [中文升级与重构计划](docs/REFACTORING_PLAN.zh-CN.md)

## 当前定位

框架保持“少而够用”：

- Domain 只承载领域模型、仓储契约和最小抽象，不依赖 Infrastructure。2.0.0 提供实用型 DDD 基础能力；完整 DDD Kernel 留待后续版本。
- Infrastructure 负责 EF Core、Dapper、HTTP、gRPC、缓存、消息和运行时集成。
- EF Core 作为默认持久化方案；Dapper 用于复杂 SQL、报表和特殊性能场景。
- UnitOfWork 默认不强制事务；需要多个写操作原子提交时再显式开启事务。
- IEvent 是可选的进程内事件机制，不提供可靠投递；跨服务最终一致性优先使用 MQ / CAP / MassTransit 等持久化消息方案。
- gRPC 提供统一的 Server Hosting 与 ClientFactory 注册入口，业务服务仍自己维护 proto 和具体 RPC 契约。
- 自动注入支持显式程序集扫描，并保留 AutoInject() 兼容入口。

## 项目结构

| 项目 | 职责 |
| --- | --- |
| Aspros.Base.Framework.Abstractions | DI 标记、事件等最小通用契约 |
| Aspros.Base.Framework.Domain | Entity、Aggregate Root、Repository 契约 |
| Aspros.Base.Framework.Infrastructure | EF Core、Dapper、UoW、Web API、gRPC、缓存、消息等基础设施 |
| Aspros.Base.Framework.Algorithms | 通用向量/集合相似度与多路排序融合算法 |
| Aspros.Base.Framework.ClickHouse | 可选 ClickHouse 客户端与健康检查集成 |
| Aspros.Basic.Framework.Tools | 数据库迁移 .NET CLI 工具（不纳入 2.0.0 稳定版） |

依赖方向：

    Abstractions <- Domain <- Infrastructure

业务服务再依赖 Domain / Infrastructure；Domain 不再反向依赖 Infrastructure。
Algorithms 与 ClickHouse 是可选的独立能力项目，不加入 Domain / Infrastructure 的核心依赖链；业务服务按需显式引用。

## gRPC

服务端：

    builder.Services.AddFrameworkGrpc();
    app.MapFrameworkGrpcService<YourGrpcService>();

客户端：

    builder.Services.AddFrameworkGrpcClient<YourGrpc.YourGrpcClient>(
        new Uri("https://service-address"));

业务服务保留自己的 proto，框架只负责统一宿主和客户端基础能力。

## Dapper

EF Core 仍是默认路径；复杂 SQL 查询可以注入 IDapperExecutor。该接口只公开查询方法，不提供 INSERT / UPDATE / DELETE 命令入口；业务写入通过 EF Core、Repository 和 UnitOfWork 完成。若需要真正的只读安全边界，还应使用只读数据库账号，不能仅依赖 API 方法名称。

    public sealed class ReportService(IDapperExecutor dapper)
    {
        public Task<IEnumerable<UserRow>> QueryAsync(
            CancellationToken cancellationToken) =>
            dapper.QueryAsync<UserRow>(
                "select id, name from user where is_deleted = 0",
                cancellationToken: cancellationToken);
    }

开启事务后，Dapper 会复用当前 UnitOfWork 的数据库事务。

## UnitOfWork

普通单表或单次 SaveChanges 业务：

    await unitOfWork.RegisterNew(entity);
    await unitOfWork.CommitAsync();

需要显式原子事务时：

    unitOfWork.BeginTransaction();

    await unitOfWork.RegisterDirty(first);
    await unitOfWork.RegisterDirty(second);

    await unitOfWork.CommitAsync();

框架不再在 RegisterNew/RegisterDirty/RegisterDeleted 内部偷偷 SaveChanges，也不再主动关闭或 Dispose EF Core 管理的 DbConnection。

使用外部事务时，事务必须已经属于同一个 DbContext。UnitOfWork 的 `CommitAsync` 只把变更写入该事务，不会替外部调用方提交或释放它；外部事务的回滚也必须由其所有者执行。
已由 Repository 查询得到并处于跟踪状态的实体，`RegisterDirty` 会保留 EF Core 的属性级变更，不会强制把整行所有字段标记为修改。传入游离实体时则按完整对象更新处理，不应使用只含部分字段的 DTO 直接调用。

## 事件

IEvent / IEventHandler 是可选的进程内事件机制。

    await eventBus.PublishAsync(new SomethingChangedEvent(...));

它不承担 MQ 的可靠投递、重试和持久化职责。需要跨服务最终一致性时，应使用当前业务环境中的 MQ / CAP / MassTransit 能力。

## Redis Cache

框架不另外包装 `IDistributedCache`。业务服务直接使用 .NET 提供的 Redis Provider：

```csharp
var redisConnection = builder.Configuration.GetConnectionString("Redis")
    ?? throw new InvalidOperationException("Redis connection string is required.");

builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = redisConnection;
    options.InstanceName = "my-service:";
});
```

业务服务注入 `IDistributedCache` 后即可使用 `GetStringAsync` / `SetStringAsync`。缓存 Key、TTL 和一致性策略仍由业务服务决定；`AddAsprosFramework` 不会隐式连接 Redis。

## 通用排序与推荐基础能力

`Aspros.Base.Framework.Algorithms` 提供与业务对象、存储和模型无关的算法能力：

- 向量点积、余弦相似度和欧氏距离；
- 集合 Jaccard 相似度；
- 多路排序融合（Weighted Reciprocal Rank Fusion）。

推荐业务可以分别生成个性化、热门、质量、地域或运营策略排序，再用 RRF 合并候选列表：

```csharp
var ranked = RankingAlgorithms.ReciprocalRankFusion(
    [
        new RankingSource<Product>("personalized", personalizedProducts),
        new RankingSource<Product>("popular", popularProducts, Weight: 0.5)
    ],
    product => product.Id);
```

RRF 使用各来源中的相对名次，而不是直接比较来源的原始分数。返回的 `Score` 是融合分数，不是概率，也不保证位于 `[0, 1]`。同一来源内重复的业务键只按第一次出现的位置计分，同分时保留稳定的首次出现顺序。

业务服务负责候选召回、权限/租户隔离、业务资格过滤、特征生成和个性化模型。Framework 不内置商品、商家、内容等对象模型，也不预设质量、热度、新鲜度等固定评分字段。ClickHouse、Redis 和 MQ 由业务服务按需组合；算法项目不依赖这些基础设施。

这是可组合的算法基础，不是完整的推荐平台；召回策略、模型训练、在线实验和业务约束仍由具体产品负责。

## 自动注入

推荐显式指定扫描程序集：

    builder.Services.AddAutoInject(
        typeof(SomeApplicationService).Assembly);

兼容旧项目：

    builder.Services.AutoInject();

自动注入不会覆盖已有显式注册，并会自动发现 IEventHandler<T> 与 MediatR 请求程序集。

## Core 示例

- samples/Framework.Core.Contracts/core.proto：业务 RPC 契约。
- samples/Framework.Core.Provider：gRPC Provider。
- samples/Framework.Core.Consumer：调用 Provider 的 HTTP Web API。

Provider 使用 HTTP/2 gRPC（http://localhost:7041），并通过 http://localhost:8080/health 提供 HTTP 健康检查。Consumer 通过 http://localhost:7141 暴露 HTTP API，并通过框架注册的 gRPC ClientFactory 调用 Provider。

## 典型业务流

    Controller -> Application/Service -> Repository -> Db
                             |
                             +-> optional in-process event
                             |
                             +-> durable MQ / CAP / MassTransit

当前代码基线为 .NET 10；框架本身保持业务无关，EF Core 10 作为默认 ORM 基线，MySQL 迁移夹具使用 Oracle MySQL EF Core 10 Provider。

## 本地 API Smoke Test

先启动 Provider：

    dotnet run --project samples/Framework.Core.Provider

再启动 Consumer：

    dotnet run --project samples/Framework.Core.Consumer

直接调用 Consumer HTTP API：

    curl "http://localhost:7141/core/ping?message=hello"

Provider 健康检查地址为 http://localhost:8080/health，gRPC 地址为 http://localhost:7041。可在 Rider 或 Visual Studio 中打开 samples/Framework.Core.Consumer/SmokeTests.http 执行示例请求。

## Service Discovery

When Nacos is already configured by the application, the framework can expose a small service-discovery abstraction:

    builder.Services.AddFrameworkServiceDiscovery();

    public sealed class TradeClient(IServiceDiscovery discovery)
    {
        public Task<ServiceEndpoint?> ResolveAsync(
            CancellationToken cancellationToken) =>
            discovery.GetHealthyEndpointAsync(
                "xr.trade",
                cancellationToken: cancellationToken);
    }

The framework returns a ServiceEndpoint containing the selected healthy instance address and metadata. Nacos remains an infrastructure detail. The current implementation uses the Nacos healthy-instance selector provided by the C# SDK.

## Permission validation

For applications that need endpoint permission validation:

    builder.Services.AddFrameworkPermissionValidation(options =>
    {
        options.ServiceName = "saas-system";
        options.GroupName = "DEFAULT_GROUP";
        options.ValidationPath = "/system/user.permission.valid";
    });

    app.UseFrameworkPermissionValidation();

Permission checks use a named `IHttpClientFactory` client with the Framework standard HTTP resilience pipeline. They fail closed: an unavailable permission service returns 503 and a denied permission returns 403. Caller cancellation is propagated.

## One-line runtime registration

Most business services can start with:

    builder.Services.AddAsprosFramework(
        typeof(SomeApplicationService).Assembly,
        typeof(SomeRepository).Assembly);

This registers the common runtime services: HttpContextAccessor, WorkContext, UnitOfWork, DapperExecutor and in-process EventBus, then scans the supplied business assemblies with AddAutoInject.

Feature integrations remain explicit:

    builder.Services.AddFrameworkGrpc();
    builder.Services.AddFrameworkServiceDiscovery();
    builder.Services.AddFrameworkPermissionValidation();

For service-to-service gRPC calls made from inside another gRPC handler, call-context propagation can be enabled explicitly:

    builder.Services
        .AddFrameworkGrpcClient<YourGrpc.YourGrpcClient>(
            new Uri("https://service-address"))
        .PropagateGrpcCallContext();

This propagates the parent gRPC deadline and cancellation context. For clients that are also used outside a gRPC call context, pass true to suppressMissingContextErrors when appropriate.

## Microservice reliability

The Framework now exposes opt-in foundations for common microservice reliability concerns:

- CAP registration for durable messaging with the business DbContext.
- Standard outbound HTTP resilience: timeout, retry, circuit breaker and concurrency limiting.
- ASP.NET Core inbound rate limiting.
- Separate liveness/readiness health endpoints.
- Explicit guidance for idempotency, distributed locks, cascading-failure protection and Saga/compensation boundaries.

These capabilities are intentionally not enabled by `AddAsprosFramework`. Business services choose their policies.

See:
- `docs/Microservice-Reliability.md`
- `docs/Microservice-Reliability.zh-CN.md`


## External Package Consumer Sample

samples/Framework.Core.Api remains as a standalone .NET 10 package-consumer example that consumes all five Framework library packages through PackageReference. It is not part of the active Docker environment workflow. The current runnable Docker API path is the Core Provider/Consumer pair described above.

## Database Code First / Migration

Database schema generation follows the standard EF Core Code First path: Entity/Aggregate → explicit mapping → DbContext → Migration → SQL.

数据库生成遵循标准 EF Core Code First：Entity/Aggregate → 显式 Mapping → DbContext → Migration → SQL。

The migration CLI project `Aspros.Basic.Framework.Tools` is retained in the repository but is **not included in the stable 2.0.0 package set**. Its packaging, installation instructions and migration behavior will be documented with its own future release after the migration acceptance scope is completed. Do not install or depend on this tool as part of the 2.0.0 stable release.

For the current RC, validate the five library packages from the local package feed with:

    bash scripts/verify-packaged-consumer.sh

When preparing the stable package, run the same gate with the release version:

    FRAMEWORK_PACKAGE_VERSION=2.0.0 bash scripts/verify-packaged-consumer.sh

See `docs/Database-CodeFirst-Migration-Roadmap.md` and its Chinese counterpart.

## Docker API Environment

The active Docker workflow starts MySQL, Redis, RabbitMQ, Nacos and ClickHouse together with the Core Provider and Consumer APIs:

    docker compose -f dev-environment/docker-compose.yml --profile infra --profile api up -d --build

Then call the HTTP APIs:

    curl http://localhost:7141/health
    curl "http://localhost:7141/core/ping?message=hello"

The complete port map, credentials, logs and shutdown commands are maintained in dev-environment/README.zh-CN.md and dev-environment/README.md.

Framework IntegrationTests run directly on the host with `dotnet test`; Docker Compose only starts infrastructure and sample APIs. The retired Docker test runners are not part of the current workflow. Migration regression is explicitly excluded from this release decision. Current evidence is maintained in `docs/Final-Regression-Matrix.md`.

## 2.0.0-rc.1 Migration note

`BasicEntity.Status` now uses `Aspros.Base.Framework.Domain.ValueObjects.EntityStatus` instead of the root-namespace `Status` enum. This avoids collisions with business-owned status models; update explicit enum references when moving to this package line.

## Business Services

The `services/` directory contains deployable business services and is kept separate from `samples/` (framework examples). Each service owns its solution and runtime entry point.

The first service scaffold is [Xr.Category](services/Xr.Category/README.md). It uses the four-layer structure and the current Framework source projects. The service has its own solution and is not added to the Framework solution.
