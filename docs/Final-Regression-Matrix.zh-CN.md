# Framework 正式发布回归矩阵

本文档跟踪 `release/v2.0.0-hardening` 相对于 `2.0.0-rc.1` 基线的最终验收证据，取代已经退役的 Docker 回归 Runner 命令。当前 Compose 环境用于本地基础设施和示例 API 运行，不承担 xUnit 回归执行职责。

## 发布门槛汇总

| 验收项 | 结果 | 说明 |
|---|---|---|
| Framework Solution Release 构建 | 待验收 | 尚无收尾分支最终 Release 构建结果。 |
| Category API Release 构建 | 待验收 | 尚无收尾分支最终 Release 构建结果。 |
| IntegrationTests | 部分通过 | 最近一次用户提供结果：62 项，59 通过、0 失败、3 跳过。跳过项为 Redis 两项和 Nacos 服务发现一项。 |
| Redis / MySQL / Nacos 集成测试 | 部分完成 | MySQL 相关测试已执行；最近一轮因未配置对应测试连接参数，Redis 两项和 Nacos 一项被跳过，尚不能标记通过。 |
| Category API CAP 业务验证 | PASS | 通过真实 API 使用 RabbitMQ、MySQL 和 CAP EF Storage，验证提交、回滚、重试、重复投递和幂等收据。 |
| HTTP resilience 针对性回归 | RC 历史通过 | RC 基线的 8 项针对性测试通过；收尾分支最终回归仍需确认。 |
| Dapper 只读契约 | 待收尾分支复验 | 已移除公开的 ExecuteAsync 写入方法；回归测试改为验证 Dapper 在同一 UoW 事务内读取 EF 未提交数据，并验证回滚后数据不存在。 |
| ClickHouse CAP 摄取 | PASS | 用户提供的 Category API 验证返回 `passed=true`：重试投递 2 次 / 成功写入 1 次；重复投递 2 次 / 成功写入 2 次；物理行 3 条 / 逻辑事件 ID 2 个（`uniqExact(event_id)`）。该结果验证 CAP 到 ClickHouse 摄取链路，不等同于单独验证所有直接端点。 |
| Framework 独立 Generic Host CAP 测试 | PASS | 用户提供的独立测试结果：1 项、1 通过、0 失败、0 跳过；最近一次完整集成测试也未跳过该项。 |
| 独立 NuGet 消费者（RC） | PASS | 用户提供的收尾分支验证已打包五个类库 `2.0.0-rc.1`，完成独立消费者 Restore、Build、启动及 HTTP/Framework API 检查。稳定版 `2.0.0` 验证仍待执行。 |
| Migration 回归 | 排除 | 按明确发布决策排除，不宣称通过。 |

## IntegrationTests 结果

最近一次用户提供的完整 Release 集成测试结果：

```text
总计：62
失败：0
成功：59
跳过：3
```

三项跳过分别为 `Redis_DistributedCache_CanRoundTrip_WhenRedisIsAvailable`、`RedisDistributedCache_CanWriteAndReadWhenRedisIsAvailable` 和 `Nacos_ServiceDiscovery_CanRegisterAndResolveHealthyInstance`。独立 Generic Host CAP 测试在该轮没有被跳过；用户另行提供的独立执行结果也为 1 项、1 通过、0 失败、0 跳过。必须配置 `ConnectionStrings__TestRedis` 和 `TestNacos__Address` 后重新执行，才能将 Redis/Nacos 集成标记为通过。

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
