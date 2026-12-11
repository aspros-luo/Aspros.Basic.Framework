package com.aspros.trade.infrastructure.config;

import com.fasterxml.jackson.databind.ObjectMapper;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.context.annotation.Primary;

@Configuration
public class TradeInfrastructureConfiguration {
    @Bean
    @Primary
    ObjectMapper tradeObjectMapper() {
        return new ObjectMapper().findAndRegisterModules();
    }
}