
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using EnterprisePlatform.IntegrationTests.Factories;
using EnterprisePlatform.IntegrationTests.Fixtures;
using Microsoft.IdentityModel.Tokens;

namespace EnterprisePlatform.IntegrationTests.Authentication;

[Collection("PostgreSQL")]
public sealed class JwtAuthorizationTests : IAsyncLifetime
{
    private readonly PostgreSqlFixture _fixture;

    private CustomWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    private const string Issuer = "EnterprisePlatform.Test";
    private const string Audience = "EnterprisePlatform.Test.Client";

    private const string SecretKey =
        "IntegrationTestSecretKeyMustBeAtLeast32Characters!";

    public JwtAuthorizationTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync()
    {
        _factory = new CustomWebApplicationFactory(
            _fixture.ConnectionString);

        _client = _factory.CreateClient();

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private static string GenerateToken(
        string role,
        DateTime? expiresAt = null)
    {
        var now = DateTime.UtcNow;

        var claims = new List<Claim>
        {
            new(
                ClaimTypes.NameIdentifier,
                Guid.NewGuid().ToString()),

            new(
                ClaimTypes.Email,
                "test@example.com"),

            new(
                ClaimTypes.Role,
                role)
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
            notBefore: now.AddMinutes(-15),
            expires: expiresAt ?? now.AddMinutes(15),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }

    private void SetBearerToken(string token)
    {
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
    }

    [Fact]
    public async Task AuthenticatedEndpoint_ShouldReturnUnauthorized_WhenTokenIsMissing()
    {
        var response = await _client.GetAsync(
            "/__test/authenticated");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task AuthenticatedEndpoint_ShouldReturnUnauthorized_WhenTokenIsInvalid()
    {
        SetBearerToken("invalid.jwt.token");

        var response = await _client.GetAsync(
            "/__test/authenticated");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task AuthenticatedEndpoint_ShouldReturnUnauthorized_WhenTokenIsExpired()
    {
        var expiredToken = GenerateToken(
            "User",
            DateTime.UtcNow.AddMinutes(-10));

        SetBearerToken(expiredToken);

        var response = await _client.GetAsync(
            "/__test/authenticated");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task AuthenticatedEndpoint_ShouldReturnOk_WhenTokenIsValid()
    {
        var token = GenerateToken("User");

        SetBearerToken(token);

        var response = await _client.GetAsync(
            "/__test/authenticated");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }

    [Fact]
    public async Task AdminEndpoint_ShouldReturnForbidden_WhenUserHasNoAdminRole()
    {
        var token = GenerateToken("User");

        SetBearerToken(token);

        var response = await _client.GetAsync(
            "/__test/admin");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task AdminEndpoint_ShouldReturnOk_WhenUserHasAdminRole()
    {
        var token = GenerateToken("Admin");

        SetBearerToken(token);

        var response = await _client.GetAsync(
            "/__test/admin");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);
    }
}
