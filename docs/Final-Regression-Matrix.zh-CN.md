# Framework 正式发布回归矩阵

本文档跟踪 `release/v2.0.0-hardening` 相对于 `2.0.0-rc.1` 基线的最终验收证据，取代已经退役的 Docker 回归 Runner 命令。当前 Compose 环境用于本地基础设施和示例 API 运行，不承担 xUnit 回归执行职责。

## 发布门槛汇总

| 验收项 | 结果 | 说明 |
|---|---|---|
| Framework Solution Release 构建 | 成功（有警告） | 用户提供的构建结果成功，报告 41 条警告；41 条警告集中在 `RsaHelper.cs`（Nullable/API 输入校验）、`RewriteQueryStringMiddleware.cs`（集合 Nullable 注解）和 `ModelBuilderExtensions.cs`（EF Core 过时查询过滤器 API）；发布前仍需处理。 |
| Category API Release 构建 | PASS | `dotnet build ./services/Xr.Category/Xr.Category.sln -c Release` 成功，`Xr.Category.Api` 已生成 Release 程序集。 |
| IntegrationTests | PASS | 最近一次用户提供结果：62 项全部通过，0 失败、0 跳过，耗时 10.456 秒。 |
| Redis / MySQL / Nacos 集成测试 | PASS | 本轮完整 62 项测试包含 Redis 两项和 Nacos 服务发现一项，全部实际执行且无跳过。 |
| Category API CAP 业务验证 | PASS | 通过真实 API 使用 RabbitMQ、MySQL 和 CAP EF Storage，验证提交、回滚、重试、重复投递和幂等收据。 |
| HTTP resilience 针对性回归 | RC 历史通过 | RC 基线的 8 项针对性测试通过；收尾分支最终回归仍需确认。 |
| Dapper 只读契约 | PASS | 收尾分支完整集成测试 0 失败；Dapper 回归已包含在本轮执行中，验证共享 UoW 内的数据可见性及回滚行为。 |
| ClickHouse CAP 摄取 | PASS | 用户提供的 Category API 验证返回 `passed=true`：重试投递 2 次 / 成功写入 1 次；重复投递 2 次 / 成功写入 2 次；物理行 3 条 / 逻辑事件 ID 2 个（`uniqExact(event_id)`）。该结果验证 CAP 到 ClickHouse 摄取链路，不等同于单独验证所有直接端点。 |
| Framework 独立 Generic Host CAP 测试 | PASS | 用户提供的独立测试结果：1 项、1 通过、0 失败、0 跳过；最近一次完整集成测试也未跳过该项。 |
| 独立 NuGet 消费者（RC 和稳定版） | PASS（待确认版本参数） | RC 验证此前已通过。本轮用户提供的脚本结果也通过：五个类库打包，独立消费者 Restore、Build、启动成功，`/health` 和 `/framework` 检查通过。本次命令明确使用 `FRAMEWORK_PACKAGE_VERSION=2.0.0`，全部消费者检查通过。 |
| Migration 回归 | 排除 | 按明确发布决策排除，不宣称通过。 |

## IntegrationTests 结果

最近一次用户提供的完整 Release 集成测试结果：

```text
总计：62
失败：0
成功：62
跳过：0
耗时：10.456 秒
```

Redis 两项、Nacos 服务发现一项以及独立 Generic Host CAP 测试均在本轮实际执行，没有跳过。此前 Redis/Nacos 的测试覆盖缺口已由本轮结果关闭。

Category API CAP 到 ClickHouse 验证是另一条成功的真实业务链路。用户提供的状态响应为 `completed=true`、`passed=true`，重试投递 2 次 / 成功写入 1 次，重复投递 2 次 / 成功写入 2 次，物理行 3 条、逻辑事件 ID 2 个（`uniqExact(event_id)`）。这证明 CAP 到 ClickHouse 的摄取链路和事件级逻辑计数，不代表所有直接 ClickHouse API 路径都已单独验证。

## 独立 NuGet 消费者验收

用户提供的收尾分支验证已将五个 Framework 类库打包为 `2.0.0-rc.1`，完成独立消费者 Restore、Build、启动，并通过 `/health`、`/framework` 检查，覆盖 Framework DI、Algorithms 调用和 ClickHouse 程序集加载。RC 包消费者门槛为 PASS。稳定版准备阶段仍须使用 `FRAMEWORK_PACKAGE_VERSION=2.0.0` 再执行同一脚本。

## DDD 范围

2.0.0 发布当前实用型 DDD 基础能力（基础实体、聚合根/仓储契约，以及 EF Core / UnitOfWork 集成）。完整 DDD Kernel，包括更完整的 Value Object、领域事件生命周期和类型化领域异常抽象，留待后续版本，不作为 2.0.0 验收要求。

## 2.0.0 稳定包范围

2.0.0 稳定包严格包含五个类库：Abstractions、Domain、Infrastructure、Algorithms 和 ClickHouse。仓库中的 `Aspros.Basic.Framework.Tools` 项目继续保留，但不纳入稳定包。其 Migration 命令不属于 2.0.0 发布承诺，后续需要单独验收和发布。

## 环境边界

只有在需要时才启动本地基础设施和示例 API：

```bash
docker compose -f dev-environment/docker-compose.yml --profile infra --profile api up -d --build
```

当前 Compose profile 不替代 IntegrationTests 项目。旧的 `framework-test`、`provider-test`、`migration-test`、`full-regression` 服务以及旧包消费者 Runner 已有意从当前 Compose 环境移除，不应再使用它们的旧命令。

容器健康只证明进程及其健康检查端点可响应；API smoke request 只证明实际调用覆盖的路径。启动 MySQL、Redis、RabbitMQ、ClickHouse 或 Nacos，本身不代表 Framework 集成验证通过。

## 发布决策

独立 NuGet 消费门槛通过、CAP 测试已知缺口保留在发布记录中，并获得用户明确授权之前，不得提升 RC 到 `master`，也不得发布稳定版 `2.0.0`。Migration 按明确发布决策排除。
