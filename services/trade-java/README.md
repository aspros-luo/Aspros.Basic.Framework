# Trade Java Service

Java reimplementation of the legacy `aqhg.ib.trade` service, located in the Aspros.Basic.Framework repository.

## Layout

```
trade-java/
├── trade-domain/          # Aggregates, entities, value objects, domain events
├── trade-application/     # Use cases, DTOs, ports
├── trade-infrastructure/  # JDBC persistence and external adapters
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
- Legacy behavior is treated as evidence, not copied blindly. See `docs/migration-notes.md` and `docs/api-parity.md`.

## Current implementation status

The first vertical slice includes the Trade aggregate, Order money calculations, cancel/pay/ship/receipt state transitions, create/cancel application use cases, MySQL JDBC persistence, schema DDL, health endpoints, and domain/application regression tests.

The create/cancel HTTP controller is conditional on both `CatalogPort` and `CurrentActor` adapters being supplied. Those external-service/security adapters are not implemented yet, so this is not deployable as a complete Trade service.

Cart, refund, promotion, purchase, delivery integration, payment integration, query/read models, legacy route compatibility, outbox/event consumers, and the remaining endpoint parity are still in progress. See the parity inventory.

## Build

From this directory:

```bash
mvn verify
```

A Java 21 Maven verification workflow is included under `.github/workflows/trade-java.yml`.

## Run and database

The API uses `TRADE_DB_URL`, `TRADE_DB_USERNAME`, `TRADE_DB_PASSWORD` and `SERVER_PORT` environment variables. Default port is 7243.

Database objects are created explicitly by operators. Apply `database/001_create_trade.sql` to an explicitly created MySQL database before starting the service. Hibernate schema generation is disabled (`ddl-auto: none`); the application will not create databases or tables.
