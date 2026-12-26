
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Infrastructure.Persistence;
using EnterprisePlatform.Infrastructure.Persistence.Repositories;
using EnterprisePlatform.Infrastructure.Security;
using EnterprisePlatform.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

// Adjust these namespaces to match your actual project.
using EnterprisePlatform.Application.Abstractions.Persistence;
using EnterprisePlatform.Application.Features.Auth.RefreshToken;

namespace EnterprisePlatform.IntegrationTests.Security;

[Collection("PostgreSQL")]
public sealed class RefreshTokenRotationTests
{
    private readonly PostgreSqlFixture _fixture;

    public RefreshTokenRotationTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    private static User CreateUser(bool isActive = true)
    {
        return new User
        {
            Id = Guid.NewGuid(),
            Email = $"{Guid.NewGuid():N}@test.com",
            PasswordHash = "test-password-hash",
            Role = "User",
            IsActive = isActive
        };
    }

    private static RefreshToken CreateRefreshToken(
        User user,
        string tokenHash,
        DateTime? expiresAt = null,
        DateTime? revokedAt = null)
    {
        return new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAt = expiresAt ?? DateTime.UtcNow.AddDays(7),
            RevokedAt = revokedAt,
            CreatedAt = DateTime.UtcNow,
            User = user
        };
    }

    private AuthService CreateAuthService(AppDbContext db)
    {
        var jwtSettings = new JwtSettings
        {
            Issuer = "EnterprisePlatform",
            Audience = "EnterprisePlatform.Client",
            SecretKey = "IntegrationTestSecretKeyMustBeAtLeast32Characters!",
            AccessTokenExpirationMinutes = 15,
            RefreshTokenExpirationDays = 7
        };

        var userRepository = new UserRepository(db);
        var refreshTokenRepository = new RefreshTokenRepository(db);

        var passwordService = new PasswordService();
        var jwtTokenService = new JwtTokenService(
            Options.Create(jwtSettings));

        var refreshTokenGenerator = new RefreshTokenGenerator();

        return new AuthService(
            userRepository,
            refreshTokenRepository,
            db,
            passwordService,
            jwtTokenService,
            refreshTokenGenerator,
            Options.Create(jwtSettings));
    }

    private async Task<(User User, string RawToken, RefreshToken StoredToken)>
        SeedRefreshTokenAsync(
            bool isActive = true,
            DateTime? expiresAt = null,
            DateTime? revokedAt = null)
    {
        await using var db = _fixture.CreateDbContext();

        var user = CreateUser(isActive);

        var generator = new RefreshTokenGenerator();
        var rawToken = generator.GenerateToken();
        var tokenHash = generator.HashToken(rawToken);

        var token = CreateRefreshToken(
            user,
            tokenHash,
            expiresAt,
            revokedAt);

        db.Users.Add(user);
        db.RefreshTokens.Add(token);

        await db.SaveChangesAsync();

        return (user, rawToken, token);
    }

    [Fact]
    public async Task RefreshAsync_ShouldRotateToken_WhenTokenIsValid()
    {
        var seeded = await SeedRefreshTokenAsync();

        await using var db = _fixture.CreateDbContext();

        var authService = CreateAuthService(db);

        var command = new RefreshTokenCommand(seeded.RawToken);

        var result = await authService.RefreshAsync(
            command,
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.NotEmpty(result.AccessToken);
        Assert.NotEmpty(result.RefreshToken);

        Assert.NotEqual(seeded.RawToken, result.RefreshToken);
        Assert.Equal(seeded.User.Id, result.UserId);
    }

    [Fact]
    public async Task RefreshAsync_ShouldRevokeOldToken_AndStoreNewToken()
    {
        var seeded = await SeedRefreshTokenAsync();

        await using var db = _fixture.CreateDbContext();

        var authService = CreateAuthService(db);

        var command = new RefreshTokenCommand(seeded.RawToken);

        var result = await authService.RefreshAsync(
            command,
            CancellationToken.None);

        Assert.NotNull(result);

        await using var verifyDb = _fixture.CreateDbContext();

        var oldToken = await verifyDb.RefreshTokens
            .AsNoTracking()
            .FirstAsync(x => x.Id == seeded.StoredToken.Id);

        Assert.NotNull(oldToken.RevokedAt);

        var generator = new RefreshTokenGenerator();
        var newTokenHash = generator.HashToken(result.RefreshToken);

        var newToken = await verifyDb.RefreshTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TokenHash == newTokenHash);

        Assert.NotNull(newToken);
        Assert.Null(newToken.RevokedAt);
    }

    [Fact]
    public async Task RefreshAsync_ShouldStoreHash_NotRawRefreshToken()
    {
        var seeded = await SeedRefreshTokenAsync();

        await using var db = _fixture.CreateDbContext();

        var authService = CreateAuthService(db);

        var command = new RefreshTokenCommand(seeded.RawToken);

        var result = await authService.RefreshAsync(
            command, CancellationToken.None);

        Assert.NotNull(result);

        await using var verifyDb = _fixture.CreateDbContext();

        var storedToken = await verifyDb.RefreshTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.TokenHash == new RefreshTokenGenerator()
                    .HashToken(result.RefreshToken));

        Assert.NotNull(storedToken);
        Assert.NotEqual(result.RefreshToken, storedToken.TokenHash);
    }

    [Fact]
    public async Task RefreshAsync_ShouldReturnNull_WhenOldTokenIsReused()
    {
        var seeded = await SeedRefreshTokenAsync();

        await using var db = _fixture.CreateDbContext();

        var authService = CreateAuthService(db);

        var command = new RefreshTokenCommand(seeded.RawToken);

        var firstResult = await authService.RefreshAsync(
            command,
            CancellationToken.None);

        Assert.NotNull(firstResult);

        var secondResult = await authService.RefreshAsync(
            command,
            CancellationToken.None);

        Assert.Null(secondResult);
    }

    [Fact]
    public async Task RefreshAsync_ShouldReturnNull_WhenTokenIsExpired()
    {
        var seeded = await SeedRefreshTokenAsync(
            expiresAt: DateTime.UtcNow.AddMinutes(-5));

        await using var db = _fixture.CreateDbContext();

        var authService = CreateAuthService(db);

        var command = new RefreshTokenCommand(seeded.RawToken);

        var result = await authService.RefreshAsync(
            command,
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task RefreshAsync_ShouldReturnNull_WhenTokenIsRevoked()
    {
        var seeded = await SeedRefreshTokenAsync(
            revokedAt: DateTime.UtcNow.AddMinutes(-1));

        await using var db = _fixture.CreateDbContext();

        var authService = CreateAuthService(db);

        var command = new RefreshTokenCommand(seeded.RawToken);

        var result = await authService.RefreshAsync(
            command,
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task RefreshAsync_ShouldReturnNull_WhenUserIsInactive()
    {
        var seeded = await SeedRefreshTokenAsync(isActive: false);

        await using var db = _fixture.CreateDbContext();

        var authService = CreateAuthService(db);

        var command = new RefreshTokenCommand(seeded.RawToken);

        var result = await authService.RefreshAsync(
            command,
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task RefreshAsync_ShouldAllowOnlyOneConcurrentRequest()
    {
        var seeded = await SeedRefreshTokenAsync();

        await using var db1 = _fixture.CreateDbContext();
        await using var db2 = _fixture.CreateDbContext();

        var authService1 = CreateAuthService(db1);
        var authService2 = CreateAuthService(db2);

        var command = new RefreshTokenCommand(seeded.RawToken);

        var task1 = authService1.RefreshAsync(
            command,
            CancellationToken.None);

        var task2 = authService2.RefreshAsync(
            command,
            CancellationToken.None);

        var results = await Task.WhenAll(task1, task2);

        Assert.Single(results.Where(x => x != null));
        Assert.Single(results.Where(x => x == null));

        await using var verifyDb = _fixture.CreateDbContext();

        var activeTokens = await verifyDb.RefreshTokens
            .AsNoTracking()
            .Where(x => x.UserId == seeded.User.Id &&
                        x.RevokedAt == null &&
                        x.ExpiresAt > DateTime.UtcNow)
            .CountAsync();

        Assert.Equal(1, activeTokens);
    }
}
