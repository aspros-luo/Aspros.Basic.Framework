# Legacy Trade Migration Notes

## Source history and authoritative baseline

The legacy repository has three relevant refs:

- `develop` (2019-03-13): early business baseline, commit `9ed3b684353a05ad6171c90692ec6077012237ea`.
- `develop-aspros` (2019-06-05): feature-development lineage, 76 commits ahead of `develop`.
- `master` (2019-06-24): **authoritative migration baseline**, 82 commits ahead of `develop` and 6 commits ahead of `develop-aspros` with no commits behind. The six later commits mainly update bootstrap/integration/deployment configuration; the substantial business additions were already present on `develop-aspros`.

Therefore, migrate the business behavior from `master`, using `develop-aspros` history to understand why the features and changes were introduced. Do not treat the old `master` as an early or incomplete branch.

## Business capabilities found in the master baseline

- Buyer trade creation/build/split, parent Trade and child Order.
- Cart add/update SKU/update quantity/remove/list/count.
- Trade lifecycle: cancel, delete/soft-delete, pay success, delivery confirmation, receipt confirmation, amount adjustment, address/contact updates and remarks.
- Buyer, seller and manager trade lists/details; order details; payment summaries; same-address grouping; internal trade validation/query endpoints.
- Refund application, seller agreement/refusal, return shipment, completion/cancellation and refund statistics.
- Promotion/coupon attachment, confirmation and unlock workflows.
- Purchase SKU submission, purchase cart, purchase aggregation and purchase-order lines.
- Statistics and event handlers for trade completion and purchase-cart creation.
- Logistics, catalog/commodity, identity/user, shop and promotion integrations.
- Bootstrap, Hangfire worker and deployment configuration.

## Migration rules

1. Preserve externally observable business rules and API compatibility deliberately; do not infer compatibility from matching class names.
2. Recalculate all monetary fields with explicit scale/rounding rules and regression tests.
3. Make state transitions explicit and reject invalid transitions.
4. Use idempotency keys for create/payment/refund operations; database uniqueness is the final guard.
5. Keep catalog, identity, promotion, inventory, payment and logistics behind ports. No synchronous cross-service call from an aggregate.
6. Do not claim distributed atomicity across Trade and external services. Use reservation/confirmation/cancellation workflows and an outbox where required.
7. Persist aggregate changes in one local transaction. Publish integration events after commit.
8. Legacy ID generation based on timestamp/random/string concatenation is not retained. Database-generated identifiers are preferred unless an external contract proves otherwise.
9. Keep purchase procurement flows distinct from buyer retail Trade until the legacy business rules establish a shared aggregate boundary.
10. Treat old routes and payloads as compatibility requirements to catalogue, not as a mandate to preserve their unusual names in the Java internal model.

## Known legacy risks observed during source review

- Aggregate code directly references IoC/service locator and RabbitMQ client types.
- Trade creation checks existing external trade IDs but needs a database uniqueness constraint to close concurrent duplicate races.
- The legacy order ID constructor uses timestamp + random + SKU + buyer concatenation, which is not a safe uniqueness strategy.
- The latest Trade constructor contains a suspicious postage accumulation expression (`PostFee += PostFee`); do not reproduce it without a regression fixture proving intended behavior.
- Trade creation includes catalog lookup and bonded-trade identity/amount constraints; these must become explicit application/domain policies with tests.
- Promotion confirmation/unlock and purchase cart creation are cross-service workflows, not aggregate responsibilities.
- Legacy persistence disables EF automatic transactions; transaction boundaries need to be intentionally redefined in the Java implementation.

This is an initial evidence log. It does not claim that every legacy endpoint or rule has been ported.
