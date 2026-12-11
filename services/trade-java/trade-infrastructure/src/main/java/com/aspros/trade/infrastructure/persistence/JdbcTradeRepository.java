package com.aspros.trade.infrastructure.persistence;

import com.aspros.trade.domain.model.Order;
import com.aspros.trade.domain.model.ShippingAddress;
import com.aspros.trade.domain.model.Trade;
import com.aspros.trade.domain.model.TradeStatus;
import com.aspros.trade.domain.port.TradeRepository;
import com.fasterxml.jackson.core.JsonProcessingException;
import com.fasterxml.jackson.databind.ObjectMapper;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import org.springframework.stereotype.Repository;

import java.sql.PreparedStatement;
import java.sql.Statement;
import java.sql.Timestamp;
import java.time.Instant;
import java.util.List;
import java.util.Optional;

@Repository
public class JdbcTradeRepository implements TradeRepository {
    private final JdbcTemplate jdbc;
    private final ObjectMapper json;

    public JdbcTradeRepository(JdbcTemplate jdbc, ObjectMapper json) {
        this.jdbc = jdbc;
        this.json = json;
    }

    @Override
    public Optional<Trade> findByBuyerAndExternalTradeId(long buyerId, String externalTradeId) {
        return jdbc.query("""
                select * from trade where buyer_id = ? and external_trade_id = ?
                """, this::mapRecord, buyerId, externalTradeId).stream().findFirst().map(this::toAggregate);
    }

    @Override
    public Optional<Trade> findById(long tradeId) {
        return jdbc.query("select * from trade where id = ?", this::mapRecord, tradeId)
                .stream().findFirst().map(this::toAggregate);
    }

    @Override
    public Trade save(Trade trade) {
        String addressJson = writeJson(trade.shippingAddress());
        if (trade.id() == null) {
            KeyHolder key = new GeneratedKeyHolder();
            jdbc.update(connection -> {
                PreparedStatement ps = connection.prepareStatement("""
                    insert into trade
                    (buyer_id, seller_id, buyer_nickname, external_trade_id, currency, status,
                     total_fee, tax_fee, shipping_fee, payment, buyer_memo, seller_memo,
                     shipping_address_json, created_at, paid_at, completed_at)
                    values (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """, Statement.RETURN_GENERATED_KEYS);
                bindNew(ps, trade, addressJson);
                return ps;
            }, key);
            Number generated = key.getKey();
            if (generated == null) throw new IllegalStateException("MySQL did not return a generated trade ID");
            trade.assignId(generated.longValue());
        } else {
            jdbc.update("""
                update trade set status = ?, total_fee = ?, tax_fee = ?, shipping_fee = ?, payment = ?,
                    seller_memo = ?, paid_at = ?, completed_at = ?
                where id = ?
                """, trade.status().name(), trade.totalFee(), trade.taxFee(), trade.shippingFee(),
                    trade.payment(), trade.sellerMemo(), timestamp(trade.paidAt()),
                    timestamp(trade.completedAt()), trade.id());
            jdbc.update("delete from trade_order where trade_id = ?", trade.id());
        }
        insertOrders(trade);
        return trade;
    }

    private void bindNew(PreparedStatement ps, Trade trade, String addressJson) throws java.sql.SQLException {
        ps.setLong(1, trade.buyerId());
        ps.setLong(2, trade.sellerId());
        ps.setString(3, trade.buyerNickname());
        ps.setString(4, trade.externalTradeId());
        ps.setString(5, trade.currency());
        ps.setString(6, trade.status().name());
        ps.setBigDecimal(7, trade.totalFee());
        ps.setBigDecimal(8, trade.taxFee());
        ps.setBigDecimal(9, trade.shippingFee());
        ps.setBigDecimal(10, trade.payment());
        ps.setString(11, trade.buyerMemo());
        ps.setString(12, trade.sellerMemo());
        ps.setString(13, addressJson);
        ps.setTimestamp(14, Timestamp.from(trade.createdAt()));
        ps.setTimestamp(15, timestamp(trade.paidAt()));
        ps.setTimestamp(16, timestamp(trade.completedAt()));
    }

    private void insertOrders(Trade trade) {
        for (Order order : trade.orders()) {
            jdbc.update("""
                insert into trade_order
                (trade_id, item_id, sku_id, seller_id, title, picture_url, unit_price,
                 quantity, tax_rate_basis_points, shipping_fee)
                values (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """, trade.id(), order.itemId(), order.skuId(), order.sellerId(),
                    order.title(), order.pictureUrl(), order.unitPrice(), order.quantity(),
                    order.taxRateBasisPoints(), order.shippingFee());
        }
    }

    private TradeRecord mapRecord(java.sql.ResultSet rs, int rowNum) throws java.sql.SQLException {
        return new TradeRecord(rs.getLong("id"), rs.getLong("buyer_id"), rs.getString("buyer_nickname"),
                rs.getString("external_trade_id"), rs.getString("currency"),
                rs.getString("status"), rs.getString("buyer_memo"), rs.getString("seller_memo"),
                rs.getString("shipping_address_json"), instant(rs.getTimestamp("created_at")),
                instant(rs.getTimestamp("paid_at")), instant(rs.getTimestamp("completed_at")));
    }

    /** Loads child rows only after the parent ResultSet has been closed. */
    private Trade toAggregate(TradeRecord row) {
        try {
            ShippingAddress address = json.readValue(row.shippingAddressJson(), ShippingAddress.class);
            List<Order> orders = jdbc.query("""
                select item_id, sku_id, seller_id, title, picture_url, unit_price,
                       quantity, tax_rate_basis_points, shipping_fee
                from trade_order where trade_id = ? order by id
                """, (rs, index) -> new Order(
                    rs.getLong("item_id"), rs.getLong("sku_id"), rs.getLong("seller_id"),
                    rs.getString("title"), rs.getString("picture_url"), rs.getBigDecimal("unit_price"),
                    rs.getInt("quantity"), rs.getInt("tax_rate_basis_points"), rs.getBigDecimal("shipping_fee")),
                    row.id());
            return Trade.restore(row.id(), row.buyerId(), row.buyerNickname(), row.externalTradeId(),
                    row.currency(), orders, address, row.buyerMemo(), row.sellerMemo(),
                    TradeStatus.valueOf(row.status()), row.createdAt(), row.paidAt(), row.completedAt());
        } catch (JsonProcessingException exception) {
            throw new IllegalStateException("Unable to deserialize persisted shipping address", exception);
        }
    }

    private String writeJson(Object value) {
        try { return json.writeValueAsString(value); }
        catch (JsonProcessingException exception) { throw new IllegalStateException("Unable to serialize shipping address", exception); }
    }

    private static Timestamp timestamp(Instant value) { return value == null ? null : Timestamp.from(value); }
    private static Instant instant(Timestamp value) { return value == null ? null : value.toInstant(); }

    private record TradeRecord(long id, long buyerId, String buyerNickname, String externalTradeId,
                               String currency, String status, String buyerMemo, String sellerMemo,
                               String shippingAddressJson, Instant createdAt, Instant paidAt, Instant completedAt) {}
}