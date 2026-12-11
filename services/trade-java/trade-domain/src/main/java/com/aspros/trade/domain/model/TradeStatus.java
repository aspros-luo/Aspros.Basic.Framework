package com.aspros.trade.domain.model;

public enum TradeStatus {
    WAIT_BUYER_PAY,
    WAIT_SELLER_SEND,
    WAIT_BUYER_CONFIRM,
    TRADE_SUCCESS,
    TRADE_CLOSED
}