# Legacy API Parity Inventory

Primary source: `aqhg.ib.trade/master` (2019-06-24). Its business feature lineage includes 76 commits on `develop-aspros`; `master` is six commits ahead of that branch and includes later bootstrap/deployment changes.

This inventory is a migration checklist, not a statement that the Java API is already implemented.

| Legacy capability | Java target | Status |
|---|---|---|
| Trade build / split / create | Application use cases + Catalog port | Initial create use case drafted; split orchestration pending |
| Buyer trade cancel / delete | Trade aggregate + application service | Cancel domain rule drafted; delete policy pending |
| Payment success | Payment port + idempotent application use case | Pending |
| Seller delivery / buyer receipt | Trade lifecycle + Logistics port | Partial state methods; API and partial-shipment rules pending |
| Amount adjustment / address / remarks | Aggregate operations + commands | Pending |
| Buyer/seller/manager lists and details | Application queries + read models | Pending |
| Cart add/update/remove/list/count | Cart aggregate + persistence + queries | Domain skeleton only |
| Refund apply/agree/refuse/return/complete/cancel | Refund aggregate + application workflows | Initial state model only |
| Promotion confirm/unlock | Promotion port + outbox-backed workflow | Snapshot model only |
| Purchase SKU/cart/list | Separate Purchase aggregate and use cases | Initial domain models only |
| Trade/refund/purchase statistics | Query services | Pending |
| Trade completion and purchase-cart events | Integration events + outbox consumers | Pending |
| Bootstrap/worker/deployment | Spring Boot API and worker modules | API skeleton only; worker/deployment pending |
| Health endpoints | API | Live/readiness endpoints drafted |

## Route families to preserve or intentionally version

The legacy controller routes include `trade.page.trade.build`, `trade.page.trade.create`, `trade.page.cancel`, `trade.page.delete`, `trade.page.sign.confirm`, `trade.page.price.update`, `trade.page.list.get`, `trade.page.detail.get`, `trade.page.manager.*`, `trade.page.seller.*`, `trade.page.cart.*`, `refund.page.*`, and `trade.page.statistics.get`.

The Java API should expose resource-oriented routes while documenting a compatibility adapter if existing clients must continue using the legacy route names.
