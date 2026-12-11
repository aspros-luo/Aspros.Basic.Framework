package com.aspros.trade.domain.model;

import org.junit.jupiter.api.Test;
import java.math.BigDecimal;
import static org.junit.jupiter.api.Assertions.*;

class RefundTest {
    @Test void returnGoodsRefundMustReceiveGoodsBeforeCompletion() {
        Refund refund = Refund.request(1, 2L, 3, new BigDecimal("12.50"), "damaged");
        refund.sellerAgree(true);
        assertEquals(RefundStatus.WAIT_BUYER_RETURN, refund.status());
        assertThrows(IllegalStateException.class, refund::complete);
        refund.buyerReturnedGoods();
        refund.complete();
        assertEquals(RefundStatus.SUCCESS, refund.status());
    }
}