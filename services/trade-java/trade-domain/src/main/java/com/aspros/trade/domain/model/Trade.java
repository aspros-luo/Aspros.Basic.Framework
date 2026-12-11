package com.aspros.trade.domain.model;

import java.math.BigDecimal;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;
import java.util.Objects;

/** Trade is the aggregate root; its Orders are changed only through this object. */
public final class Trade {
    private Long id;
    private final long buyerId;
    private final long sellerId;
    private final String buyerNickname;
    private final String externalTradeId;
    private final String currency;
    private final List<Order> orders;
    private final ShippingAddress shippingAddress;
    private Instant createdAt;
    private TradeStatus status;
    private BigDecimal totalFee;
    private BigDecimal taxFee;
    private BigDecimal shippingFee;
    private BigDecimal payment;
    private String buyerMemo;
    private String sellerMemo;
    private Instant paidAt;
    private Instant completedAt;

    private Trade(long buyerId, String buyerNickname, String externalTradeId, String currency,
                  List<Order> orders, ShippingAddress shippingAddress, String buyerMemo) {
        if (buyerId <= 0) throw new IllegalArgumentException("Buyer ID must be positive");
        if (orders == null || orders.isEmpty()) throw new IllegalArgumentException("Trade must contain at least one order");
        this.buyerId = buyerId;
        this.buyerNickname = Objects.requireNonNull(buyerNickname, "buyerNickname");
        this.externalTradeId = Objects.requireNonNull(externalTradeId, "externalTradeId");
        this.currency = Objects.requireNonNull(currency, "currency");
        this.orders = new ArrayList<>(orders);
        this.shippingAddress = Objects.requireNonNull(shippingAddress, "shippingAddress");
        this.buyerMemo = buyerMemo;
        this.createdAt = Instant.now();
        this.status = TradeStatus.WAIT_BUYER_PAY;
        this.sellerId = orders.getFirst().sellerId();
        if (orders.stream().anyMatch(order -> order.sellerId() != sellerId)) {
            throw new IllegalArgumentException("A trade may contain orders from one seller only");
        }
        this.totalFee = sum(Order::totalFee);
        this.taxFee = sum(Order::taxFee);
        this.shippingFee = sum(Order::shippingFee);
        this.payment = sum(Order::payment);
    }

    public static Trade create(long buyerId, String buyerNickname, String externalTradeId,
                               String currency, List<Order> orders,
                               ShippingAddress shippingAddress, String buyerMemo) {
        return new Trade(buyerId, buyerNickname, externalTradeId, currency, orders, shippingAddress, buyerMemo);
    }

    /** Rehydrates a persisted aggregate; only Infrastructure should call this factory. */
    public static Trade restore(long id, long buyerId, String buyerNickname, String externalTradeId,
                                String currency, List<Order> orders, ShippingAddress address,
                                String buyerMemo, String sellerMemo, TradeStatus status,
                                Instant createdAt, Instant paidAt, Instant completedAt) {
        Trade trade = new Trade(buyerId, buyerNickname, externalTradeId, currency, orders, address, buyerMemo);
        if (id <= 0) throw new IllegalArgumentException("Trade ID must be positive");
        trade.id = id;
        trade.sellerMemo = sellerMemo;
        trade.status = Objects.requireNonNull(status);
        trade.createdAt = Objects.requireNonNull(createdAt);
        trade.paidAt = paidAt;
        trade.completedAt = completedAt;
        return trade;
    }

    public void assignId(long id) {
        if (id <= 0) throw new IllegalArgumentException("Trade ID must be positive");
        if (this.id != null && this.id != id) throw new IllegalStateException("Trade ID is immutable once assigned");
        this.id = id;
    }

    public void markPaid(Instant paidAt) {
        requireStatus(TradeStatus.WAIT_BUYER_PAY);
        this.paidAt = Objects.requireNonNull(paidAt, "paidAt");
        this.status = TradeStatus.WAIT_SELLER_SEND;
    }

    public void markShipped() {
        requireStatus(TradeStatus.WAIT_SELLER_SEND);
        this.status = TradeStatus.WAIT_BUYER_CONFIRM;
    }

    public void confirmReceipt(Instant completedAt) {
        requireStatus(TradeStatus.WAIT_BUYER_CONFIRM);
        this.completedAt = Objects.requireNonNull(completedAt, "completedAt");
        this.status = TradeStatus.TRADE_SUCCESS;
    }

    public void cancel() {
        requireStatus(TradeStatus.WAIT_BUYER_PAY);
        this.status = TradeStatus.TRADE_CLOSED;
    }

    public void changeSellerMemo(String memo) { this.sellerMemo = memo; }

    private void requireStatus(TradeStatus expected) {
        if (status != expected) throw new IllegalStateException("Trade state " + status + " does not allow this operation");
    }

    private BigDecimal sum(java.util.function.Function<Order, BigDecimal> selector) {
        return orders.stream().map(selector).reduce(BigDecimal.ZERO.setScale(2), BigDecimal::add);
    }

    public Long id() { return id; }
    public long buyerId() { return buyerId; }
    public long sellerId() { return sellerId; }
    public String buyerNickname() { return buyerNickname; }
    public String externalTradeId() { return externalTradeId; }
    public String currency() { return currency; }
    public List<Order> orders() { return List.copyOf(orders); }
    public ShippingAddress shippingAddress() { return shippingAddress; }
    public Instant createdAt() { return createdAt; }
    public TradeStatus status() { return status; }
    public BigDecimal totalFee() { return totalFee; }
    public BigDecimal taxFee() { return taxFee; }
    public BigDecimal shippingFee() { return shippingFee; }
    public BigDecimal payment() { return payment; }
    public String buyerMemo() { return buyerMemo; }
    public String sellerMemo() { return sellerMemo; }
    public Instant paidAt() { return paidAt; }
    public Instant completedAt() { return completedAt; }
}