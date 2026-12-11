package com.aspros.trade.application.service;

import com.aspros.trade.application.command.CreateTradeCommand;
import com.aspros.trade.application.port.CatalogPort;
import com.aspros.trade.application.port.CurrentActor;
import com.aspros.trade.domain.model.ShippingAddress;
import com.aspros.trade.domain.model.Trade;
import com.aspros.trade.domain.port.TradeRepository;
import com.aspros.trade.domain.port.TradeUnitOfWork;
import org.junit.jupiter.api.Test;
import java.math.BigDecimal;
import java.util.List;
import java.util.Optional;
import static org.junit.jupiter.api.Assertions.*;

class TradeApplicationServiceTest {
    @Test void usesCatalogPriceAndCalculatesAmounts() {
        var repo = new FakeTradeRepository();
        CatalogPort catalog = (skuIds, buyerId) -> List.of(new CatalogPort.SkuSnapshot(
                10, 20, 30, "seller", "item", null, new BigDecimal("12.00"),
                10, 1300, new BigDecimal("2.00"), "CNY", false, false));
        CurrentActor actor = new CurrentActor() {
            public long requireUserId() { return 1; }
            public String requireNickname() { return "buyer"; }
        };
        TradeUnitOfWork unit = new TradeUnitOfWork() {
            public <T> T inTransaction(Work<T> work) { return work.execute(); }
        };
        var service = new TradeApplicationService(repo, unit, catalog, actor);
        var command = new CreateTradeCommand("outer-1", "CNY", List.of(new CreateTradeCommand.Line(20, 2)),
                new ShippingAddress("buyer", "Zhejiang", "Hangzhou", "Xihu",
                        "Road 1", "310000", "13800000000", null, null), null);

        Trade trade = service.create(command);
        assertEquals(new BigDecimal("24.00"), trade.totalFee());
        assertEquals(new BigDecimal("3.12"), trade.taxFee());
        assertEquals(new BigDecimal("2.00"), trade.shippingFee());
        assertEquals(new BigDecimal("29.12"), trade.payment());
    }

    @Test void rejectsMixedSellerItemsBeforePersisting() {
        var repo = new FakeTradeRepository();
        CatalogPort catalog = (skuIds, buyerId) -> List.of(
                new CatalogPort.SkuSnapshot(10, 20, 30, "seller-a", "a", null, BigDecimal.ONE, 5, 0, BigDecimal.ZERO, "CNY", false, false),
                new CatalogPort.SkuSnapshot(11, 21, 31, "seller-b", "b", null, BigDecimal.ONE, 5, 0, BigDecimal.ZERO, "CNY", false, false));
        CurrentActor actor = new CurrentActor() {
            public long requireUserId() { return 1; }
            public String requireNickname() { return "buyer"; }
        };
        TradeUnitOfWork unit = new TradeUnitOfWork() {
            public <T> T inTransaction(Work<T> work) { return work.execute(); }
        };
        var service = new TradeApplicationService(repo, unit, catalog, actor);
        var command = new CreateTradeCommand("outer-2", "CNY",
                List.of(new CreateTradeCommand.Line(20, 1), new CreateTradeCommand.Line(21, 1)),
                new ShippingAddress("buyer", "Zhejiang", "Hangzhou", "Xihu",
                        "Road 1", "310000", "13800000000", null, null), null);
        assertThrows(IllegalArgumentException.class, () -> service.create(command));
        assertNull(repo.saved);
    }

    private static final class FakeTradeRepository implements TradeRepository {
        private Trade saved;
        public Optional<Trade> findByBuyerAndExternalTradeId(long buyerId, String externalTradeId) { return Optional.empty(); }
        public Optional<Trade> findById(long tradeId) { return Optional.empty(); }
        public Trade save(Trade trade) { saved = trade; return trade; }
    }
}