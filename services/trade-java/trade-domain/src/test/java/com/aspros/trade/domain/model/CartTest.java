package com.aspros.trade.domain.model;

import org.junit.jupiter.api.Test;
import static org.junit.jupiter.api.Assertions.*;

class CartTest {
    @Test void changingQuantityToZeroRemovesTheLine() {
        Cart cart = new Cart(7);
        cart.put(99, 2);
        cart.changeQuantity(99, 0);
        assertTrue(cart.lines().isEmpty());
    }
}