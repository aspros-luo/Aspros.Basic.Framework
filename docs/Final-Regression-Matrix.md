# Framework Release Regression Matrix

This matrix tracks the `release/v2.0.0-hardening` branch against the `2.0.0-rc.1` baseline. It supersedes the retired Docker regression-runner instructions. The Compose environment is for local infrastructure and sample API runtime, not an xUnit runner.

## Release gate summary

| Gate | Result | Notes |
|---|---|---|
| Framework solution Release build | PASS WITH WARNINGS | `Aspros.Base.Framework.sln` Release build completed successfully. The 41 warnings are concentrated in `RsaHelper.cs` (nullable input/parameter handling), `RewriteQueryStringMiddleware.cs` (nullable collection annotation), and `ModelBuilderExtensions.cs` (obsolete EF Core query-filter API); they remain a pre-release hardening item. |
| Category API Release build | PASS | `dotnet build ./services/Xr.Category/Xr.Category.sln -c Release` completed successfully; `Xr.Category.Api` produced its Release assembly. |
| IntegrationTests | PASS | Latest user-provided run: 62 total, 62 passed, 0 failed, 0 skipped, duration 10.456 seconds. |
| Redis / MySQL / Nacos integration tests | PASS | The full 62-test run included Redis (2) and Nacos (1) integration tests; none were skipped. |
| Category API CAP business validation | PASS | Commit, rollback, retry, duplicate delivery and idempotent receipt verified through the real API using RabbitMQ, MySQL and CAP EF Storage. |
| HTTP resilience targeted regression | PREVIOUS RC PASS | Eight targeted tests passed on the RC baseline; the hardening branch must retain this result in its final regression run. |
| Dapper read-only contract | PASS | The hardening-branch full integration run completed with 0 failures; the Dapper regression is included among the executed tests and verifies shared-UoW visibility and rollback. |
| ClickHouse CAP ingestion | PASS | User-provided Category API validation completed with `passed=true`: retry deliveries 2 / successful writes 1; duplicate deliveries 2 / successful writes 2; 3 physical rows / 2 logical event IDs (`uniqExact(event_id)`). This proves the CAP-to-ClickHouse ingestion path, not a separate direct-endpoint-only test. |
| Standalone Framework Generic Host CAP test | PASS | User-provided isolated run: 1 total, 1 passed, 0 failed, 0 skipped. The latest full integration run also did not skip this test. |
| Packaged NuGet consumer (RC and stable) | PASS | RC verification passed previously. The latest run explicitly used `FRAMEWORK_PACKAGE_VERSION=2.0.0`: all five stable packages were packed, the standalone consumer restored/built/launched, and `/health` plus `/framework` checks passed. |
| Migration regression | EXCLUDED | Explicitly excluded from this release gate; no PASS is claimed. |

## Integration test detail

The latest user-provided full Release integration run reported:

```text
Total: 62
Failed: 0
Passed: 62
Skipped: 0
Duration: 10.456 seconds
```

Redis (2 tests), Nacos service discovery (1 test), and the standalone Generic Host CAP test were all included without skips. This closes the previously missing Redis/Nacos integration evidence for this run.

The Category API CAP-to-ClickHouse validation is a separate successful real application-path test. The user-provided status response reported `completed=true`, `passed=true`, retry delivery attempts 2 / successful writes 1, duplicate delivery attempts 2 / successful writes 2, 3 physical rows and 2 logical event IDs using `uniqExact(event_id)`. This validates the CAP-to-ClickHouse ingestion path and event-level logical counting; it is not a separate proof of every direct ClickHouse API path.

## Packaged consumer validation

The user-provided hardening-branch verification packed all five Framework libraries at `2.0.0-rc.1`, restored and built the standalone consumer, started it, and passed `/health` and `/framework` checks including Framework DI, Algorithms execution and ClickHouse assembly loading. The RC package-consumer gate is PASS. The same script must still be run with `FRAMEWORK_PACKAGE_VERSION=2.0.0` as part of stable release preparation.

## DDD scope

The 2.0.0 release provides the current pragmatic DDD foundation (base entities, aggregate/repository contracts and EF Core / UnitOfWork integration). A complete DDD Kernel, including broader Value Object, domain-event lifecycle and typed domain-exception abstractions, is deferred to a later version and is not a 2.0.0 acceptance requirement.

## Stable package scope

The stable 2.0.0 package set contains exactly five libraries: Abstractions, Domain, Infrastructure, Algorithms and ClickHouse. `Aspros.Basic.Framework.Tools` remains in the repository but is excluded from the stable package set. Its Migration commands are not part of the 2.0.0 release promise and require a separate future acceptance and release.

## Environment boundary

Start the local infrastructure and sample APIs only when needed:

```bash
docker compose -f dev-environment/docker-compose.yml --profile infra --profile api up -d --build
```

The Compose profiles are not a replacement for the IntegrationTests project. The retired `framework-test`, `provider-test`, `migration-test`, `full-regression` services and old package-consumer runner are intentionally not part of the active Compose environment. Do not use their former commands.

Container health proves only that the process and configured health endpoint respond. API smoke requests prove only the paths actually exercised. Starting MySQL, Redis, RabbitMQ, ClickHouse or Nacos does not by itself verify Framework integration behavior.

## Release decision

Do not promote the RC to `master` or publish stable `2.0.0` until the required packaged-consumer gate is PASS, the known CAP test gap is retained in the release record, and the user explicitly authorizes promotion. Migration remains excluded by the explicit release decision.
