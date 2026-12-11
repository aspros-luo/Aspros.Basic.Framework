package com.aspros.trade.application.command;

import com.aspros.trade.domain.model.ShippingAddress;
import java.math.BigDecimal;
import java.util.List;

public record CreateTradeCommand(
        long buyerId,
        String buyerNickname,
        String externalTradeId,
        String currency,
        List<Line> lines,
        ShippingAddress shippingAddress,
        String buyerMemo) {
    public CreateTradeCommand {
        lines = List.copyOf(lines);
        if (lines.isEmpty()) throw new IllegalArgumentException("At least one line is required");
    }
    public record Line(long itemId, long skuId, long sellerId, String title, String pictureUrl,
                       BigDecimal unitPrice, int quantity, int taxRateBasisPoints, BigDecimal shippingFee) {}
}