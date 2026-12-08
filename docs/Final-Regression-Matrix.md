# Framework Release Regression Matrix

This document records the final acceptance evidence for `release/v2.0.0-hardening` before the stable 2.0.0 release. Docker Compose is used for local infrastructure and sample APIs, not as an xUnit runner.

## Release gate summary

| Gate | Result | Notes |
|---|---|---|
| Framework solution Release build | PASS | The user confirmed a successful Release build on the current hardening branch. |
| Category API Release build | PASS | The user confirmed a successful Category API Release build on the current hardening branch. |
| Full IntegrationTests suite | PASS | The user confirmed that the full integration suite on the current branch passed. This document does not invent a test count absent from the final confirmation. |
| Redis / MySQL / Nacos integration tests | PASS | Included in the current full integration-test acceptance; the user confirmed the suite passed. |
| Standalone Generic Host CAP regression | PASS | The isolated CAP regression passed after changing the test subscriber to DI factory registration; the full suite also passed. |
| HTTP resilience regression | PASS | The current full integration suite passed; eight focused resilience regressions also have prior passing evidence. |
| Dapper read-only contract and UoW transaction regression | PASS | The current full integration suite passed. Dapper exposes query APIs only; writes remain on EF Core / Repository / UnitOfWork. |
| Category API CAP business validation | PASS | Real API validation covered CAP, RabbitMQ, MySQL, commit/rollback, retry, duplicate delivery and idempotent receipts. |
| ClickHouse CAP ingestion | PASS (scoped) | User-provided status reported `passed=true`: retry deliveries 2 / successful writes 1; duplicate deliveries 2 / successful writes 2; 3 physical rows / 2 logical event IDs (`uniqExact(event_id)`). This proves CAP-to-ClickHouse ingestion, not every direct ClickHouse API path. |
| Stable NuGet standalone consumer | PASS | All five 2.0.0 library packages packed successfully; the standalone consumer restored, built in Release, started, and verified `/health` and `/framework`. |
| Migration regression / CLI | EXCLUDED | Explicitly excluded; no PASS is claimed. The Tools CLI is not part of the stable 2.0.0 package set. |

## Full integration tests

The user confirmed that the complete integration-test suite on the current hardening branch passed. The earlier 62/62, zero-skip result belongs to the previous baseline; because additional regression coverage was added afterward, this matrix does not present the old count as the latest run.

The standalone Generic Host CAP test previously failed to discover its subscriber because the test registered it as a DI instance. The registration now uses a DI factory, which CAP discovers; the isolated test passed. This correction changes only the test subscriber registration, not Framework CAP production code, and does not hide the issue by increasing the timeout.

## Packaged NuGet consumer

The user ran the following command on the current hardening branch:

```bash
FRAMEWORK_PACKAGE_VERSION=2.0.0 bash scripts/verify-packaged-consumer.sh
```

The result confirms:

- All five stable `2.0.0` packages (Abstractions, Domain, Infrastructure, Algorithms and ClickHouse) packed successfully.
- The standalone consumer references the packages through NuGet `PackageReference`, not `ProjectReference`.
- Restore, Release build and application startup all succeeded.
- `/health` returned `status=ok` and the `Aspros.Basic.Framework` framework identifier.
- `/framework` resolved `WorkContext`, returned `algorithmRank=1`, and loaded the ClickHouse assembly.

This verifies that the five stable packages can be consumed by an independent .NET 10 application. The Migration CLI is not packed by this script and is not part of this stable release.

## DDD and stable package scope

Version 2.0.0 provides a pragmatic DDD foundation: base entities, aggregate/repository contracts, and EF Core / UnitOfWork integration. A complete DDD Kernel, broader Value Object support, domain-event lifecycle and typed domain exceptions are deferred.

The stable package set contains exactly five libraries: Abstractions, Domain, Infrastructure, Algorithms and ClickHouse. `Aspros.Basic.Framework.Tools` remains in the repository but is excluded from stable 2.0.0.

## Explicitly outside this acceptance

- Migration CLI and database migration regression.
- AI/RAG capabilities.
- A complete DDD Kernel.
- Independent end-to-end coverage of every direct ClickHouse read/write endpoint.

These items must not be described as accepted deliverables for this release.

## Release decision

The user has confirmed that the Framework / Category Release builds, full integration-test suite and stable five-package standalone-consumer gate all passed on the current hardening branch. The release scope and exclusions are stated above.

**Promotion to `master`, creation of a stable GitHub Release, and publication to NuGet still require the user's explicit authorization.**