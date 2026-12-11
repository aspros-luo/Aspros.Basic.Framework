package com.aspros.trade.domain.model;

import org.junit.jupiter.api.Test;
import java.math.BigDecimal;
import java.util.List;
import static org.junit.jupiter.api.Assertions.*;

class TradeTest {
    private Trade newTrade() {
        var order = new Order(11, 22, 33, "Book", null,
                new BigDecimal("100.00"), 2, 1300, new BigDecimal("8.00"));
        return Trade.create(44, "buyer", "external-1", "CNY", List.of(order),
                new ShippingAddress("Buyer", "Zhejiang", "Hangzhou", "Xihu",
                        "Road 1", "310000", "13800000000", null, null), null);
    }

    @Test void calculatesOrderAndTradeAmountsWithExplicitScale() {
        Trade trade = newTrade();
        assertEquals(new BigDecimal("200.00"), trade.totalFee());
        assertEquals(new BigDecimal("26.00"), trade.taxFee());
        assertEquals(new BigDecimal("8.00"), trade.shippingFee());
        assertEquals(new BigDecimal("234.00"), trade.payment());
    }

    @Test void followsOnlyValidForwardTradeTransitions() {
        Trade trade = newTrade();
        trade.markPaid(java.time.Instant.now());
        trade.markShipped();
        trade.confirmReceipt(java.time.Instant.now());
        assertEquals(TradeStatus.TRADE_SUCCESS, trade.status());
        assertThrows(IllegalStateException.class, trade::cancel);
    }

    @Test void cannotCancelAfterPayment() {
        Trade trade = newTrade();
        trade.markPaid(java.time.Instant.now());
        assertThrows(IllegalStateException.class, trade::cancel);
    }
}