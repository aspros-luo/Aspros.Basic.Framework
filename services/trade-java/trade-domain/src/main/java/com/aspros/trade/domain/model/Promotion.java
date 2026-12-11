package com.aspros.trade.domain.model;

import java.math.BigDecimal;
import java.util.Objects;

/** Promotion facts attached to a trade are immutable snapshots of the applied benefit. */
public record Promotion(long promotionId, BigDecimal discountAmount, String description) {
    public Promotion {
        if (promotionId <= 0) throw new IllegalArgumentException("Promotion ID must be positive");
        discountAmount = Objects.requireNonNull(discountAmount).setScale(2, java.math.RoundingMode.HALF_UP);
        if (discountAmount.signum() < 0) throw new IllegalArgumentException("Discount cannot be negative");
        description = Objects.requireNonNullElse(description, "");
    }
}