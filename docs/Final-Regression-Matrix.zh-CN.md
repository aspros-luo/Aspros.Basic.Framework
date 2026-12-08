# Framework 2.0.0 正式发布回归矩阵

本文档记录已晋级 `master` 的 2.0.0 稳定版源代码及其发布验收证据。稳定版源码提交为 `da406fc0975afd0e328ce31d143513f57f280f3d`。当前 Compose 环境只负责本地基础设施和示例 API，不承担 xUnit 回归执行职责。

## 发布门槛汇总

| 验收项 | 结果 | 说明 |
|---|---|---|
| Framework Solution Release 构建 | PASS | 用户已在当前 hardening 分支完成 Release 构建，构建成功。 |
| Category API Release 构建 | PASS | 用户已在当前 hardening 分支完成 Category API Release 构建，构建成功。 |
| IntegrationTests 完整回归 | PASS | 用户确认当前分支完整集成测试全部通过；本记录不补写未在最终确认中提供的测试总数。 |
| Redis / MySQL / Nacos 集成测试 | PASS | 包含在当前完整集成测试验收中，用户确认全部通过。 |
| CAP 独立 Generic Host 回归 | PASS | 修正订阅者 DI 注册方式后，独立 CAP 回归测试通过；完整集成测试也通过。 |
| HTTP resilience 回归 | PASS | 当前完整集成测试通过；此前 8 项定向 resilience 回归亦有通过记录。 |
| Dapper 只读契约与 UoW 事务回归 | PASS | 当前完整集成测试通过；Dapper 对外仅提供查询 API，写入仍走 EF Core / Repository / UoW。 |
| Category API CAP 业务验证 | PASS | 真实 API 验证 CAP、RabbitMQ、MySQL、提交/回滚、重试、重复投递及幂等收据。 |
| ClickHouse CAP 摄取 | PASS（限定范围） | 用户提供的状态为 `passed=true`：重试投递 2 次 / 成功写入 1 次；重复投递 2 次 / 成功写入 2 次；物理行 3 条 / 逻辑事件 ID 2 个（`uniqExact(event_id)`）。证明 CAP 到 ClickHouse 摄取链路，不代表所有直接 ClickHouse API 路径均已单独验证。 |
| 稳定版 NuGet 独立消费者 | PASS | 五个 2.0.0 类库包均成功打包；独立消费者通过 NuGet 还原、Release 编译、启动，并验证 `/health` 与 `/framework`。 |
| Migration 回归 / CLI | 排除 | 按明确发布决策排除，不宣称通过；Tools CLI 不属于 2.0.0 稳定包。 |

## 完整集成测试

用户已确认当前 hardening 分支的完整集成测试全部通过。早期 62/62、0 跳过的结果属于上一轮基线；由于本轮新增了回归覆盖，本矩阵不把旧测试数量冒充为最新运行数量。

CAP 独立 Generic Host 测试此前因订阅者以 DI instance 方式注册而未被 CAP 消费者发现。现已改为 DI factory 注册，CAP 可以发现订阅者，独立测试通过。该修复只调整测试订阅者注册方式，没有修改 Framework CAP 生产代码，也没有通过放宽超时来掩盖问题。

## 独立 NuGet 消费者验收

用户在当前 hardening 分支执行：

```bash
FRAMEWORK_PACKAGE_VERSION=2.0.0 bash scripts/verify-packaged-consumer.sh
```

验收结果：

- Abstractions、Domain、Infrastructure、Algorithms、ClickHouse 五个稳定版 `2.0.0` 包全部成功打包。
- 独立消费者使用 NuGet `PackageReference`，没有通过 `ProjectReference` 绕过包边界。
- 独立消费者 Restore、Release Build 和启动全部成功。
- `/health` 返回 `status=ok`，框架标识为 `Aspros.Basic.Framework`。
- `/framework` 成功解析 `WorkContext`，算法验证返回 `algorithmRank=1`，并成功加载 ClickHouse 程序集。

该结果验证五个稳定包可以被独立 .NET 10 应用消费。Migration CLI 不在脚本打包范围内，也不属于本次稳定版交付。

## DDD 与稳定包范围

2.0.0 提供实用型 DDD 基础能力：基础实体、聚合根/仓储契约，以及 EF Core / UnitOfWork 集成。完整 DDD Kernel、更完整的 Value Object、领域事件生命周期和类型化领域异常抽象留待后续版本。

稳定包严格包含五个类库：Abstractions、Domain、Infrastructure、Algorithms 和 ClickHouse。仓库中的 `Aspros.Basic.Framework.Tools` 保留，但不纳入 2.0.0 稳定包。

## 明确未纳入本次验收的内容

- Migration CLI 与数据库迁移回归。
- AI/RAG 功能。
- 完整 DDD Kernel。
- 对所有 ClickHouse 直接读写端点的独立端到端覆盖。

这些项目不应被描述为本次发布已验收的能力。

## 发布决策

Framework / Category Release 构建、完整集成测试和稳定版五包独立消费者门槛，均已由用户在 hardening 源码线上确认通过；该源码现已晋级 `master`。发布范围和已知排除项如上。

**源码晋级状态：** 已完成。`master` 与 `release/v2.0.0-hardening` 在晋级时指向同一提交 `da406fc0975afd0e328ce31d143513f57f280f3d`。

**分发状态：** GitHub `v2.0.0` 标签 / Release 与 NuGet.org 五包发布仍待执行并核验。本矩阵中的独立消费者测试使用本地打包产物，不等同于 NuGet.org 已发布。