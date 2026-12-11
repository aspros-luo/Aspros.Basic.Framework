package com.aspros.trade.domain.model;

import java.math.BigDecimal;
import java.util.List;
import java.util.Objects;

/** Seller-side procurement document from the legacy purchase workflow. */
public final class Purchase {
    private final long sellerId;
    private final String sellerName;
    private final BigDecimal purchaseFee;
    private final String sellerMemo;
    private final String memoPicture;
    private final List<PurchaseOrder> orders;

    public Purchase(long sellerId, String sellerName, BigDecimal purchaseFee, String sellerMemo,
                    String memoPicture, List<PurchaseOrder> orders) {
        if (sellerId <= 0) throw new IllegalArgumentException("Seller ID must be positive");
        if (orders == null || orders.isEmpty()) throw new IllegalArgumentException("Purchase must contain lines");
        this.sellerId = sellerId;
        this.sellerName = Objects.requireNonNull(sellerName);
        this.purchaseFee = Objects.requireNonNull(purchaseFee).setScale(2, java.math.RoundingMode.HALF_UP);
        this.sellerMemo = sellerMemo;
        this.memoPicture = memoPicture;
        this.orders = List.copyOf(orders);
    }

    public long sellerId() { return sellerId; }
    public String sellerName() { return sellerName; }
    public BigDecimal purchaseFee() { return purchaseFee; }
    public String sellerMemo() { return sellerMemo; }
    public String memoPicture() { return memoPicture; }
    public List<PurchaseOrder> orders() { return orders; }
    public BigDecimal totalFee() { return orders.stream().map(PurchaseOrder::totalFee).reduce(BigDecimal.ZERO.setScale(2), BigDecimal::add); }
    public BigDecimal shippingFee() { return orders.stream().map(PurchaseOrder::shippingFee).reduce(BigDecimal.ZERO.setScale(2), BigDecimal::add); }
}