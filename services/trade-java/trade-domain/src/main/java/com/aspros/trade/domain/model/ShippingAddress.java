package com.aspros.trade.domain.model;

public record ShippingAddress(
        String receiverName,
        String state,
        String city,
        String district,
        String address,
        String zip,
        String mobile,
        String phone,
        String identityId) {

    public ShippingAddress {
        if (receiverName == null || receiverName.isBlank()) {
            throw new IllegalArgumentException("Receiver name is required");
        }
        if (address == null || address.isBlank()) {
            throw new IllegalArgumentException("Shipping address is required");
        }
    }
}