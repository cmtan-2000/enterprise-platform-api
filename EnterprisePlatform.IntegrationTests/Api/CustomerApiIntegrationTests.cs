
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Infrastructure.Persistence;
using EnterprisePlatform.IntegrationTests.Factories;
using EnterprisePlatform.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EnterprisePlatform.IntegrationTests.Api;

[Collection("PostgreSQL")]
public sealed class CustomerApiIntegrationTests : IAsyncLifetime
{
    private readonly PostgreSqlFixture _fixture;
    private CustomWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    public CustomerApiIntegrationTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync()
    {
        _factory = new CustomWebApplicationFactory(
            _fixture.ConnectionString);

        _client = _factory.CreateClient(
            new Microsoft.AspNetCore.Mvc.Testing
                .WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    // --------------------------------------------------
    // CREATE CUSTOMER
    // --------------------------------------------------

    [Fact]
    public async Task CreateCustomer_WithValidRequest_Returns201()
    {
        var request = CreateValidCustomerRequest();

        var response = await _client.PostAsJsonAsync(
            "/api/customers",
            request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var result = await response.Content
            .ReadFromJsonAsync<CreateCustomerResponse>();

        Assert.NotNull(result);
        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal(request.FirstName, result.FirstName);
        Assert.Equal(request.LastName, result.LastName);
        Assert.Equal(request.Email, result.Email);

        Assert.Contains(
            $"/api/customers/{result.Id}",
            response.Headers.Location?.ToString() ?? "");
    }

    [Fact]
    public async Task CreateCustomer_WithEmptyFirstName_Returns400()
    {
        var request = CreateValidCustomerRequest() with
        {
            FirstName = ""
        };

        var response = await _client.PostAsJsonAsync(
            "/api/customers",
            request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateCustomer_WithInvalidEmail_Returns400()
    {
        var request = CreateValidCustomerRequest() with
        {
            Email = "invalid-email"
        };

        var response = await _client.PostAsJsonAsync(
            "/api/customers",
            request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateCustomer_WithEmptyPhoneNumber_Returns400()
    {
        var request = CreateValidCustomerRequest() with
        {
            PhoneNumber = ""
        };

        var response = await _client.PostAsJsonAsync(
            "/api/customers",
            request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateCustomer_WithFutureDateOfBirth_Returns400()
    {
        var request = CreateValidCustomerRequest() with
        {
            DateOfBirth = DateTime.UtcNow.AddDays(1)
        };

        var response = await _client.PostAsJsonAsync(
            "/api/customers",
            request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // --------------------------------------------------
    // GET CUSTOMER
    // --------------------------------------------------

    [Fact]
    public async Task GetCustomer_WithExistingId_Returns200AndETag()
    {
        var customerId = await CreateCustomerAsync();

        var response = await _client.GetAsync(
            $"/api/customers/{customerId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.True(
            response.Headers.TryGetValues("ETag", out var values));

        var etag = Assert.Single(values!);

        Assert.Equal("\"0\"", etag);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(
            customerId,
            body.GetProperty("id").GetGuid());

        Assert.Equal(
            "John",
            body.GetProperty("firstName").GetString());

        Assert.Equal(
            "Doe",
            body.GetProperty("lastName").GetString());
    }

    [Fact]
    public async Task GetCustomer_WithNonExistingId_Returns404()
    {
        var response = await _client.GetAsync(
            $"/api/customers/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // --------------------------------------------------
    // UPDATE CUSTOMER - IF MATCH
    // --------------------------------------------------

    [Fact]
    public async Task UpdateCustomer_WithoutIfMatch_Returns428()
    {
        var customerId = await CreateCustomerAsync();

        var request = CreateValidUpdateRequest();

        var response = await _client.PutAsJsonAsync(
            $"/api/customers/{customerId}",
            request);

        Assert.Equal(
            (HttpStatusCode)428,
            response.StatusCode);
    }

    [Fact]
    public async Task UpdateCustomer_WithInvalidIfMatch_Returns400()
    {
        var request = CreateValidCustomerRequest();

        var createResponse = await _client.PostAsJsonAsync(
            "/api/customers",
            request);

        Assert.Equal(
            HttpStatusCode.Created,
            createResponse.StatusCode);

        var created = await createResponse.Content
            .ReadFromJsonAsync<CreateCustomerResponse>();

        Assert.NotNull(created);

        using var updateRequest = CreateUpdateHttpRequest(
            created.Id,
            CreateValidUpdateRequest(),
            "invalid-version");

        var response = await _client.SendAsync(updateRequest);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task UpdateCustomer_WithCorrectETag_Returns204AndNewETag()
    {
        var customerId = await CreateCustomerAsync();

        var originalEtag = await GetETagAsync(customerId);

        using var request = CreateUpdateHttpRequest(
            customerId,
            CreateValidUpdateRequest(),
            originalEtag);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var newEtag = Assert.Single(
            response.Headers.GetValues("ETag"));

        Assert.NotEqual(originalEtag, newEtag);
        Assert.Equal("\"1\"", newEtag);
    }

    [Fact]
    public async Task UpdateCustomer_WithStaleETag_Returns409()
    {
        var customerId = await CreateCustomerAsync();

        var oldEtag = await GetETagAsync(customerId);

        // First update succeeds.
        using var firstRequest = CreateUpdateHttpRequest(
            customerId,
            CreateValidUpdateRequest(),
            oldEtag);

        var firstResponse = await _client.SendAsync(firstRequest);

        Assert.Equal(HttpStatusCode.NoContent, firstResponse.StatusCode);

        // Second update reuses the old ETag.
        using var secondRequest = CreateUpdateHttpRequest(
            customerId,
            CreateValidUpdateRequest() with
            {
                FirstName = "AnotherName"
            },
            oldEtag);

        var secondResponse = await _client.SendAsync(secondRequest);

        Assert.Equal(
            HttpStatusCode.Conflict,
            secondResponse.StatusCode);
    }

    [Fact]
    public async Task UpdateCustomer_WithNonExistingId_Returns404()
    {
        var id = Guid.NewGuid();

        using var request = CreateUpdateHttpRequest(
            id,
            CreateValidUpdateRequest(),
            "\"0\"");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // --------------------------------------------------
    // REAL CONCURRENT UPDATE
    // --------------------------------------------------

    [Fact]
    public async Task UpdateCustomer_ConcurrentRequests_OnlyOneSucceeds()
    {
        var customerId = await CreateCustomerAsync();

        var etag = await GetETagAsync(customerId);

        using var requestA = CreateUpdateHttpRequest(
            customerId,
            CreateValidUpdateRequest() with
            {
                FirstName = "RequestA"
            },
            etag);

        using var requestB = CreateUpdateHttpRequest(
            customerId,
            CreateValidUpdateRequest() with
            {
                FirstName = "RequestB"
            },
            etag);

        var taskA = _client.SendAsync(requestA);
        var taskB = _client.SendAsync(requestB);

        var responses = await Task.WhenAll(taskA, taskB);

        Assert.Single(
            responses.Where(x =>
                x.StatusCode == HttpStatusCode.NoContent));

        Assert.Single(
            responses.Where(x =>
                x.StatusCode == HttpStatusCode.Conflict));

    }

    // --------------------------------------------------
    // HELPERS
    // --------------------------------------------------

    private async Task<Guid> CreateCustomerAsync()
    {
        var request = CreateValidCustomerRequest();

        var response = await _client.PostAsJsonAsync(
            "/api/customers",
            request);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();

            throw new Exception(
                $"Create Customer failed. " +
                $"Status: {(int)response.StatusCode}. " +
                $"Response: {body}");
        }

        var result = await response.Content
            .ReadFromJsonAsync<CreateCustomerResponse>();

        Assert.NotNull(result);

        return result.Id;
    }

    private async Task<string> GetETagAsync(Guid customerId)
    {
        var response = await _client.GetAsync(
            $"/api/customers/{customerId}");

        response.EnsureSuccessStatusCode();

        return Assert.Single(
            response.Headers.GetValues("ETag"));
    }

    private async Task<Customer> GetCustomerFromDatabaseAsync(
        Guid customerId)
    {
        await using var dbContext = _fixture.CreateDbContext();

        var connectionString =
            dbContext.Database.GetConnectionString();

        var databaseName = await dbContext.Database
            .SqlQueryRaw<string>(
                "SELECT current_database() AS \"Value\"")
            .SingleAsync();

        var customerCount = await dbContext.Customers.CountAsync();

        var customer = await dbContext.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == customerId);

        if (customer is null)
        {
            throw new Exception(
                $"Customer not found.\n" +
                $"CustomerId: {customerId}\n" +
                $"Database: {databaseName}\n" +
                $"CustomerCount: {customerCount}\n" +
                $"ConnectionString: {connectionString}");
        }

        return customer;
    }

    private static HttpRequestMessage CreateUpdateHttpRequest(
        Guid customerId,
        UpdateCustomerRequest request,
        string etag)
    {
        var httpRequest = new HttpRequestMessage(
            HttpMethod.Put,
            $"/api/customers/{customerId}");

        httpRequest.Content = JsonContent.Create(request);

        httpRequest.Headers.TryAddWithoutValidation(
            "If-Match",
            etag);

        return httpRequest;
    }

    private static CreateCustomerRequest CreateValidCustomerRequest()
    {
        return new CreateCustomerRequest(
            "John",
            "Doe",
            $"john-{Guid.NewGuid():N}@example.com",
            "0123456789",
            new DateTime(1995, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    private static UpdateCustomerRequest CreateValidUpdateRequest()
    {
        return new UpdateCustomerRequest(
            "UpdatedFirstName",
            "UpdatedLastName",
            $"updated-{Guid.NewGuid():N}@example.com",
            "0198765432",
            new DateTime(1995, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    private async Task DebugApiDatabaseAsync()
    {
        using var scope = _factory.Services.CreateScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var connectionString =
            dbContext.Database.GetConnectionString();

        var databaseName = await dbContext.Database
            .SqlQueryRaw<string>(
                "SELECT current_database() AS \"Value\"")
            .SingleAsync();

        var customerCount = await dbContext.Customers
            .CountAsync();

        Console.WriteLine("========== API DATABASE ==========");
        Console.WriteLine($"Connection: {connectionString}");
        Console.WriteLine($"Database: {databaseName}");
        Console.WriteLine($"CustomerCount: {customerCount}");
        Console.WriteLine("==================================");
    }

    private sealed record CreateCustomerRequest(
        string FirstName,
        string LastName,
        string Email,
        string PhoneNumber,
        DateTime DateOfBirth);

    private sealed record CreateCustomerResponse(
        Guid Id,
        string FirstName,
        string LastName,
        string Email);

    private sealed record UpdateCustomerRequest(
        string FirstName,
        string LastName,
        string Email,
        string? PhoneNumber,
        DateTime DateOfBirth);
}
