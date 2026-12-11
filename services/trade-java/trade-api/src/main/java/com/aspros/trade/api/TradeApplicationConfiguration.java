package com.aspros.trade.api;

import com.aspros.trade.application.port.CatalogPort;
import com.aspros.trade.application.port.CurrentActor;
import com.aspros.trade.application.service.TradeApplicationService;
import com.aspros.trade.domain.port.TradeRepository;
import com.aspros.trade.domain.port.TradeUnitOfWork;
import org.springframework.boot.autoconfigure.condition.ConditionalOnBean;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

@Configuration
public class TradeApplicationConfiguration {
    @Bean
    @ConditionalOnBean({CatalogPort.class, CurrentActor.class})
    TradeApplicationService tradeApplicationService(TradeRepository trades,
                                                    TradeUnitOfWork unitOfWork,
                                                    CatalogPort catalog,
                                                    CurrentActor actor) {
        return new TradeApplicationService(trades, unitOfWork, catalog, actor);
    }
}