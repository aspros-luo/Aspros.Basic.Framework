package com.aspros.trade.domain.model;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.Objects;

/** A line item belonging to one Trade aggregate. */
public final class Order {
    private final long itemId;
    private final long skuId;
    private final long sellerId;
    private final String title;
    private final String pictureUrl;
    private final BigDecimal unitPrice;
    private final int quantity;
    private final int taxRateBasisPoints;
    private final BigDecimal shippingFee;
    private final BigDecimal totalFee;
    private final BigDecimal taxFee;
    private final BigDecimal payment;

    public Order(long itemId, long skuId, long sellerId, String title, String pictureUrl,
                 BigDecimal unitPrice, int quantity, int taxRateBasisPoints, BigDecimal shippingFee) {
        if (itemId <= 0 || skuId <= 0 || sellerId <= 0) throw new IllegalArgumentException("Item, SKU and seller IDs must be positive");
        if (quantity <= 0) throw new IllegalArgumentException("Quantity must be positive");
        if (taxRateBasisPoints < 0) throw new IllegalArgumentException("Tax rate cannot be negative");
        this.unitPrice = money(unitPrice);
        this.shippingFee = money(shippingFee);
        if (this.unitPrice.signum() < 0 || this.shippingFee.signum() < 0) throw new IllegalArgumentException("Amounts cannot be negative");
        this.itemId = itemId;
        this.skuId = skuId;
        this.sellerId = sellerId;
        this.title = Objects.requireNonNull(title, "title");
        this.pictureUrl = pictureUrl;
        this.quantity = quantity;
        this.taxRateBasisPoints = taxRateBasisPoints;
        this.totalFee = money(this.unitPrice.multiply(BigDecimal.valueOf(quantity)));
        this.taxFee = money(this.totalFee.multiply(BigDecimal.valueOf(taxRateBasisPoints))
                .divide(BigDecimal.valueOf(10_000), 2, RoundingMode.DOWN));
        this.payment = money(this.totalFee.add(this.taxFee).add(this.shippingFee));
    }

    private static BigDecimal money(BigDecimal value) {
        return Objects.requireNonNull(value, "amount").setScale(2, RoundingMode.HALF_UP);
    }

    public long itemId() { return itemId; }
    public long skuId() { return skuId; }
    public long sellerId() { return sellerId; }
    public String title() { return title; }
    public String pictureUrl() { return pictureUrl; }
    public BigDecimal unitPrice() { return unitPrice; }
    public int quantity() { return quantity; }
    public int taxRateBasisPoints() { return taxRateBasisPoints; }
    public BigDecimal shippingFee() { return shippingFee; }
    public BigDecimal totalFee() { return totalFee; }
    public BigDecimal taxFee() { return taxFee; }
    public BigDecimal payment() { return payment; }
}