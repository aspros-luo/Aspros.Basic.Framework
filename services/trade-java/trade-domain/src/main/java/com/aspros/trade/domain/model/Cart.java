package com.aspros.trade.domain.model;

import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/** A buyer's mutable cart; cart data is not an order-time price guarantee. */
public final class Cart {
    private final long buyerId;
    private final Map<Long, CartLine> lines = new LinkedHashMap<>();

    public Cart(long buyerId) {
        if (buyerId <= 0) throw new IllegalArgumentException("Buyer ID must be positive");
        this.buyerId = buyerId;
    }

    public void put(long skuId, int quantity) {
        if (skuId <= 0 || quantity <= 0) throw new IllegalArgumentException("SKU and quantity must be positive");
        lines.put(skuId, new CartLine(skuId, quantity));
    }

    public void changeQuantity(long skuId, int quantity) {
        if (!lines.containsKey(skuId)) throw new IllegalArgumentException("SKU is not in cart");
        if (quantity <= 0) lines.remove(skuId);
        else lines.put(skuId, new CartLine(skuId, quantity));
    }

    public void remove(long skuId) { lines.remove(skuId); }
    public void clear() { lines.clear(); }
    public long buyerId() { return buyerId; }
    public List<CartLine> lines() { return List.copyOf(lines.values()); }

    public record CartLine(long skuId, int quantity) {}
}