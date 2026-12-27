
using EnterprisePlatform.Application.Abstractions.Persistence;
using EnterprisePlatform.Application.Abstractions.Products;
using EnterprisePlatform.Application.Exceptions;
using EnterprisePlatform.Application.Features.Products.CreateProduct;
using EnterprisePlatform.Domain.Entities;
using Moq;
using Xunit;

namespace EnterprisePlatform.UnitTests.Application.Commands.Products;

public class CreateProductHandlerTests
{
    private readonly Mock<IProductService> _productServiceMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly CreateProductHandler _handler;

    public CreateProductHandlerTests()
    {
        _productServiceMock = new Mock<IProductService>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();

        _handler = new CreateProductHandler(
            _productServiceMock.Object,
            _unitOfWorkMock.Object);
    }

    private static CreateProductCommand CreatePhysicalCommand()
    {
        return new CreateProductCommand(
            "Keyboard",
            "Mechanical Keyboard",
            "KB-001",
            ProductType.Physical,
            299.90m,
            10);
    }

    private static CreateProductCommand CreateDigitalCommand()
    {
        return new CreateProductCommand(
            "Ebook",
            "Programming Ebook",
            "EB-001",
            ProductType.Digital,
            49.90m,
            null);
    }

    private static Product CreatePhysicalProduct()
    {
        return new Product(
            "Keyboard",
            "Mechanical Keyboard",
            "KB-001",
            ProductType.Physical,
            299.90m,
            10);
    }

    private static Product CreateDigitalProduct()
    {
        return new Product(
            "Ebook",
            "Programming Ebook",
            "EB-001",
            ProductType.Digital,
            49.90m,
            null);
    }

    [Fact]
    public async Task Handle_ValidPhysicalProduct_ShouldCreateProduct()
    {
        // Arrange
        var command = CreatePhysicalCommand();
        var product = CreatePhysicalProduct();

        _productServiceMock
            .Setup(x => x.ExistsBySkuAsync(
                command.SKU,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _productServiceMock
            .Setup(x => x.AddAsync(
                It.IsAny<Product>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(product);

        _unitOfWorkMock
            .Setup(x => x.SaveChangesAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        var result = await _handler.Handle(
            command,
            CancellationToken.None);

        // Assert
        Assert.Equal(product.Id, result.Id);
        Assert.Equal("Keyboard", result.Name);
        Assert.Equal("KB-001", result.Sku);
        Assert.Equal(ProductType.Physical, result.ProductType);
        Assert.Equal(10, result.StockQuantity);

        _productServiceMock.Verify(
            x => x.AddAsync(
                It.IsAny<Product>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _unitOfWorkMock.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_ValidDigitalProduct_ShouldCreateProduct()
    {
        // Arrange
        var command = CreateDigitalCommand();
        var product = CreateDigitalProduct();

        _productServiceMock
            .Setup(x => x.ExistsBySkuAsync(
                command.SKU,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _productServiceMock
            .Setup(x => x.AddAsync(
                It.IsAny<Product>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(product);

        _unitOfWorkMock
            .Setup(x => x.SaveChangesAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        var result = await _handler.Handle(
            command,
            CancellationToken.None);

        // Assert
        Assert.Equal(ProductType.Digital, result.ProductType);
        Assert.Null(result.StockQuantity);

        _unitOfWorkMock.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_DuplicateSku_ShouldThrowConflictException()
    {
        // Arrange
        var command = CreatePhysicalCommand();

        _productServiceMock
            .Setup(x => x.ExistsBySkuAsync(
                command.SKU,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => _handler.Handle(command, CancellationToken.None));

        // Assert
        Assert.Contains(command.SKU, exception.Message);

        _productServiceMock.Verify(
            x => x.AddAsync(
                It.IsAny<Product>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _unitOfWorkMock.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_SkuWithWhitespace_ShouldNormalizeSku()
    {
        // Arrange
        var command = CreatePhysicalCommand() with
        {
            SKU = " KB-001 "
        };

        Product? capturedProduct = null;

        _productServiceMock
            .Setup(x => x.ExistsBySkuAsync(
                "KB-001",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _productServiceMock
            .Setup(x => x.AddAsync(
                It.IsAny<Product>(),
                It.IsAny<CancellationToken>()))
            .Callback<Product, CancellationToken>((product, _) =>
                capturedProduct = product)
            .ReturnsAsync(() => capturedProduct!);

        _unitOfWorkMock
            .Setup(x => x.SaveChangesAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        await _handler.Handle(command, CancellationToken.None);

        // Assert
        Assert.NotNull(capturedProduct);
        Assert.Equal("KB-001", capturedProduct.Sku);

        _productServiceMock.Verify(
            x => x.ExistsBySkuAsync(
                "KB-001",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_SaveChangesFails_ShouldPropagateException()
    {
        // Arrange
        var command = CreatePhysicalCommand();
        var product = CreatePhysicalProduct();

        _productServiceMock
            .Setup(x => x.ExistsBySkuAsync(
                command.SKU,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _productServiceMock
            .Setup(x => x.AddAsync(
                It.IsAny<Product>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(product);

        _unitOfWorkMock
            .Setup(x => x.SaveChangesAsync(
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database failure"));

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _handler.Handle(command, CancellationToken.None));
    }
}
