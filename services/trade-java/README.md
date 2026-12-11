# Trade Java Service

Java reimplementation of the legacy `aqhg.ib.trade` service, located in the Aspros.Basic.Framework repository.

## Layout

```
trade-java/
├── trade-domain/          # Aggregates, entities, value objects, domain events
├── trade-application/     # Use cases, DTOs, ports
├── trade-infrastructure/  # JPA persistence and external adapters
└── trade-api/             # Spring Boot HTTP composition and controllers
```

## Baseline

- Java 21, Maven multi-module, Spring Boot 3.4.
- The four-layer dependency direction follows `services/Xr.Category`: API -> Application -> Domain; Infrastructure implements application/domain ports.
- MySQL is the transactional store. No startup schema creation or implicit migration.
- Money uses `BigDecimal`; never floating point.
- Trade/order/refund state transitions belong to domain objects, not controllers or persistence adapters.
- External catalog, identity, promotion, inventory, payment and logistics calls are ports. This service must not reach into another service's database.
- Domain events are collected by aggregates and published only after the local transaction commits; delivery reliability/outbox is an infrastructure concern.
- Legacy behavior is treated as evidence, not copied blindly. Known defects and ambiguous rules are tracked in `docs/migration-notes.md`.

## Build

From this directory:

```bash
mvn verify
```

Database DDL will be explicit and versioned under `database/`. The application will not create databases or tables on startup.
