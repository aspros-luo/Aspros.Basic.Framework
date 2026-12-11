package com.aspros.trade.domain.model;

public enum RefundStatus {
    WAIT_SELLER_AGREE,
    WAIT_BUYER_RETURN,
    WAIT_SELLER_CONFIRM,
    SUCCESS,
    CLOSED,
    REJECTED
}