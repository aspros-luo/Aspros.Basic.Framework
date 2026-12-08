# .NET 10 正式发布候选与发布计划

## 发布分支与版本

- 当前验收分支：`release/v2.0.0-hardening`
- 目标稳定包版本：`2.0.0`
- 目标框架：`net10.0`
- 所有发布门槛通过并获得用户明确授权前，`master` 保持不变。
- 本次发布工作不新增、不触发 GitHub Actions。

当前稳定版准备范围包含五个 Framework 类库、集成基础设施、通用算法 / ClickHouse 能力、Category 参考 API，以及 HTTP resilience 改造。Migration CLI、AI/RAG 和完整 DDD Kernel 均不属于 2.0.0 范围。

## 必须保持的架构边界

- 依赖方向为 `Abstractions <- Domain <- Infrastructure`；Domain 不得依赖 Infrastructure。
- EF Core 是默认事务持久化路径；Dapper 是显式 SQL 场景下的可选路径，适用时应复用当前连接与事务。
- UnitOfWork 注册操作只暂存变更；`CommitAsync` 才负责持久化。多步骤原子操作显式使用事务。
- 进程内 / 领域事件不等于可靠跨服务消息传输；持久化消息和 Outbox 策略由业务应用负责选择。
- gRPC 辅助能力只负责传输接线；protobuf 契约归业务服务所有。
- 可选基础设施集成保持显式启用，不由基础注册方法隐式强制开启。
- 保留 xUnit v3 及兼容 Adapter：环境条件测试依赖 v3 的 `SkipUnless` / `SkipType`。

## 当前验收证据

| 验收项 | 状态 | 证据与边界 |
|---|---|---|
| Framework Solution Release 构建 | PASS | 用户确认当前 hardening 分支 Release 构建成功。 |
| Category API Release 构建 | PASS | 用户确认当前 hardening 分支 Category API Release 构建成功。 |
| IntegrationTests | PASS | 用户确认当前 hardening 分支完整集成测试全部通过；不推测未提供的最新测试数量。 |
| Redis / MySQL / Nacos 集成覆盖 | PASS | 包含在当前完整集成测试中，用户确认全部通过。 |
| Category API CAP 业务链路 | PASS | 真实 API 链路验证了事务提交、事务回滚、消息重试、重复投递和幂等收据，使用 RabbitMQ、MySQL 与 CAP EF Storage。 |
| HTTP resilience 回归 | PASS | 当前完整集成测试通过；此前 8 项定向重试、熔断和权限中间件测试也有通过记录。 |
| Dapper 只读契约 | PASS | 当前完整集成测试通过；Dapper 对外只提供查询 API，写入由 EF Core / Repository / UoW 承担。 |
| ClickHouse CAP 摄取 | PASS（限定范围） | 用户提供的 CAP 到 ClickHouse 业务验证通过，覆盖重试和重复投递；不代表所有直接 ClickHouse API 均已单独验证。 |
| Framework 独立 Generic Host CAP 回归 | PASS | 测试订阅者改为 CAP 可发现的 DI factory 注册后，独立回归测试通过；完整集成测试也通过。 |
| 稳定版 NuGet 独立消费者 | PASS | 五个 2.0.0 类库包全部打包成功，独立 PackageReference 消费者完成还原、Release 编译、启动及 /health、/framework 验证。 |
| Migration 回归 | 按发布决策排除 | 本次明确不作为发布门槛；这不代表 Migration 已通过。 |

只有真实执行并成功的命令或业务链路才可以标记为 PASS。静态检查、Docker 容器健康，以及使用 ProjectReference 的示例构建，都不能替代独立 NuGet 包消费验证。

## 必须完成的独立 NuGet 消费验证

在仓库根目录执行：

```bash
bash scripts/verify-packaged-consumer.sh
```

脚本会依次：
1. 以 Release 配置打包稳定版范围内的五个 Framework 类库：Abstractions、Domain、Infrastructure、Algorithms、ClickHouse。Migration CLI 不纳入 2.0.0 稳定版。
2. 检查 `Framework.Core.Api` 使用的是 `PackageReference`，而不是 `ProjectReference`。
3. 使用本地刚生成的包和 nuget.org 还原依赖，并使用全新的隔离 NuGet 全局缓存。
4. 编译独立 API 消费者。
5. 启动 API，检查 `/health` 和 `/framework`，验证 Framework DI、Algorithms 排序算法调用以及 ClickHouse 包程序集加载。
6. 本次不打包或安装 Migration CLI；该工具留待后续独立发布验收。

如果默认本地端口被占用，可以指定：

```bash
PACKAGED_CONSUMER_URL=http://127.0.0.1:17211 bash scripts/verify-packaged-consumer.sh
```

需要 .NET 10 SDK、curl，以及访问 nuget.org 下载第三方依赖的网络。脚本退出时会清理临时包目录、隔离 NuGet 缓存、构建输出和临时工具安装目录。

## 发布流程

1. 当前 hardening 分支的 Framework / Category Release 构建、完整 IntegrationTests 和稳定版五包 NuGet 独立消费者门槛均已由用户确认通过。
2. 将用户本地未跟踪文件排除在发布提交之外；特别是单独保留 `samples/Rag.KnowledgeBase.Api/`，不得因 AI/RAG 不属于 2.0.0 而误删或纳入本次发布。
3. 确保中英文最终回归矩阵、README 和发布说明与当前验收证据一致。
4. 只有获得用户明确授权后，才将已验收 hardening 分支快进提升到 `master`，并创建稳定版 `2.0.0` Release / NuGet 发布。
5. Migration 回归 / CLI、AI/RAG 和完整 DDD Kernel 均明确排除，不得写成已通过或已交付。

## DDD 范围

2.0.0 发布当前实用型 DDD 基础能力。完整 DDD Kernel（包括更完整的 Value Object、领域事件生命周期和类型化领域异常抽象）留待后续版本，不作为 2.0.0 发布门槛。

## 兼容性说明

公共类型 `BasicEntity.Status` 的枚举已迁移到 `Aspros.Base.Framework.Domain.ValueObjects.EntityStatus`。引用旧根命名空间枚举的消费者需要调整类型引用。.NET 10 是破坏性升级版本线；消费者应将核心 Abstractions、Domain、Infrastructure 三个包成组升级，并使用兼容 EF Core / ASP.NET Core 10 的依赖。Algorithms 和 ClickHouse 是独立可选包，按需引用。

## 明确排除项

- 本次发布决策排除 Migration 回归及 `Aspros.Basic.Framework.Tools` CLI 包。
- 不整体合并分叉的 DDD / Application Layer 重构。
- 不在应用启动时自动执行数据库迁移。
- 不强制引入 CQRS、Event Sourcing 或领域事件。
- 不新增、不触发 GitHub Actions。
- 未完成必需验证并获得明确授权前，不合并到 `master`，也不发布稳定包。
