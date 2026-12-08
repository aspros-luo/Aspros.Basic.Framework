# .NET 10 Release Candidate and Release Plan

## Release line

- Accepted stable source branch: `master`
- Accepted stable source commit: `da406fc0975afd0e328ce31d143513f57f280f3d`
- Retained hardening reference: `release/v2.0.0-hardening` (same source commit at promotion)
- Target stable package version: `2.0.0`
- Target framework: `net10.0`
- The previous AI Dashboard master history is preserved at `archive/master-dashboard-2026-11-23`.
- Do not add or trigger GitHub Actions as part of this release.

The stable 2.0.0 scope includes five Framework libraries, integration infrastructure, generic algorithms / ClickHouse support, the Category reference API, and the HTTP resilience migration. The Migration CLI, AI/RAG and complete DDD Kernel are excluded.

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
| Framework solution Release build | PASS | User-confirmed successful Release build on the current hardening branch. |
| Category API Release build | PASS | User-confirmed successful Category API Release build on the current hardening branch. |
| IntegrationTests | PASS | User-confirmed full integration-test suite passed on the current hardening branch; no unprovided test count is inferred here. |
| Redis / MySQL / Nacos integration coverage | PASS | Included in the current full integration-test run, which the user confirmed passed. |
| Category API CAP business flow | PASS | Real API flow verified commit, rollback, retry, duplicate delivery and idempotent receipt behavior using RabbitMQ, MySQL and CAP EF Storage. |
| HTTP resilience regression | PASS | Current full integration suite passed; eight focused retry, circuit-breaker and permission-middleware tests also have prior passing evidence. |
| Dapper read-only contract | PASS | Current full integration suite passed; Dapper exposes query APIs only, with writes remaining on EF / Repository / UnitOfWork. |
| ClickHouse CAP ingestion | PASS (SCOPED) | User-provided business validation confirmed CAP-to-ClickHouse ingestion, retry and duplicate delivery. This does not claim every direct ClickHouse endpoint was independently tested. |
| Standalone Framework Generic Host CAP regression | PASS | The subscriber now uses a DI factory registration discoverable by CAP; the isolated regression passed and the full suite passed. |
| Packaged NuGet consumer | PASS | All five stable 2.0.0 libraries packed, restored and exercised by the standalone PackageReference consumer. The Migration CLI is excluded. |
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

1. The current hardening branch has user-confirmed passing Framework and Category Release builds, full IntegrationTests, and the stable five-package NuGet consumer gate.
2. Keep user-local untracked files out of the release commit. In particular, preserve the untracked `samples/Rag.KnowledgeBase.Api/` directory separately; AI/RAG is outside 2.0.0 and must not be silently deleted or included.
3. Review the final regression matrix and release notes for consistency with the evidence above.
4. The accepted hardening source has been promoted to `master` by fast-forward. Keep the previous master history in `archive/master-dashboard-2026-11-23`; do not merge AI/RAG into the 2.0.0 line.
5. Create and verify the `v2.0.0` Git tag and GitHub Release against the accepted source commit.
6. Publish the five stable library packages to NuGet.org only after confirming package IDs, version metadata, package contents, and NuGet credentials. Verify each public package can be restored from NuGet.org; local packaged-consumer success alone is not proof of publication.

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
- Merging AI/RAG history into the 2.0.0 stable line.
