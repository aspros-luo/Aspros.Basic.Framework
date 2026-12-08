# Framework Release Regression Matrix

This matrix tracks the `release/v2.0.0-hardening` branch against the `2.0.0-rc.1` baseline. It supersedes the retired Docker regression-runner instructions. The Compose environment is for local infrastructure and sample API runtime, not an xUnit runner.

## Release gate summary

| Gate | Result | Notes |
|---|---|---|
| Framework solution Release build | PENDING REVALIDATION | The previous build succeeded with 41 warnings. Targeted fixes are now committed for RSA required-value validation, nullable query-string annotations and EF Core 10 named-filter preservation. Rebuild is required to confirm warning reduction and compilation. |
| Category API Release build | PENDING REVALIDATION | The prior Category API Release build succeeded and produced its Release assembly; rerun after the Framework source changes. |
| IntegrationTests | PENDING RE-RUN | The previous user-provided run passed 62/62 with no skips. Four focused hardening regressions have since been added; rerun the full suite against the updated branch. |
| Redis / MySQL / Nacos integration tests | PENDING RE-RUN | The previous 62-test run included Redis (2) and Nacos (1) without skips; retain this evidence after the updated full-suite rerun. |
| Category API CAP business validation | PASS | Commit, rollback, retry, duplicate delivery and idempotent receipt verified through the real API using RabbitMQ, MySQL and CAP EF Storage. |
| HTTP resilience targeted regression | PREVIOUS RC PASS | Eight targeted tests passed on the RC baseline; the hardening branch must retain this result in its final regression run. |
| Dapper read-only contract | PASS | The hardening-branch full integration run completed with 0 failures; the Dapper regression is included among the executed tests and verifies shared-UoW visibility and rollback. |
| ClickHouse CAP ingestion | PASS | User-provided Category API validation completed with `passed=true`: retry deliveries 2 / successful writes 1; duplicate deliveries 2 / successful writes 2; 3 physical rows / 2 logical event IDs (`uniqExact(event_id)`). This proves the CAP-to-ClickHouse ingestion path, not a separate direct-endpoint-only test. |
| Standalone Framework Generic Host CAP test | PASS | User-provided isolated run: 1 total, 1 passed, 0 failed, 0 skipped. The latest full integration run also did not skip this test. |
| Packaged NuGet consumer (RC and stable) | PRIOR PASS / RERUN REQUIRED | Both RC and stable `2.0.0` consumers passed before the latest Infrastructure changes. Repack and rerun the standalone consumer against the updated source. |
| Migration regression | EXCLUDED | Explicitly excluded from this release gate; no PASS is claimed. |

## Integration test detail

The previous user-provided full Release integration run (before the latest hardening changes) reported:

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

The previous user-provided verification packed all five Framework libraries at `2.0.0-rc.1`, restored and built the standalone consumer, started it, and passed `/health` and `/framework` checks. A separate stable run explicitly used `FRAMEWORK_PACKAGE_VERSION=2.0.0` and also passed. Both results predate the latest Infrastructure hardening changes, so repack and rerun both package-consumer gates before release.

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
