
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Infrastructure.Persistence.Repositories;
using EnterprisePlatform.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace EnterprisePlatform.IntegrationTests.Persistence.Products;

[Collection("PostgreSQL")]
public class ProductRepositoryTests
{
    private readonly PostgreSqlFixture _fixture;

    public ProductRepositoryTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    private static Product CreatePhysicalProduct(
        string sku = "KB-001")
    {
        return new Product(
            "Keyboard",
            "Mechanical Keyboard",
            sku,
            ProductType.Physical,
            299.90m,
            10);
    }

    private async Task ClearProductsAsync()
    {
        await using var dbContext = _fixture.CreateDbContext();

        await dbContext.Products.ExecuteDeleteAsync();
    }

    [Fact]
    public async Task AddAsync_ValidProduct_ShouldPersistProduct()
    {
        await ClearProductsAsync();

        await using var dbContext = _fixture.CreateDbContext();

        var repository = new ProductRepository(dbContext);
        var product = CreatePhysicalProduct();

        await repository.AddAsync(product, CancellationToken.None);

        await dbContext.SaveChangesAsync();

        await using var verifyContext = _fixture.CreateDbContext();

        var savedProduct = await verifyContext.Products
            .FirstOrDefaultAsync(x => x.Sku == "KB-001");

        Assert.NotNull(savedProduct);
        Assert.Equal("Keyboard", savedProduct.Name);
        Assert.Equal(299.90m, savedProduct.Price);
        Assert.Equal(10, savedProduct.StockQuantity);
    }

    [Fact]
    public async Task ExistsBySkuAsync_ExistingSku_ShouldReturnTrue()
    {
        await ClearProductsAsync();

        await using var dbContext = _fixture.CreateDbContext();

        dbContext.Products.Add(CreatePhysicalProduct());

        await dbContext.SaveChangesAsync();

        var repository = new ProductRepository(dbContext);

        var result = await repository.ExistsBySkuAsync(
            "KB-001",
            CancellationToken.None);

        Assert.True(result);
    }

    [Fact]
    public async Task ExistsBySkuAsync_NonExistingSku_ShouldReturnFalse()
    {
        await ClearProductsAsync();

        await using var dbContext = _fixture.CreateDbContext();

        var repository = new ProductRepository(dbContext);

        var result = await repository.ExistsBySkuAsync(
            "UNKNOWN-001",
            CancellationToken.None);

        Assert.False(result);
    }

    [Fact]
    public async Task ExistsBySkuAsync_DifferentCase_ShouldReturnTrue()
    {
        await ClearProductsAsync();

        await using var dbContext = _fixture.CreateDbContext();

        dbContext.Products.Add(CreatePhysicalProduct("KB-001"));

        await dbContext.SaveChangesAsync();

        var repository = new ProductRepository(dbContext);

        var result = await repository.ExistsBySkuAsync(
            "kb-001",
            CancellationToken.None);

        Assert.True(result);
    }

    [Fact]
    public async Task AddAsync_DuplicateSku_ShouldThrowUniqueViolation()
    {
        await ClearProductsAsync();

        await using var dbContext = _fixture.CreateDbContext();

        dbContext.Products.Add(CreatePhysicalProduct("KB-001"));

        await dbContext.SaveChangesAsync();

        dbContext.Products.Add(
            CreatePhysicalProduct("KB-001"));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync());

        Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal(
            PostgresErrorCodes.UniqueViolation,
            ((PostgresException)exception.InnerException!).SqlState);
    }

    [Fact]
    public async Task AddAsync_CaseInsensitiveDuplicateSku_ShouldThrowUniqueViolation()
    {
        await ClearProductsAsync();

        await using var dbContext = _fixture.CreateDbContext();

        dbContext.Products.Add(CreatePhysicalProduct("KB-001"));

        await dbContext.SaveChangesAsync();

        dbContext.Products.Add(
            CreatePhysicalProduct("kb-001"));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync());

        var postgresException =
            Assert.IsType<PostgresException>(exception.InnerException);

        Assert.Equal(
            PostgresErrorCodes.UniqueViolation,
            postgresException.SqlState);
    }
}
