
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Infrastructure.Persistence;
using EnterprisePlatform.IntegrationTests.Factories;
using EnterprisePlatform.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace EnterprisePlatform.IntegrationTests.Features.Products;

[Collection("PostgreSQL")]
public sealed class CreateProductIntegrationTests : IAsyncLifetime
{
    private readonly PostgreSqlFixture _fixture;

    private CustomWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    private const string Issuer = "EnterprisePlatform.Test";
    private const string Audience = "EnterprisePlatform.Test.Client";

    private const string SecretKey =
        "IntegrationTestSecretKeyMustBeAtLeast32Characters!";

    public CreateProductIntegrationTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync()
    {
        _factory = new CustomWebApplicationFactory(
            _fixture.ConnectionString);

        _client = _factory.CreateClient();

        Console.WriteLine(
            $"AddPersistence Connection: {new NpgsqlConnectionStringBuilder(_fixture.ConnectionString).Host} | " +
            $"{new NpgsqlConnectionStringBuilder(_fixture.ConnectionString).Database}");

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private static string GenerateToken()
    {
        var claims = new List<Claim>
        {
            new(
                ClaimTypes.NameIdentifier,
                Guid.NewGuid().ToString()),

            new(
                ClaimTypes.Email,
                "product-test@example.com"),

            new(
                ClaimTypes.Role,
                "User")
        };

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(SecretKey));

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(15),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }

    private void Authenticate()
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                GenerateToken());
    }

    private async Task ClearProductsAsync()
    {
        await using var dbContext = _fixture.CreateDbContext();

        var deleted = await dbContext.Products.ExecuteDeleteAsync();

        var remainingSkus = await dbContext.Products
            .AsNoTracking()
            .Select(x => x.Sku)
            .ToListAsync();
        Console.WriteLine(
            $"Deleted products: {deleted}");
        Console.WriteLine(
            $"Remaining products: {string.Join(", ", remainingSkus)}");
        Assert.Empty(remainingSkus);
    }

    private async Task DebugProductsAsync()
    {
        await using var fixtureDb = _fixture.CreateDbContext();
        var fixtureConnection = fixtureDb.Database.GetDbConnection();

        var fixtureSkus = await fixtureDb.Products
            .AsNoTracking()
            .Select(x => x.Sku)
            .ToListAsync();

        Console.WriteLine("Fixture SKUs: " + string.Join(", ", fixtureSkus));

        using var scope = _factory.Services.CreateScope();

        var apiDb = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();
        var apiConnection = apiDb.Database.GetDbConnection();

        var apiSkus = await apiDb.Products
            .AsNoTracking()
            .Select(x => x.Sku)
            .ToListAsync();

        Console.WriteLine("API SKUs: " + string.Join(", ", apiSkus));

        Console.WriteLine("===== DATABASE CONNECTION DEBUG =====");

        Console.WriteLine(
            $"Fixture DataSource: {fixtureConnection.DataSource}");

        Console.WriteLine(
            $"Fixture Database: {fixtureConnection.Database}");

        Console.WriteLine(
            $"API DataSource: {apiConnection.DataSource}");

        Console.WriteLine(
            $"API Database: {apiConnection.Database}");

        Console.WriteLine("=====================================");


    }

    private static object CreatePhysicalRequest(
        string sku = "KB-001")
    {
        return new
        {
            Name = "Keyboard",
            Description = "Mechanical Keyboard",
            SKU = sku,
            ProductType = ProductType.Physical,
            Price = 299.90m,
            StockQuantity = 10
        };
    }

    private static object CreateDigitalRequest(
        string sku = "EB-001")
    {
        return new
        {
            Name = "Ebook",
            Description = "Programming Ebook",
            SKU = sku,
            ProductType = ProductType.Digital,
            Price = 49.90m,
            StockQuantity = (int?)null
        };
    }

    [Fact]
    public async Task CreatePhysicalProduct_ShouldReturnCreated()
    {
        await ClearProductsAsync();
        await DebugProductsAsync();
        Authenticate();

        var response = await _client.PostAsJsonAsync(
            "/api/products",
            CreatePhysicalRequest());

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var result = await response.Content
            .ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            "Keyboard",
            result.GetProperty("name").GetString());

        Assert.Equal(
            "KB-001",
            result.GetProperty("sku").GetString());

        Assert.Equal(
            10,
            result.GetProperty("stockQuantity").GetInt32());
    }

    [Fact]
    public async Task CreateDigitalProduct_ShouldReturnCreated()
    {
        await ClearProductsAsync();
        await DebugProductsAsync();
        Authenticate();

        var response = await _client.PostAsJsonAsync(
            "/api/products",
            CreateDigitalRequest());

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var result = await response.Content
            .ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            "Ebook",
            result.GetProperty("name").GetString());

        Assert.True(
            result.GetProperty("stockQuantity").ValueKind
                == JsonValueKind.Null);
    }

    [Fact]
    public async Task CreateProduct_DuplicateSku_ShouldReturnConflict()
    {
        await ClearProductsAsync();
        await DebugProductsAsync();
        Authenticate();

        var firstResponse = await _client.PostAsJsonAsync(
            "/api/products",
            CreatePhysicalRequest("KB-001"));

        Assert.Equal(
            HttpStatusCode.Created,
            firstResponse.StatusCode);

        var secondResponse = await _client.PostAsJsonAsync(
            "/api/products",
            CreatePhysicalRequest("KB-001"));

        Assert.Equal(
            HttpStatusCode.Conflict,
            secondResponse.StatusCode);
    }

    [Fact]
    public async Task CreateProduct_CaseInsensitiveDuplicateSku_ShouldReturnConflict()
    {
        await ClearProductsAsync();
        await DebugProductsAsync();
        Authenticate();

        var firstResponse = await _client.PostAsJsonAsync(
            "/api/products",
            CreatePhysicalRequest("KB-001"));

        Assert.Equal(
            HttpStatusCode.Created,
            firstResponse.StatusCode);

        var secondResponse = await _client.PostAsJsonAsync(
            "/api/products",
            CreatePhysicalRequest("kb-001"));

        Assert.Equal(
            HttpStatusCode.Conflict,
            secondResponse.StatusCode);
    }

    [Fact]
    public async Task CreateProduct_EmptyName_ShouldReturnBadRequest()
    {
        await ClearProductsAsync();
        await DebugProductsAsync();
        Authenticate();

        var request = new
        {
            Name = "",
            Description = "Mechanical Keyboard",
            SKU = "KB-001",
            ProductType = ProductType.Physical,
            Price = 299.90m,
            StockQuantity = 10
        };

        var response = await _client.PostAsJsonAsync(
            "/api/products",
            request);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateProduct_InvalidPrice_ShouldReturnBadRequest()
    {
        await ClearProductsAsync();
        await DebugProductsAsync();
        Authenticate();

        var request = new
        {
            Name = "Keyboard",
            Description = "Mechanical Keyboard",
            SKU = "KB-001",
            ProductType = ProductType.Physical,
            Price = 0m,
            StockQuantity = 10
        };

        var response = await _client.PostAsJsonAsync(
            "/api/products",
            request);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateProduct_WithoutToken_ShouldReturnUnauthorized()
    {
        await ClearProductsAsync();
        await DebugProductsAsync();

        var response = await _client.PostAsJsonAsync(
            "/api/products",
            CreatePhysicalRequest());

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task CreateProduct_WithInvalidToken_ShouldReturnUnauthorized()
    {
        await ClearProductsAsync();
        await DebugProductsAsync();

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                "invalid.jwt.token");

        var response = await _client.PostAsJsonAsync(
            "/api/products",
            CreatePhysicalRequest());

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }
}
