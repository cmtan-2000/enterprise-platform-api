
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EnterprisePlatform.IntegrationTests.Factories;
using EnterprisePlatform.IntegrationTests.Fixtures;

namespace EnterprisePlatform.IntegrationTests.Authentication;

[Collection("PostgreSQL")]
public sealed class AuthApiIntegrationTests : IAsyncLifetime
{
    private readonly PostgreSqlFixture _fixture;

    private CustomWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    public AuthApiIntegrationTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync()
    {
        _factory = new CustomWebApplicationFactory(
            _fixture.ConnectionString);

        _client = _factory.CreateClient(
            new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = true,
                AllowAutoRedirect = false
            });

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private static string UniqueEmail()
    {
        return $"{Guid.NewGuid():N}@test.com";
    }

    private async Task RegisterUserAsync(string email, string password)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                Email = email,
                Password = password
            });

        var registerBody = await response.Content.ReadAsStringAsync();

        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Register failed. Status: {response.StatusCode}, Body: {registerBody}");
    }

    private async Task<HttpResponseMessage> LoginAsync(
        string email,
        string password)
    {
        return await _client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                Email = email,
                Password = password
            });
    }

    private async Task<string> RegisterAndLoginAsync()
    {
        var email = UniqueEmail();
        var password = "StrongPassword123!";

        await RegisterUserAsync(email, password);

        var response = await LoginAsync(email, password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        return json.GetProperty("accessToken").GetString()!;
    }

    [Fact]
    public async Task Register_ShouldReturnOk_WhenUserIsValid()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                Email = UniqueEmail(),
                Password = "StrongPassword123!"
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Register_ShouldReturnConflict_WhenEmailAlreadyExists()
    {
        var email = UniqueEmail();
        var password = "StrongPassword123!";

        await RegisterUserAsync(email, password);

        var response = await _client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                Email = email,
                Password = password
            });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Login_ShouldReturnAccessToken_WhenCredentialsAreValid()
    {
        var email = UniqueEmail();
        var password = "StrongPassword123!";

        await RegisterUserAsync(email, password);

        var response = await LoginAsync(email, password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(json.TryGetProperty("accessToken", out var accessToken));
        Assert.False(string.IsNullOrWhiteSpace(accessToken.GetString()));

        Assert.True(json.TryGetProperty("userId", out _));
        Assert.True(json.TryGetProperty("email", out _));
        Assert.True(json.TryGetProperty("role", out _));
    }

    [Fact]
    public async Task Login_ShouldSetHttpOnlyRefreshTokenCookie()
    {
        var email = UniqueEmail();
        var password = "StrongPassword123!";

        await RegisterUserAsync(email, password);

        var response = await LoginAsync(email, password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.True(response.Headers.TryGetValues(
            "Set-Cookie",
            out var cookies));

        var refreshCookie = cookies!.FirstOrDefault(
            x => x.StartsWith("refreshToken=", StringComparison.OrdinalIgnoreCase));

        Assert.NotNull(refreshCookie);
        Assert.Contains("httponly", refreshCookie!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth", refreshCookie!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", refreshCookie!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", refreshCookie!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_ShouldReturnUnauthorized_WhenPasswordIsWrong()
    {
        var email = UniqueEmail();

        await RegisterUserAsync(email, "StrongPassword123!");

        var response = await LoginAsync(email, "WrongPassword123!");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_ShouldReturnUnauthorized_WhenCookieIsMissing()
    {
        var response = await _client.PostAsync(
            "/api/auth/refresh",
            null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_ShouldReturnUnauthorized_WhenCookieIsInvalid()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/auth/refresh");

        request.Headers.Add(
            "Cookie",
            "refreshToken=invalid-token");

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_ShouldRotateToken_WhenCookieIsValid()
    {
        var email = UniqueEmail();
        var password = "StrongPassword123!";

        await RegisterUserAsync(email, password);

        var loginResponse = await LoginAsync(email, password);

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var loginCookie = loginResponse.Headers
            .GetValues("Set-Cookie")
            .First(x => x.StartsWith("refreshToken="));

        var oldCookieValue = loginCookie
            .Split(';')[0]
            .Split('=', 2)[1];

        var refreshResponse = await _client.PostAsync(
            "/api/auth/refresh",
            null);

        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);

        Assert.True(refreshResponse.Headers.TryGetValues(
            "Set-Cookie",
            out var cookies));

        var newCookie = cookies!.First(
            x => x.StartsWith("refreshToken="));

        var newCookieValue = newCookie
            .Split(';')[0]
            .Split('=', 2)[1];

        Assert.NotEqual(oldCookieValue, newCookieValue);
        Assert.Contains("httponly", newCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Logout_ShouldReturnNoContent_AndClearCookie()
    {
        var email = UniqueEmail();
        var password = "StrongPassword123!";

        await RegisterUserAsync(email, password);

        var loginResponse = await LoginAsync(email, password);

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var logoutResponse = await _client.PostAsync(
            "/api/auth/logout",
            null);

        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        Assert.True(logoutResponse.Headers.TryGetValues(
            "Set-Cookie",
            out var cookies));

        var clearedCookie = cookies!.First(
            x => x.StartsWith("refreshToken="));

        Assert.Contains("expires=", clearedCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Refresh_ShouldReturnUnauthorized_AfterLogout()
    {
        var email = UniqueEmail();
        var password = "StrongPassword123!";

        await RegisterUserAsync(email, password);

        var loginResponse = await LoginAsync(email, password);

        var loginBody = await loginResponse.Content.ReadAsStringAsync();

        Assert.True(
            loginResponse.StatusCode == HttpStatusCode.OK,
            $"Login failed. Status: {loginResponse.StatusCode}, Body: {loginBody}");

        // Logout revokes the refresh token.
        var logoutResponse = await _client.PostAsync(
            "/api/auth/logout",
            null);

        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        // Cookie was cleared by logout.
        // Therefore, refresh must be unauthorized.
        var refreshResponse = await _client.PostAsync(
            "/api/auth/refresh",
            null);

        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);
    }
}
