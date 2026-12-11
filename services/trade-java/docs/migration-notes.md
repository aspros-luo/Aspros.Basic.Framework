# Legacy Trade Migration Notes

## Source baseline

The legacy repository has three meaningful refs that must not be conflated:

- `develop` (2019-03-13): business implementation baseline, commit `9ed3b684353a05ad6171c90692ec6077012237ea`.
- `develop-aspros` (2019-06-05): later branch; its delta from `develop` must be reviewed before claiming full coverage.
- `master` (2019-06-24): points at `807d28db305197d768b0027488c00f2091c82328`; it is not assumed to contain the complete latest business implementation.

## Legacy business areas found

- Trade parent aggregate and Order child entity.
- Cart and cart item operations.
- Refund and refund messages.
- Trade/order amount calculations and shipping address snapshots.
- Build/split trade, buyer and seller views, shop statistics and trade statistics.
- Domain services for trade creation, refund application/completion and trade operations.
- Event handlers for trade completion and refund state changes.
- HTTP endpoints for buyer, seller/manager, cart, refund and statistics operations.

## Migration rules

1. Preserve externally observable business rules and API compatibility deliberately; do not infer compatibility from matching class names.
2. Recalculate all monetary fields with explicit scale/rounding rules and regression tests.
3. Make state transitions explicit and reject invalid transitions.
4. Use idempotency keys for create/payment/refund operations; database uniqueness is the final guard.
5. Keep catalog, identity, promotion, inventory, payment and logistics behind ports. No synchronous cross-service call from an aggregate.
6. Do not claim distributed atomicity across Trade and external services. Use reservation/confirmation/cancellation workflows and an outbox where required.
7. Persist aggregate changes in one local transaction. Publish integration events after commit.
8. Legacy ID generation based on timestamp/random/string concatenation is not retained. Database-generated identifiers are preferred unless an external contract proves otherwise.

## Known legacy risks observed during source review

- Aggregate code directly references IoC/service locator and RabbitMQ client types.
- Trade creation checks existing external trade IDs but the visible flow needs a database uniqueness constraint to close concurrent duplicate races.
- The legacy order ID constructor uses timestamp + random + SKU + buyer concatenation, which is not a safe uniqueness strategy.
- Trade constructor contains a suspicious postage accumulation expression (`PostFee += PostFee`); this must be checked against the intended shipping fee rule, not reproduced.
- Trade creation includes catalog lookup and bonded-trade identity/amount constraints; these must become explicit application/domain policies with tests.
- Legacy persistence disables EF automatic transactions; transaction boundaries need to be intentionally redefined in the Java implementation.

This document is an initial evidence log, not a claim that every legacy branch and endpoint has been ported.
