# Framework 正式发布回归矩阵

本文档跟踪 `release/v2.0.0-hardening` 相对于 `2.0.0-rc.1` 基线的最终验收证据，取代已经退役的 Docker 回归 Runner 命令。当前 Compose 环境用于本地基础设施和示例 API 运行，不承担 xUnit 回归执行职责。

## 发布门槛汇总

| 验收项 | 结果 | 说明 |
|---|---|---|
| Framework Solution Release 构建 | 待收尾分支复验 | RC 历史构建通过；Dapper API 调整后必须重新构建。 |
| Category API Release 构建 | 待收尾分支复验 | RC 历史构建通过；需基于收尾分支重新构建。 |
| IntegrationTests | 待收尾分支复验 | RC 历史基线：62 项，61 通过、0 失败、1 跳过。Dapper 事务回归测试已调整，必须重新执行。 |
| Redis / MySQL / Nacos 集成测试 | PASS | 已连接本地基础设施并实际执行。 |
| Category API CAP 业务验证 | PASS | 通过真实 API 使用 RabbitMQ、MySQL 和 CAP EF Storage，验证提交、回滚、重试、重复投递和幂等收据。 |
| HTTP resilience 针对性回归 | RC 历史通过 | RC 基线的 8 项针对性测试通过；收尾分支最终回归仍需确认。 |
| Dapper 只读契约 | 待收尾分支复验 | 已移除公开的 ExecuteAsync 写入方法；回归测试改为验证 Dapper 在同一 UoW 事务内读取 EF 未提交数据，并验证回滚后数据不存在。 |
| ClickHouse 端到端写入/读取及 CAP 摄取 | 待最终手动验收 | 已有注册测试；Category 文档提供真实 Binary Insert、查询和 CAP 摄取端点，但本矩阵尚未记录本轮最终执行证据。 |
| Framework 独立 Generic Host CAP 测试 | 已知缺口 | 显式启用后等待 Subscriber 投递超时，不计为 PASS。 |
| 独立 NuGet 消费者 | 待收尾分支复验 | RC 历史验证覆盖六个候选产物和 CLI 安装；修订后的五类库专用脚本尚未在本分支执行。 |
| Migration 回归 | 排除 | 按明确发布决策排除，不宣称通过。 |

## IntegrationTests 结果

用户提供的 Release 测试结果：

```text
总计：62
失败：0
成功：61
跳过：1
```

唯一跳过的是 `Cap_RabbitMq_CanPublishAndConsumeWithEfStorage`。显式启用该独立 Generic Host 测试时，等待 Subscriber 投递超时。应将其保留为已知测试覆盖缺口。

Category API CAP 验证是另一条独立且成功的真实业务路径。结果为：提交业务记录 1 条、回滚业务记录 0 条；重试投递 2 次、收据 1 条；重复投递 2 次、收据 1 条；回滚消息没有产生收据。CAP 提供至少一次投递，业务幂等由应用负责。该结果不能证明 Framework 所有 Generic Host 注册方式都正常。

## 独立 NuGet 消费者验收

此前 RC 验收执行过旧版脚本，打包了六个候选产物并安装 CLI；该历史结果不等同于 2.0.0 稳定包验收，因为 CLI 现已明确排除。修订后的 `scripts/verify-packaged-consumer.sh` 只打包并验证五个 Framework 类库（Abstractions、Domain、Infrastructure、Algorithms、ClickHouse）。收尾分支上的新脚本尚未执行，因此最终独立消费者门槛目前为待验收。独立消费者仍会验证 `/health`、`/framework`、Framework DI、Algorithms 调用和 ClickHouse 程序集加载。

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
