package com.aspros.trade.domain.model;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.Objects;

/** Immutable order-time snapshot of a catalog SKU and its monetary calculation. */
public record Order(
        long itemId,
        long skuId,
        long sellerId,
        String title,
        String pictureUrl,
        BigDecimal unitPrice,
        int quantity,
        int taxRateBasisPoints,
        BigDecimal shippingFee) {

    public Order {
        if (itemId <= 0 || skuId <= 0 || sellerId <= 0) throw new IllegalArgumentException("Item, SKU and seller IDs must be positive");
        if (quantity <= 0) throw new IllegalArgumentException("Quantity must be positive");
        if (taxRateBasisPoints < 0) throw new IllegalArgumentException("Tax rate cannot be negative");
        unitPrice = money(unitPrice);
        shippingFee = money(shippingFee);
        if (unitPrice.signum() < 0 || shippingFee.signum() < 0) throw new IllegalArgumentException("Amounts cannot be negative");
        title = Objects.requireNonNull(title, "title");
    }

    public BigDecimal totalFee() {
        return money(unitPrice.multiply(BigDecimal.valueOf(quantity)));
    }

    /** Tax rate is expressed in basis points; truncation matches the legacy calculation. */
    public BigDecimal taxFee() {
        return totalFee().multiply(BigDecimal.valueOf(taxRateBasisPoints))
                .divide(BigDecimal.valueOf(10_000), 2, RoundingMode.DOWN);
    }

    public BigDecimal payment() {
        return money(totalFee().add(taxFee()).add(shippingFee));
    }

    private static BigDecimal money(BigDecimal value) {
        return Objects.requireNonNull(value, "amount").setScale(2, RoundingMode.HALF_UP);
    }
}