# .NET 10 Release Candidate and Release Plan

## Release line

- Release candidate: `release/v2.0.0-rc.1`
- Package version: `2.0.0-rc.1`
- Target framework: `net10.0`
- `master` remains unchanged until all release gates are accepted and the user explicitly authorizes promotion.
- Do not add or trigger GitHub Actions as part of this release.

The RC includes the Framework packages, integration infrastructure, generic algorithms / ClickHouse support, the Category reference API, and the HTTP resilience migration.

## Architecture boundaries

- Dependency direction: `Abstractions <- Domain <- Infrastructure`; Domain must not depend on Infrastructure.
- EF Core is the default transactional persistence path. Dapper is an opt-in explicit-SQL path and should share the active connection / transaction when applicable.
- UnitOfWork registration stages changes; `CommitAsync` persists them. Multi-step atomic operations use explicit transactions.
- In-process/domain events are not a durable cross-service message transport. Applications own durable messaging and Outbox decisions.
- gRPC helpers provide transport plumbing; business services own protobuf contracts.
- Optional infrastructure integrations remain opt-in and must not be silently enabled by base registration.
- Keep xUnit v3 and its compatible adapter: environment-conditional tests depend on v3 `SkipUnless` / `SkipType`.

## Current acceptance evidence

| Gate | Status | Evidence / boundary |
|---|---|---|
| Framework solution Release build | PENDING HARDENING RERUN | Previous RC build passed; rerun after the Dapper API change. |
| Category API Release build | PENDING HARDENING RERUN | Previous RC build passed; rerun on the hardening branch. |
| IntegrationTests | PENDING HARDENING RERUN | Previous RC baseline: 62 total, 61 passed, 0 failed, 1 skipped; Dapper transaction regression changed. |
| Redis / MySQL / Nacos integration coverage | PASS | The corresponding tests ran in the configured local infrastructure environment. |
| Category API CAP business flow | PASS | Real API flow verified commit, rollback, retry, duplicate delivery and idempotent receipt behavior using RabbitMQ, MySQL and CAP EF Storage. |
| HTTP resilience regression | PREVIOUS RC PASS | Eight targeted retry, circuit-breaker and permission-middleware tests passed on the RC baseline. |
| Dapper read-only contract | PENDING HARDENING RERUN | The public write command was removed; its transaction regression now uses EF for writes and Dapper for reads. |
| ClickHouse end-to-end write/read and CAP ingestion | PENDING FINAL MANUAL CHECK | Category documents the real smoke and CAP ingestion paths; retain final execution evidence before promotion. |
| Standalone Framework Generic Host CAP regression | KNOWN GAP | The opt-in test timed out while awaiting subscriber delivery. It is not counted as passed. The Category API business flow above validates its actual application path but does not prove every Generic Host registration shape. |
| Packaged NuGet consumer | PASS | All six RC packages packed; five libraries restored and exercised by a standalone consumer; CLI tool installed and launched successfully. |
| Migration regression | EXCLUDED BY RELEASE DECISION | Deliberately excluded from this release gate; this is not a claim that migration behavior passed. |

A PASS means the command or business flow actually ran and succeeded. Static inspection, a Docker container being healthy, or a ProjectReference sample build is not a substitute for the packaged-consumer gate.

## Required packaged-consumer verification

Run from the repository root:

```bash
bash scripts/verify-packaged-consumer.sh
```

The script:
1. Packs the five stable-scope Framework libraries: Abstractions, Domain, Infrastructure, Algorithms and ClickHouse. The Migration CLI is excluded from stable 2.0.0.
2. Checks that `Framework.Core.Api` uses `PackageReference`, not `ProjectReference`.
3. Restores using the locally produced packages and nuget.org, with a fresh isolated global package cache.
4. Builds the standalone API.
5. Starts it and verifies `/health`, Framework DI resolution, an Algorithms ranking call and ClickHouse package assembly loading through `/framework`.
6. Does not pack or install the Migration CLI; that tool has a separate future release gate.

If the default local port is occupied, set `PACKAGED_CONSUMER_URL`, for example:

```bash
PACKAGED_CONSUMER_URL=http://127.0.0.1:17211 bash scripts/verify-packaged-consumer.sh
```

The script requires the .NET 10 SDK, curl and access to nuget.org for third-party dependencies. Its temporary package feed, isolated NuGet cache, build outputs and tool installation are removed on exit.

## Release procedure

1. Packaged-consumer gate completed successfully; retain its user-confirmed output as release evidence.
2. Re-check the RC branch head, working tree / user-local changes, Release builds, IntegrationTests summary and known gaps.
3. Review the final regression matrix and release notes for consistency with the evidence above.
4. Only after explicit user approval, promote the accepted RC to `master` and create the stable `2.0.0` release / package publication. Do not publish the RC packages as stable.
5. Keep the known Generic Host CAP test gap visible in release notes or the release record; do not delete its assertion or relabel its timeout as PASS.

## DDD scope

The 2.0.0 release provides the current pragmatic DDD foundation. A complete DDD Kernel (including broader Value Object, domain-event lifecycle and typed domain-exception abstractions) is deferred and is not a 2.0.0 release gate.

## Compatibility notes

The public `BasicEntity.Status` enum moved to `Aspros.Base.Framework.Domain.ValueObjects.EntityStatus`. Consumers referencing the old root-namespace enum must update that type reference. The .NET 10 target is a breaking package line; consumers should upgrade the core Abstractions, Domain and Infrastructure packages together and use EF Core / ASP.NET Core 10-compatible dependencies. Algorithms and ClickHouse are optional independent packages and can be added when those capabilities are needed.

## Explicitly out of scope

- Migration regression and the `Aspros.Basic.Framework.Tools` CLI package for this release decision.
- Wholesale merge of divergent DDD / application-layer refactors.
- Automatic schema migration at application startup.
- Forced CQRS, Event Sourcing or mandatory domain events.
- Adding or triggering GitHub Actions.
- Merging into `master` or publishing stable packages before the required gate and explicit approval.
