package com.aspros.trade.api;

import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
public class TradeHealthController {
    private final JdbcTemplate jdbc;

    public TradeHealthController(JdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    @GetMapping("/health/live")
    public Object live() {
        return java.util.Map.of("service", "trade", "status", "ok");
    }

    @GetMapping("/health/ready")
    public org.springframework.http.ResponseEntity<?> ready() {
        try {
            jdbc.queryForObject("select 1", Integer.class);
            return org.springframework.http.ResponseEntity.ok(java.util.Map.of("service", "trade", "database", "ready"));
        } catch (Exception exception) {
            return org.springframework.http.ResponseEntity.status(503)
                    .body(java.util.Map.of("service", "trade", "database", "unavailable"));
        }
    }
}