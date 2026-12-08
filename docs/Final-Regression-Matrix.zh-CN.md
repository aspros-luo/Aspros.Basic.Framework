# Framework 正式发布回归矩阵

本文档跟踪 `release/v2.0.0-hardening` 相对于 `2.0.0-rc.1` 基线的最终验收证据，取代已经退役的 Docker 回归 Runner 命令。当前 Compose 环境用于本地基础设施和示例 API 运行，不承担 xUnit 回归执行职责。

## 发布门槛汇总

| 验收项 | 结果 | 说明 |
|---|---|---|
| Framework Solution Release 构建 | 待重新验证 | 上一次构建成功但有 41 条警告。现已提交 RSA 必需值校验、查询字符串 Nullable 注解修正和 EF Core 10 命名过滤器保留修正；必须重新构建确认编译及警告变化。 |
| Category API Release 构建 | 待重新验证 | 上一次 Category API Release 构建成功并生成 Release 程序集；Framework 源码变更后需要重新执行。 |
| IntegrationTests | 待重新执行 | 上一次用户提供结果为 62/62 全部通过、无跳过。此后新增了 4 项针对性加固回归测试，需要在当前分支重新执行完整测试。 |
| Redis / MySQL / Nacos 集成测试 | 待重新执行 | 上一次 62 项测试包含 Redis 两项和 Nacos 一项且无跳过；当前源码的完整测试重跑后再保留此结论。 |
| Category API CAP 业务验证 | PASS | 通过真实 API 使用 RabbitMQ、MySQL 和 CAP EF Storage，验证提交、回滚、重试、重复投递和幂等收据。 |
| HTTP resilience 针对性回归 | RC 历史通过 | RC 基线的 8 项针对性测试通过；收尾分支最终回归仍需确认。 |
| Dapper 只读契约 | 历史通过 / 需重跑 | 上一次完整集成测试已验证共享 UoW 内的数据可见性及回滚；需要在当前源码的完整测试中再次确认。 |
| ClickHouse CAP 摄取 | PASS | 用户提供的 Category API 验证返回 `passed=true`：重试投递 2 次 / 成功写入 1 次；重复投递 2 次 / 成功写入 2 次；物理行 3 条 / 逻辑事件 ID 2 个（`uniqExact(event_id)`）。该结果验证 CAP 到 ClickHouse 摄取链路，不等同于单独验证所有直接端点。 |
| Framework 独立 Generic Host CAP 测试 | 历史通过 | 用户提供的独立测试结果为 1/1 通过，之前的完整集成测试也未跳过该项。本次加固没有修改 CAP 源码。 |
| 独立 NuGet 消费者（RC 和稳定版） | 历史通过 / 需重跑 | RC 与稳定版 `2.0.0` 消费者均在本轮 Infrastructure 修改前通过；需要重新打包并对更新后的源码分别执行消费者验证。 |
| Migration 回归 | 排除 | 按明确发布决策排除，不宣称通过。 |

## IntegrationTests 结果

最近一次（本轮加固修改之前）用户提供的完整 Release 集成测试结果：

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

此前用户提供的验证已将五个 Framework 类库打包为 `2.0.0-rc.1`，完成独立消费者 Restore、Build、启动，并通过 `/health`、`/framework` 检查；另一次明确使用 `FRAMEWORK_PACKAGE_VERSION=2.0.0` 的稳定版消费者也通过。两项结果均早于最新 Infrastructure 加固修改，因此发布前必须重新打包并重跑 RC 与稳定版消费者门槛。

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

当前源码的构建、完整集成测试、Category API 构建和独立 NuGet 消费门槛全部通过，并获得用户明确授权之前，不得提升 RC 到 `master`，也不得发布稳定版 `2.0.0`。Migration 按明确发布决策排除。
