
using EnterprisePlatform.Domain.Entities;
using Xunit;

namespace EnterprisePlatform.UnitTests.Domain.Entities;

public class ProductTests
{
    [Fact]
    public void Constructor_ValidPhysicalProduct_ShouldCreateProduct()
    {
        // Arrange
        var name = "Keyboard";
        var description = "Mechanical Keyboard";
        var sku = "KB-001";
        var productType = ProductType.Physical;
        var price = 299.90m;
        var stockQuantity = 10;

        // Act
        var product = new Product(
            name,
            description,
            sku,
            productType,
            price,
            stockQuantity);

        // Assert
        Assert.NotEqual(Guid.Empty, product.Id);
        Assert.Equal(name, product.Name);
        Assert.Equal(description, product.Description);
        Assert.Equal(sku, product.Sku);
        Assert.Equal(productType, product.ProductType);
        Assert.Equal(price, product.Price);
        Assert.Equal(stockQuantity, product.StockQuantity);
        Assert.Equal(ProductStatus.Draft, product.Status);
        Assert.Equal(DateTimeKind.Utc, product.CreatedAt.Kind);
        Assert.Null(product.UpdatedAt);
    }

    [Fact]
    public void Constructor_ValidDigitalProduct_ShouldCreateProduct()
    {
        // Arrange
        var name = "Ebook";
        var sku = "EB-001";
        var productType = ProductType.Digital;
        var price = 49.90m;

        // Act
        var product = new Product(
            name,
            null,
            sku,
            productType,
            price,
            null);

        // Assert
        Assert.NotEqual(Guid.Empty, product.Id);
        Assert.Equal(name, product.Name);
        Assert.Equal(sku, product.Sku);
        Assert.Equal(productType, product.ProductType);
        Assert.Equal(price, product.Price);
        Assert.Null(product.StockQuantity);
        Assert.Equal(ProductStatus.Draft, product.Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Constructor_InvalidPrice_ShouldThrowArgumentException(
        decimal price)
    {
        // Act & Assert
        Assert.Throws<ArgumentException>(() =>
            new Product(
                "Keyboard",
                null,
                "KB-001",
                ProductType.Physical,
                price,
                10));
    }

    [Fact]
    public void Constructor_PhysicalProductWithNullStock_ShouldThrowArgumentException()
    {
        // Act & Assert
        Assert.Throws<ArgumentException>(() =>
            new Product(
                "Keyboard",
                null,
                "KB-001",
                ProductType.Physical,
                299.90m,
                null));
    }

    [Fact]
    public void Constructor_PhysicalProductWithNegativeStock_ShouldThrowArgumentException()
    {
        // Act & Assert
        Assert.Throws<ArgumentException>(() =>
            new Product(
                "Keyboard",
                null,
                "KB-001",
                ProductType.Physical,
                299.90m,
                -1));
    }

    [Fact]
    public void Constructor_DigitalProductWithStock_ShouldThrowArgumentException()
    {
        // Act & Assert
        Assert.Throws<ArgumentException>(() =>
            new Product(
                "Ebook",
                null,
                "EB-001",
                ProductType.Digital,
                49.90m,
                10));
    }

    [Fact]
    public void Constructor_InvalidProductType_ShouldThrowArgumentException()
    {
        // Arrange
        var invalidProductType = (ProductType)999;

        // Act & Assert
        Assert.Throws<ArgumentException>(() =>
            new Product(
                "Keyboard",
                null,
                "KB-001",
                invalidProductType,
                299.90m,
                10));
    }

    [Fact]
    public void Constructor_PhysicalProductWithZeroStock_ShouldCreateProduct()
    {
        // Act
        var product = new Product(
            "Keyboard",
            null,
            "KB-001",
            ProductType.Physical,
            299.90m,
            0);

        // Assert
        Assert.Equal(0, product.StockQuantity);
    }
}
