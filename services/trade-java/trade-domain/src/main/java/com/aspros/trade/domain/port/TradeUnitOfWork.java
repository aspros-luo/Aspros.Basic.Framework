package com.aspros.trade.domain.port;

public interface TradeUnitOfWork {
    <T> T inTransaction(Work<T> work);
    @FunctionalInterface interface Work<T> { T execute(); }
}