package com.aspros.trade.infrastructure.persistence;

import com.aspros.trade.domain.port.TradeUnitOfWork;
import org.springframework.stereotype.Component;
import org.springframework.transaction.support.TransactionTemplate;

@Component
public class SpringTradeUnitOfWork implements TradeUnitOfWork {
    private final TransactionTemplate transactions;

    public SpringTradeUnitOfWork(TransactionTemplate transactions) {
        this.transactions = transactions;
    }

    @Override
    public <T> T inTransaction(Work<T> work) {
        return transactions.execute(status -> work.execute());
    }
}