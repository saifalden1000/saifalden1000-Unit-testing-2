
using FluentAssertions;
using Moq;
using Simulation.Checkout.Application;
using Simulation.Checkout.Application.Abstractions;
using Simulation.Checkout.Domain;
using Simulation.Checkout.Domain.Exceptions;
using AutoFixture;
using Bogus;

namespace Simulation.Checkout.Tests;

public class CheckoutServiceTests
{
    private readonly Mock<IOrderRepository> _orderRepository = new();
    private readonly Mock<IInventoryService> _inventoryService = new();
    private readonly Mock<INotificationService> _notificationService = new();

    public CheckoutServiceTests()
    {
        _inventoryService
            .Setup(x => x.IsAvailableAsync(
                It.IsAny<Guid>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _orderRepository
            .Setup(x => x.SaveAsync(
                It.IsAny<Order>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _notificationService
            .Setup(x => x.SendOrderConfirmationAsync(
                It.IsAny<CheckoutReceipt>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private CheckoutService CreateSut()
    {
        return new CheckoutService(
            _orderRepository.Object,
            _inventoryService.Object,
            _notificationService.Object);
    }

    private static Order CreateOrder(params OrderItem[] items)
    {
        return new Order
        {
            CustomerName = "Test Customer",
            CustomerEmail = "test@example.com",
            Items = items
        };
    }

    private static OrderItem CreateItem(
        string productName = "Test Product",
        decimal unitPrice = 100m,
        int quantity = 1)
    {
        return new OrderItem
        {
            ProductId = Guid.NewGuid(),
            ProductName = productName,
            UnitPrice = unitPrice,
            Quantity = quantity
        };
    }



    [Fact]
    public async Task CheckoutAsync_WhenOrderHasNoItems_ShouldThrowEmptyOrderException()
    {
      
        var sut = CreateSut();
        var order = CreateOrder();

      
        Func<Task> act = () => sut.CheckoutAsync(order);

 
        await act.Should().ThrowAsync<EmptyOrderException>();
    }

 

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task CheckoutAsync_WhenQuantityIsNotPositive_ShouldThrowInvalidQuantityExceptionWithProductName(
        int quantity)
    {

        var sut = CreateSut();
        var order = CreateOrder(
            CreateItem(productName: "Laptop", quantity: quantity));

    
        Func<Task> act = () => sut.CheckoutAsync(order);

     
        var exception = await act.Should()
            .ThrowAsync<InvalidQuantityException>();

        exception.Which.Message.Should().Contain("Laptop");
    }



    [Fact]
    public async Task CheckoutAsync_WhenPriceIsNegative_ShouldThrowInvalidPriceException()
    {

        var sut = CreateSut();
        var order = CreateOrder(
            CreateItem(unitPrice: -0.01m));

    
        Func<Task> act = () => sut.CheckoutAsync(order);

   
        await act.Should().ThrowAsync<InvalidPriceException>();
    }



    [Fact]
    public async Task CheckoutAsync_WhenPriceIsZero_ShouldCompleteSuccessfully()
    {
     
        var sut = CreateSut();
        var order = CreateOrder(
            CreateItem(unitPrice: 0m));

     
        var receipt = await sut.CheckoutAsync(order);

   
        receipt.Should().NotBeNull();
        receipt.Subtotal.Should().Be(0m);
        receipt.Discount.Should().Be(0m);
        receipt.Total.Should().Be(0m);
    }

  

    [Theory]
    [InlineData(999.99, 0)]
    [InlineData(1000, 100)]
    [InlineData(1500, 100)]
    public void CalculateDiscount_WhenSubtotalChanges_ShouldReturnExpectedDiscount(
        decimal subtotal,
        decimal expectedDiscount)
    {
   

  
        var discount = CheckoutService.CalculateDiscount(subtotal);

    
        discount.Should().Be(expectedDiscount);
    }

  

    [Theory]
    [InlineData("A", 700, 0, 700)]
    [InlineData("C", 1500, 100, 1400)]
    public async Task CheckoutAsync_WhenProcessingExampleOrder_ShouldReturnCorrectTotals(
        string example,
        decimal expectedSubtotal,
        decimal expectedDiscount,
        decimal expectedTotal)
    {
 
        var sut = CreateSut();

        var order = example switch
        {
            "A" => CreateOrder(
                CreateItem(unitPrice: 150m, quantity: 2),
                CreateItem(unitPrice: 400m, quantity: 1)),

            "C" => CreateOrder(
                CreateItem(unitPrice: 500m, quantity: 3)),

            _ => throw new ArgumentException("Unknown example.")
        };


        var receipt = await sut.CheckoutAsync(order);

        receipt.Subtotal.Should().Be(expectedSubtotal);
        receipt.Discount.Should().Be(expectedDiscount);
        receipt.Total.Should().Be(expectedTotal);
    }

    [Fact]
    public async Task CheckoutAsync_WhenOrderIsValid_ShouldSaveOrderAndSendConfirmation()
    {
        var sut = CreateSut();
        var order = CreateOrder(
            CreateItem(unitPrice: 500m, quantity: 2));

        CheckoutReceipt? sentReceipt = null;

        _notificationService
            .Setup(x => x.SendOrderConfirmationAsync(
                It.IsAny<CheckoutReceipt>(),
                It.IsAny<CancellationToken>()))
            .Callback<CheckoutReceipt, CancellationToken>(
                (receipt, _) => sentReceipt = receipt)
            .Returns(Task.CompletedTask);

        var receipt = await sut.CheckoutAsync(order);

        receipt.Should().NotBeNull();
        sentReceipt.Should().BeSameAs(receipt);

        _orderRepository.Verify(
            x => x.SaveAsync(order, It.IsAny<CancellationToken>()),
            Times.Once);

        _notificationService.Verify(
            x => x.SendOrderConfirmationAsync(
                It.IsAny<CheckoutReceipt>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CheckoutAsync_WhenItemIsOutOfStock_ShouldThrowAndNotSaveOrNotify()
    {
        var sut = CreateSut();
        var order = CreateOrder(CreateItem());

        _inventoryService
            .Setup(x => x.IsAvailableAsync(
                It.IsAny<Guid>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        Func<Task> act = () => sut.CheckoutAsync(order);

        await act.Should().ThrowAsync<InsufficientInventoryException>();

        _orderRepository.Verify(
            x => x.SaveAsync(
                It.IsAny<Order>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _notificationService.Verify(
            x => x.SendOrderConfirmationAsync(
                It.IsAny<CheckoutReceipt>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task CheckoutAsync_WhenOrderValidationFails_ShouldNotCheckInventoryOrSaveOrNotify()
    {
        var sut = CreateSut();
        var order = CreateOrder(CreateItem(quantity: 0));

        Func<Task> act = () => sut.CheckoutAsync(order);

        await act.Should().ThrowAsync<InvalidQuantityException>();

        _inventoryService.Verify(
            x => x.IsAvailableAsync(
                It.IsAny<Guid>(),
                It.IsAny<int>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _orderRepository.Verify(
            x => x.SaveAsync(
                It.IsAny<Order>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _notificationService.Verify(
            x => x.SendOrderConfirmationAsync(
                It.IsAny<CheckoutReceipt>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }



    [Fact]
    public async Task CheckoutAsync_WhenOrderIsCreatedWithAutoFixture_ShouldSucceed()
    {
        var sut = CreateSut();
        var fixture = new Fixture();

        fixture.Customize<OrderItem>(composer => composer
            .With(x => x.UnitPrice, 100m)
            .With(x => x.Quantity, 2));

        var order = fixture.Build<Order>()
            .With(x => x.Items, new[] { fixture.Create<OrderItem>() })
            .Create();

        var receipt = await sut.CheckoutAsync(order);

        receipt.Should().NotBeNull();
        receipt.Subtotal.Should().Be(200m);
        receipt.Total.Should().Be(200m);
    }

    [Fact]
    public async Task CheckoutAsync_WhenCustomerIsGeneratedWithBogus_ShouldReturnSameCustomerDetails()
    {
        var sut = CreateSut();

        Randomizer.Seed = new Random(12345);
        var faker = new Faker("en");

        var customerName = faker.Name.FullName();
        var customerEmail = faker.Internet.Email();


        var order = new Order
        {
            CustomerName = customerName,
            CustomerEmail = customerEmail,
            Items = new[] { CreateItem(unitPrice: 500m, quantity: 2) }
        };

        var receipt = await sut.CheckoutAsync(order);

        receipt.CustomerName.Should().Be(customerName);
        receipt.CustomerEmail.Should().Be(customerEmail);
    }


}
