
using EnterprisePlatform.Application.Features.Products.CreateProduct;
using EnterprisePlatform.Domain.Entities;
using FluentValidation.TestHelper;
using Xunit;

namespace EnterprisePlatform.UnitTests.Application.Validators;

public class CreateProductValidatorTests
{
    private readonly CreateProductValidator _validator = new();

    private static CreateProductCommand CreateValidPhysicalCommand()
    {
        return new CreateProductCommand(
            "Keyboard",
            "Mechanical Keyboard",
            "KB-001",
            ProductType.Physical,
            299.90m,
            10);
    }

    private static CreateProductCommand CreateValidDigitalCommand()
    {
        return new CreateProductCommand(
            "Ebook",
            "Programming Ebook",
            "EB-001",
            ProductType.Digital,
            49.90m,
            null);
    }

    [Fact]
    public void Validate_ValidPhysicalProduct_ShouldNotHaveValidationErrors()
    {
        var command = CreateValidPhysicalCommand();

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_ValidDigitalProduct_ShouldNotHaveValidationErrors()
    {
        var command = CreateValidDigitalCommand();

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_EmptyName_ShouldHaveValidationError()
    {
        var command = CreateValidPhysicalCommand() with
        {
            Name = ""
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public void Validate_WhitespaceName_ShouldHaveValidationError()
    {
        var command = CreateValidPhysicalCommand() with
        {
            Name = "   "
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public void Validate_NameExceedsMaxLength_ShouldHaveValidationError()
    {
        var command = CreateValidPhysicalCommand() with
        {
            Name = new string('A', 101)
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public void Validate_DescriptionExceedsMaxLength_ShouldHaveValidationError()
    {
        var command = CreateValidPhysicalCommand() with
        {
            Description = new string('A', 101)
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Description);
    }

    [Fact]
    public void Validate_EmptySku_ShouldHaveValidationError()
    {
        var command = CreateValidPhysicalCommand() with
        {
            SKU = ""
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.SKU);
    }

    [Fact]
    public void Validate_WhitespaceSku_ShouldHaveValidationError()
    {
        var command = CreateValidPhysicalCommand() with
        {
            SKU = "   "
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.SKU);
    }

    [Fact]
    public void Validate_InvalidProductType_ShouldHaveValidationError()
    {
        var command = CreateValidPhysicalCommand() with
        {
            ProductType = (ProductType)999
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.ProductType);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Validate_InvalidPrice_ShouldHaveValidationError(decimal price)
    {
        var command = CreateValidPhysicalCommand() with
        {
            Price = price
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Price);
    }

    [Fact]
    public void Validate_PhysicalProductWithNullStock_ShouldHaveValidationError()
    {
        var command = CreateValidPhysicalCommand() with
        {
            StockQuantity = null
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.StockQuantity);
    }

    [Fact]
    public void Validate_PhysicalProductWithNegativeStock_ShouldHaveValidationError()
    {
        var command = CreateValidPhysicalCommand() with
        {
            StockQuantity = -1
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.StockQuantity);
    }

    [Fact]
    public void Validate_DigitalProductWithStock_ShouldHaveValidationError()
    {
        var command = CreateValidDigitalCommand() with
        {
            StockQuantity = 10
        };

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.StockQuantity);
    }

    [Fact]
    public void Validate_PhysicalProductWithZeroStock_ShouldNotHaveValidationErrors()
    {
        var command = CreateValidPhysicalCommand() with
        {
            StockQuantity = 0
        };

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }
}
