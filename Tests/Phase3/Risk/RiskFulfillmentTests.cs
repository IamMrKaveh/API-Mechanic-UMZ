using Application.Notification.Contracts;
using Application.Order.Features.Commands.MarkOrderAsShipped;
using Application.Order.Features.Commands.UpdateOrderStatus;
using Application.Risk.Contracts;
using Domain.Order.Interfaces;
using Domain.Order.ValueObjects;
using Domain.Payment.ValueObjects;
using Domain.User.ValueObjects;
using SharedKernel.Exceptions;
using SharedKernel.Results;
using Tests.TestInfrastructure.Assertions;
using Tests.TestInfrastructure.Builders;
using Orders = Domain.Order.Aggregates.Order;

namespace Tests.Phase3.Risk;

public class RiskFulfillmentTests
{
    private readonly IOrderRepository _orderRepository = Substitute.For<IOrderRepository>();
    private readonly INotificationService _notificationService = Substitute.For<INotificationService>();
    private readonly IOrderRiskService _riskService = Substitute.For<IOrderRiskService>();

    private static Orders OrderInProcessingState()
    {
        var order = new OrderBuilder().Build();
        order.MoveToPending();
        order.MarkAsPaid(PaymentTransactionId.From(Guid.NewGuid()));
        order.StartProcessing();
        return order;
    }

    [Fact]
    public async Task MarkOrderAsShipped_WhenTheOrderIsHeldForRiskReview_BlocksShipment()
    {
        var order = OrderInProcessingState();
        _orderRepository.FindByIdAsync(Arg.Any<OrderId>(), Arg.Any<CancellationToken>()).Returns(order);
        _riskService.IsFulfillmentHeldAsync(order.Id.Value, Arg.Any<CancellationToken>()).Returns(true);
        var sut = new MarkOrderAsShippedHandler(_orderRepository, _riskService);

        var result = await sut.Handle(new MarkOrderAsShippedCommand(order.Id.Value, null), CancellationToken.None);

        result.ShouldFailWith(ErrorCode.BusinessRule);
        order.IsShipped.ShouldBeFalse();
        order.Status.ShouldBe(OrderStatusValue.Processing);
        _orderRepository.DidNotReceive().Update(Arg.Any<Orders>(), Arg.Any<byte[]?>());
    }

    [Fact]
    public async Task MarkOrderAsShipped_WhenNotHeld_ShipsTheOrder()
    {
        var order = OrderInProcessingState();
        _orderRepository.FindByIdAsync(Arg.Any<OrderId>(), Arg.Any<CancellationToken>()).Returns(order);
        _riskService.IsFulfillmentHeldAsync(order.Id.Value, Arg.Any<CancellationToken>()).Returns(false);
        var sut = new MarkOrderAsShippedHandler(_orderRepository, _riskService);

        var result = await sut.Handle(new MarkOrderAsShippedCommand(order.Id.Value, null), CancellationToken.None);

        result.ShouldBeSuccess();
        order.IsShipped.ShouldBeTrue();
        _orderRepository.Received(1).Update(order, null);
    }

    [Fact]
    public async Task UpdateOrderStatus_ToShipped_WhenTheOrderIsHeld_BlocksTheTransition()
    {
        var order = OrderInProcessingState();
        _orderRepository.FindByIdAsync(Arg.Any<OrderId>(), Arg.Any<CancellationToken>()).Returns(order);
        _riskService.IsFulfillmentHeldAsync(order.Id.Value, Arg.Any<CancellationToken>()).Returns(true);
        var sut = new UpdateOrderStatusHandler(_orderRepository, _notificationService, _riskService);

        var result = await sut.Handle(new UpdateOrderStatusCommand(order.Id.Value, "Shipped", "AA=="), CancellationToken.None);

        result.ShouldFailWith(ErrorCode.BusinessRule);
        order.Status.ShouldBe(OrderStatusValue.Processing);
        _orderRepository.DidNotReceive().Update(Arg.Any<Orders>(), Arg.Any<byte[]?>());
        await _notificationService.DidNotReceive().SendOrderStatusNotificationAsync(
            Arg.Any<UserId>(),
            Arg.Any<OrderId>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateOrderStatus_ToShipped_WhenNotHeld_MovesTheOrderAndNotifies()
    {
        var order = OrderInProcessingState();
        _orderRepository.FindByIdAsync(Arg.Any<OrderId>(), Arg.Any<CancellationToken>()).Returns(order);
        _riskService.IsFulfillmentHeldAsync(order.Id.Value, Arg.Any<CancellationToken>()).Returns(false);
        var sut = new UpdateOrderStatusHandler(_orderRepository, _notificationService, _riskService);

        var result = await sut.Handle(new UpdateOrderStatusCommand(order.Id.Value, "Shipped", "AA=="), CancellationToken.None);

        result.ShouldBeSuccess();
        order.Status.ShouldBe(OrderStatusValue.Shipped);
        _orderRepository.Received(1).Update(order, Arg.Any<byte[]?>());
    }

    [Fact]
    public async Task UpdateOrderStatus_ToARefund_IsNotBlockedByARiskHold()
    {
        var order = new OrderBuilder().Build();
        order.MoveToPending();
        order.MarkAsPaid(PaymentTransactionId.From(Guid.NewGuid()));
        _orderRepository.FindByIdAsync(Arg.Any<OrderId>(), Arg.Any<CancellationToken>()).Returns(order);
        _riskService.IsFulfillmentHeldAsync(order.Id.Value, Arg.Any<CancellationToken>()).Returns(true);
        var sut = new UpdateOrderStatusHandler(_orderRepository, _notificationService, _riskService);

        var result = await sut.Handle(new UpdateOrderStatusCommand(order.Id.Value, "Refunded", "AA=="), CancellationToken.None);

        result.ShouldBeSuccess();
        order.Status.ShouldBe(OrderStatusValue.Refunded);
        await _riskService.DidNotReceive().IsFulfillmentHeldAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Order_RecordRiskSignals_StoresHashesAndTrimsValues()
    {
        var order = new OrderBuilder().Build();

        order.IpHash.ShouldBeNull();
        order.UserAgentHash.ShouldBeNull();

        order.RecordRiskSignals("  abc  ", " def ");

        order.IpHash.ShouldBe("abc");
        order.UserAgentHash.ShouldBe("def");

        order.RecordRiskSignals(null, "   ");

        order.IpHash.ShouldBeNull();
        order.UserAgentHash.ShouldBeNull();
    }

    [Fact]
    public void Order_RecordRiskSignals_RejectsHashesLongerThanSixtyFourCharacters()
    {
        var order = new OrderBuilder().Build();

        Should.Throw<DomainException>(() => order.RecordRiskSignals(new string('a', 65), null));
        Should.Throw<DomainException>(() => order.RecordRiskSignals(null, new string('b', 65)));

        order.IpHash.ShouldBeNull();
        order.UserAgentHash.ShouldBeNull();
    }
}
