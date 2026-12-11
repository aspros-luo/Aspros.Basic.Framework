package com.aspros.trade.domain.model;

import java.math.BigDecimal;
import java.time.Instant;
import java.util.Objects;

/** Refund lifecycle is explicit and independent from the parent Trade lifecycle. */
public final class Refund {
    private final long tradeId;
    private final Long orderId;
    private final long buyerId;
    private final BigDecimal requestedAmount;
    private final String reason;
    private RefundStatus status;
    private final Instant createdAt;

    private Refund(long tradeId, Long orderId, long buyerId, BigDecimal requestedAmount, String reason) {
        if (tradeId <= 0 || buyerId <= 0) throw new IllegalArgumentException("Trade and buyer IDs must be positive");
        this.tradeId = tradeId;
        this.orderId = orderId;
        this.buyerId = buyerId;
        this.requestedAmount = Objects.requireNonNull(requestedAmount).setScale(2, java.math.RoundingMode.HALF_UP);
        if (this.requestedAmount.signum() <= 0) throw new IllegalArgumentException("Refund amount must be positive");
        this.reason = Objects.requireNonNull(reason);
        this.status = RefundStatus.WAIT_SELLER_AGREE;
        this.createdAt = Instant.now();
    }

    public static Refund request(long tradeId, Long orderId, long buyerId, BigDecimal amount, String reason) {
        return new Refund(tradeId, orderId, buyerId, amount, reason);
    }

    public void sellerAgree(boolean returnGoodsRequired) {
        require(RefundStatus.WAIT_SELLER_AGREE);
        status = returnGoodsRequired ? RefundStatus.WAIT_BUYER_RETURN : RefundStatus.WAIT_SELLER_CONFIRM;
    }

    public void buyerReturnedGoods() {
        require(RefundStatus.WAIT_BUYER_RETURN);
        status = RefundStatus.WAIT_SELLER_CONFIRM;
    }

    public void complete() {
        require(RefundStatus.WAIT_SELLER_CONFIRM);
        status = RefundStatus.SUCCESS;
    }

    public void reject() {
        require(RefundStatus.WAIT_SELLER_AGREE);
        status = RefundStatus.REJECTED;
    }

    public void close() {
        if (status == RefundStatus.SUCCESS || status == RefundStatus.CLOSED) {
            throw new IllegalStateException("Refund cannot be closed from " + status);
        }
        status = RefundStatus.CLOSED;
    }

    private void require(RefundStatus expected) {
        if (status != expected) throw new IllegalStateException("Refund state " + status + " does not allow this operation");
    }

    public long tradeId() { return tradeId; }
    public Long orderId() { return orderId; }
    public long buyerId() { return buyerId; }
    public BigDecimal requestedAmount() { return requestedAmount; }
    public String reason() { return reason; }
    public RefundStatus status() { return status; }
    public Instant createdAt() { return createdAt; }
}