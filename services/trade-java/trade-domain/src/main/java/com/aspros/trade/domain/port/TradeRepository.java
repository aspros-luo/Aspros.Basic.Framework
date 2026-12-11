package com.aspros.trade.domain.port;

import com.aspros.trade.domain.model.Trade;
import java.util.Optional;

public interface TradeRepository {
    Optional<Trade> findByBuyerAndExternalTradeId(long buyerId, String externalTradeId);
    Optional<Trade> findById(long tradeId);
    Trade save(Trade trade);
}