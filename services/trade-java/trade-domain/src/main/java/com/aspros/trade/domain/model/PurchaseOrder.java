package com.aspros.trade.domain.model;

import java.math.BigDecimal;
import java.util.Objects;

/** A procurement line, deliberately separate from buyer-facing retail Order. */
public record PurchaseOrder(long itemId, long skuId, int quantity, BigDecimal unitPrice,
                            BigDecimal shippingFee, int taxRateBasisPoints, String title) {
    public PurchaseOrder {
        if (itemId <= 0 || skuId <= 0 || quantity <= 0) throw new IllegalArgumentException("Invalid purchase line identity or quantity");
        unitPrice = Objects.requireNonNull(unitPrice).setScale(2, java.math.RoundingMode.HALF_UP);
        shippingFee = Objects.requireNonNull(shippingFee).setScale(2, java.math.RoundingMode.HALF_UP);
        if (unitPrice.signum() < 0 || shippingFee.signum() < 0 || taxRateBasisPoints < 0) {
            throw new IllegalArgumentException("Purchase amounts and tax rate cannot be negative");
        }
        title = Objects.requireNonNull(title);
    }
    public BigDecimal totalFee() { return unitPrice.multiply(BigDecimal.valueOf(quantity)).setScale(2); }
}