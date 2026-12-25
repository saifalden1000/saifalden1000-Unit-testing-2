
using Moq;
using Simulation.Checkout.Application;
using Simulation.Checkout.Application.Abstractions;
using Simulation.Checkout.Domain;
using VerifyTests;
using VerifyXunit;

namespace Simulation.Checkout.Tests;

public class ReceiptSnapshotTests
{
    [Fact]
    public async Task CheckoutAsync_WhenProcessingExampleC_ShouldMatchSnapshot()
    {
        var orderRepository = new Mock<IOrderRepository>();
        var inventoryService = new Mock<IInventoryService>();
        var notificationService = new Mock<INotificationService>();

        inventoryService
            .Setup(x => x.IsAvailableAsync(
                It.IsAny<Guid>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        orderRepository
            .Setup(x => x.SaveAsync(
                It.IsAny<Order>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        notificationService
            .Setup(x => x.SendOrderConfirmationAsync(
                It.IsAny<CheckoutReceipt>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var sut = new CheckoutService(
            orderRepository.Object,
            inventoryService.Object,
            notificationService.Object);

        var order = new Order
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            CustomerName = "Snapshot Customer",
            CustomerEmail = "snapshot@example.com",
            Items = new[]
            {
                new OrderItem
                {
                    ProductId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                    ProductName = "Laptop",
                    UnitPrice = 500m,
                    Quantity = 3
                }
            }
        };

        var receipt = await sut.CheckoutAsync(order);

        var settings = new VerifySettings();

        settings.IgnoreMembers<CheckoutReceipt>(
            x => x.OrderId,
            x => x.CreatedAt);

        await Verify(receipt, settings);
    }
}
