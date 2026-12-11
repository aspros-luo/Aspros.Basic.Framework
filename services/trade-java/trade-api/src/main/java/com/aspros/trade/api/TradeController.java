package com.aspros.trade.api;

import com.aspros.trade.application.command.CreateTradeCommand;
import com.aspros.trade.application.service.TradeApplicationService;
import com.aspros.trade.domain.model.ShippingAddress;
import com.aspros.trade.domain.model.Trade;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotEmpty;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Positive;
import org.springframework.boot.autoconfigure.condition.ConditionalOnBean;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

import java.math.BigDecimal;
import java.time.Instant;
import java.util.List;

@RestController
@RequestMapping("/api/trades")
@ConditionalOnBean(TradeApplicationService.class)
public class TradeController {
    private final TradeApplicationService trades;

    public TradeController(TradeApplicationService trades) {
        this.trades = trades;
    }

    @PostMapping
    @ResponseStatus(HttpStatus.CREATED)
    public TradeResponse create(@Valid @RequestBody CreateTradeRequest request) {
        var lines = request.lines().stream()
                .map(line -> new CreateTradeCommand.Line(line.skuId(), line.quantity()))
                .toList();
        var address = new ShippingAddress(request.shippingAddress().receiverName(),
                request.shippingAddress().state(), request.shippingAddress().city(),
                request.shippingAddress().district(), request.shippingAddress().address(),
                request.shippingAddress().zip(), request.shippingAddress().mobile(),
                request.shippingAddress().phone(), request.shippingAddress().identityId());
        Trade trade = trades.create(new CreateTradeCommand(request.externalTradeId(),
                request.currency(), lines, address, request.buyerMemo()));
        return TradeResponse.from(trade);
    }

    @PutMapping("/{tradeId}/cancel")
    public TradeResponse cancel(@PathVariable @Positive long tradeId) {
        return TradeResponse.from(trades.cancel(tradeId));
    }

    public record CreateTradeRequest(
            @NotBlank String externalTradeId,
            @NotBlank String currency,
            @NotEmpty List<@Valid LineRequest> lines,
            @NotNull @Valid AddressRequest shippingAddress,
            String buyerMemo) {}

    public record LineRequest(@Positive long skuId, @Positive int quantity) {}

    public record AddressRequest(
            @NotBlank String receiverName,
            String state, String city, String district,
            @NotBlank String address, String zip,
            String mobile, String phone, String identityId) {}

    public record TradeResponse(
            Long id, String status, BigDecimal totalFee, BigDecimal taxFee,
            BigDecimal shippingFee, BigDecimal payment, Instant createdAt) {
        static TradeResponse from(Trade trade) {
            return new TradeResponse(trade.id(), trade.status().name(), trade.totalFee(),
                    trade.taxFee(), trade.shippingFee(), trade.payment(), trade.createdAt());
        }
    }
}