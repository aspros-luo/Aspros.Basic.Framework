package com.aspros.trade.application.port;

import java.util.List;

public interface CatalogPort {
    List<SkuSnapshot> getSellableSkus(List<Long> skuIds, long buyerId);
    record SkuSnapshot(long itemId, long skuId, long sellerId, String sellerNickname,
                       String title, String pictureUrl, java.math.BigDecimal price,
                       int availableQuantity, int taxRateBasisPoints,
                       java.math.BigDecimal shippingFee, String currency,
                       boolean bonded, boolean taxFree) {}
}