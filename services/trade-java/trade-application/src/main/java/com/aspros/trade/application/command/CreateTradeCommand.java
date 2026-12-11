package com.aspros.trade.application.command;

import com.aspros.trade.domain.model.ShippingAddress;
import java.util.List;

public record CreateTradeCommand(
        String externalTradeId,
        String currency,
        List<Line> lines,
        ShippingAddress shippingAddress,
        String buyerMemo) {
    public CreateTradeCommand {
        if (externalTradeId == null || externalTradeId.isBlank()) throw new IllegalArgumentException("External trade ID is required");
        if (currency == null || currency.isBlank()) throw new IllegalArgumentException("Currency is required");
        lines = List.copyOf(lines);
        if (lines.isEmpty()) throw new IllegalArgumentException("At least one line is required");
    }
    /** Only identity and quantity are accepted from the client; prices and product facts come from Catalog. */
    public record Line(long skuId, int quantity) {
        public Line {
            if (skuId <= 0 || quantity <= 0) throw new IllegalArgumentException("SKU and quantity must be positive");
        }
    }
}