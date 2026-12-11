package com.aspros.trade.application.service;

import com.aspros.trade.application.command.CreateTradeCommand;
import com.aspros.trade.application.port.CatalogPort;
import com.aspros.trade.application.port.CurrentActor;
import com.aspros.trade.domain.model.Order;
import com.aspros.trade.domain.model.Trade;
import com.aspros.trade.domain.port.TradeRepository;
import com.aspros.trade.domain.port.TradeUnitOfWork;

import java.math.BigDecimal;
import java.util.Map;
import java.util.function.Function;
import java.util.stream.Collectors;

/** Coordinates a use case; remote reads happen before the local database transaction. */
public final class TradeApplicationService {
    private static final BigDecimal BONDED_ORDER_LIMIT = new BigDecimal("2000.00");

    private final TradeRepository trades;
    private final TradeUnitOfWork unitOfWork;
    private final CatalogPort catalog;
    private final CurrentActor actor;

    public TradeApplicationService(TradeRepository trades, TradeUnitOfWork unitOfWork,
                                   CatalogPort catalog, CurrentActor actor) {
        this.trades = trades;
        this.unitOfWork = unitOfWork;
        this.catalog = catalog;
        this.actor = actor;
    }

    public Trade create(CreateTradeCommand command) {
        long buyerId = actor.requireUserId();
        String nickname = actor.requireNickname();

        // Friendly pre-check only; a unique DB key is the final concurrent idempotency guard.
        var existing = trades.findByBuyerAndExternalTradeId(buyerId, command.externalTradeId());
        if (existing.isPresent()) return existing.get();

        var requestedIds = command.lines().stream().map(CreateTradeCommand.Line::skuId).distinct().toList();
        var snapshots = catalog.getSellableSkus(requestedIds, buyerId);
        Map<Long, CatalogPort.SkuSnapshot> bySku = snapshots.stream()
                .collect(Collectors.toMap(CatalogPort.SkuSnapshot::skuId, Function.identity()));

        if (bySku.size() != requestedIds.size()) {
            throw new IllegalArgumentException("One or more SKUs are unavailable");
        }

        var orders = command.lines().stream().map(line -> {
            var sku = bySku.get(line.skuId());
            if (sku == null) throw new IllegalArgumentException("SKU is unavailable: " + line.skuId());
            if (sku.availableQuantity() < line.quantity()) {
                throw new IllegalArgumentException("Insufficient stock for SKU: " + line.skuId());
            }
            if (!command.currency().equalsIgnoreCase(sku.currency())) {
                throw new IllegalArgumentException("Mixed currency is not supported in one trade");
            }
            return new Order(sku.itemId(), sku.skuId(), sku.sellerId(), sku.title(), sku.pictureUrl(),
                    sku.price(), line.quantity(), sku.taxFree() ? 0 : sku.taxRateBasisPoints(),
                    sku.shippingFee());
        }).toList();

        long sellerId = orders.getFirst().sellerId();
        if (orders.stream().anyMatch(order -> order.sellerId() != sellerId)) {
            throw new IllegalArgumentException("A trade must contain items from one seller; split by seller first");
        }

        if (snapshots.stream().anyMatch(CatalogPort.SkuSnapshot::bonded)) {
            if (command.shippingAddress() == null || command.shippingAddress().identityId() == null
                    || command.shippingAddress().identityId().isBlank()) {
                throw new IllegalArgumentException("Customs identity information is required");
            }
            BigDecimal goodsAndShipping = orders.stream()
                    .map(o -> o.totalFee().add(o.shippingFee()))
                    .reduce(BigDecimal.ZERO, BigDecimal::add);
            if (goodsAndShipping.compareTo(BONDED_ORDER_LIMIT) >= 0) {
                throw new IllegalArgumentException("Bonded order amount must be below 2000");
            }
        }

        Trade aggregate = Trade.create(buyerId, nickname, command.externalTradeId(),
                command.currency(), orders, command.shippingAddress(), command.buyerMemo());
        return unitOfWork.inTransaction(() -> trades.save(aggregate));
    }

    public Trade cancel(long tradeId) {
        return unitOfWork.inTransaction(() -> {
            Trade trade = trades.findById(tradeId).orElseThrow(() -> new IllegalArgumentException("Trade not found"));
            if (trade.buyerId() != actor.requireUserId()) throw new SecurityException("Trade does not belong to current buyer");
            trade.cancel();
            return trades.save(trade);
        });
    }
}