# Framework Release Regression Matrix

This matrix tracks the `release/v2.0.0-hardening` branch against the `2.0.0-rc.1` baseline. It supersedes the retired Docker regression-runner instructions. The Compose environment is for local infrastructure and sample API runtime, not an xUnit runner.

## Release gate summary

| Gate | Result | Notes |
|---|---|---|
| Framework solution Release build | PENDING HARDENING RERUN | Previous RC build passed; rerun is required after the Dapper API change. |
| Category API Release build | PENDING HARDENING RERUN | Previous RC build passed; rerun against the hardening branch. |
| IntegrationTests | PENDING HARDENING RERUN | Previous RC baseline: 62 total, 61 passed, 0 failed, 1 skipped. The Dapper transaction regression was changed and must be rerun. |
| Redis / MySQL / Nacos integration tests | PASS | Executed against local infrastructure. |
| Category API CAP business validation | PASS | Commit, rollback, retry, duplicate delivery and idempotent receipt verified through the real API using RabbitMQ, MySQL and CAP EF Storage. |
| HTTP resilience targeted regression | PREVIOUS RC PASS | Eight targeted tests passed on the RC baseline; the hardening branch must retain this result in its final regression run. |
| Dapper read-only contract | PENDING HARDENING RERUN | The public ExecuteAsync write method was removed; the regression now verifies Dapper reads EF changes inside the shared UoW transaction and rollback removes them. |
| ClickHouse end-to-end write/read and CAP ingestion | PENDING FINAL MANUAL CHECK | Registration tests exist; Category documents real binary insert/query and CAP ingestion endpoints, but final-run evidence is not yet recorded in this matrix. |
| Standalone Framework Generic Host CAP test | KNOWN GAP | The opt-in test timed out waiting for subscriber delivery. It is not a PASS. |
| Packaged NuGet consumer | PENDING HARDENING RERUN | Historical RC verification covered six candidate artifacts and a CLI install; the revised five-library-only script has not yet run on this branch. |
| Migration regression | EXCLUDED | Explicitly excluded from this release gate; no PASS is claimed. |

## Integration test detail

The user-provided Release run reported:

```text
Total: 62
Failed: 0
Passed: 61
Skipped: 1
```

The only skipped test was `Cap_RabbitMq_CanPublishAndConsumeWithEfStorage`. When explicitly enabled, this standalone Generic Host test timed out while awaiting subscriber delivery. Keep this as a known test-coverage gap.

The Category API CAP validation is a separate and successful real application-path test. It verified one committed business row, zero rolled-back business rows, two retry delivery attempts with one receipt, two duplicate delivery attempts with one receipt, and no receipt for the rolled-back message. CAP provides at-least-once delivery; idempotency is the application's responsibility. This result does not prove every possible Framework Generic Host setup.

## Packaged consumer validation

The previous RC verification run packed six candidate artifacts and also installed the CLI tool; that historical result is not the stable 2.0.0 package acceptance because the CLI is now explicitly excluded. The revised `scripts/verify-packaged-consumer.sh` packs and validates only the five Framework libraries (Abstractions, Domain, Infrastructure, Algorithms and ClickHouse). This revised script has not yet been executed on the hardening branch, so the final packaged-consumer gate remains PENDING. The standalone consumer still validates `/health`, `/framework`, Framework DI, Algorithms execution and ClickHouse assembly loading.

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
