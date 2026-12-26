
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Infrastructure.Persistence.Repositories;
using EnterprisePlatform.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace EnterprisePlatform.IntegrationTests.Persistence;

[Collection("PostgreSQL")]
public sealed class RefreshTokenRepositoryTests
{
    private readonly PostgreSqlFixture _fixture;

    public RefreshTokenRepositoryTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    private static User CreateUser()
    {
        return new User
        {
            Id = Guid.NewGuid(),
            Email = $"{Guid.NewGuid():N}@test.com",
            PasswordHash = "test-password-hash",
            Role = "User",
            IsActive = true
        };
    }

    private static RefreshToken CreateToken(User user)
    {
        return new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = Guid.NewGuid().ToString("N"),
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            User = user
        };
    }

    [Fact]
    public async Task AddAsync_ShouldPersistRefreshToken()
    {
        await using var db = _fixture.CreateDbContext();

        var user = CreateUser();
        var token = CreateToken(user);

        db.Users.Add(user);

        var repository = new RefreshTokenRepository(db);

        await repository.AddAsync(token, CancellationToken.None);
        await db.SaveChangesAsync();

        var result = await db.RefreshTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == token.Id);

        Assert.NotNull(result);
        Assert.Equal(token.TokenHash, result.TokenHash);
    }

    [Fact]
    public async Task GetByTokenHashAsync_ShouldReturnToken()
    {
        await using var db = _fixture.CreateDbContext();

        var user = CreateUser();
        var token = CreateToken(user);

        db.Users.Add(user);
        db.RefreshTokens.Add(token);

        await db.SaveChangesAsync();

        var repository = new RefreshTokenRepository(db);

        var result = await repository.GetByTokenHashAsync(
            token.TokenHash,
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(token.Id, result.Id);
    }

    [Fact]
    public async Task GetByTokenHashAsync_ShouldIncludeUser()
    {
        await using var db = _fixture.CreateDbContext();

        var user = CreateUser();
        var token = CreateToken(user);

        db.Users.Add(user);
        db.RefreshTokens.Add(token);

        await db.SaveChangesAsync();

        // Use a new DbContext to ensure Include is tested.
        await using var queryDb = _fixture.CreateDbContext();

        var repository = new RefreshTokenRepository(queryDb);

        var result = await repository.GetByTokenHashAsync(
            token.TokenHash,
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.NotNull(result.User);
        Assert.Equal(user.Id, result.User.Id);
        Assert.Equal(user.Email, result.User.Email);
    }

    [Fact]
    public async Task GetByTokenHashAsync_ShouldReturnNull_WhenTokenDoesNotExist()
    {
        await using var db = _fixture.CreateDbContext();

        var repository = new RefreshTokenRepository(db);

        var result = await repository.GetByTokenHashAsync(
            Guid.NewGuid().ToString("N"),
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task RevokeIfActiveAsync_ShouldReturnTrue_WhenTokenIsActive()
    {
        await using var db = _fixture.CreateDbContext();

        var user = CreateUser();
        var token = CreateToken(user);

        db.Users.Add(user);
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync();

        var repository = new RefreshTokenRepository(db);
        var revokedAt = DateTime.UtcNow;

        var result = await repository.RevokeIfActiveAsync(
            token.Id,
            revokedAt,
            CancellationToken.None);

        Assert.True(result);

        var savedToken = await db.RefreshTokens
            .AsNoTracking()
            .FirstAsync(x => x.Id == token.Id);

        Assert.NotNull(savedToken.RevokedAt);
    }

    [Fact]
    public async Task RevokeIfActiveAsync_ShouldReturnFalse_WhenAlreadyRevoked()
    {
        await using var db = _fixture.CreateDbContext();

        var user = CreateUser();
        var token = CreateToken(user);

        token.RevokedAt = DateTime.UtcNow;

        db.Users.Add(user);
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync();

        var repository = new RefreshTokenRepository(db);

        var result = await repository.RevokeIfActiveAsync(
            token.Id,
            DateTime.UtcNow,
            CancellationToken.None);

        Assert.False(result);
    }

    [Fact]
    public async Task RevokeIfActiveAsync_ShouldReturnFalse_WhenTokenIsExpired()
    {
        await using var db = _fixture.CreateDbContext();

        var user = CreateUser();
        var token = CreateToken(user);

        token.ExpiresAt = DateTime.UtcNow.AddMinutes(-5);

        db.Users.Add(user);
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync();

        var repository = new RefreshTokenRepository(db);

        var result = await repository.RevokeIfActiveAsync(
            token.Id,
            DateTime.UtcNow,
            CancellationToken.None);

        Assert.False(result);
    }

    [Fact]
    public async Task RevokeIfActiveAsync_ShouldReturnFalse_WhenTokenDoesNotExist()
    {
        await using var db = _fixture.CreateDbContext();

        var repository = new RefreshTokenRepository(db);

        var result = await repository.RevokeIfActiveAsync(
            Guid.NewGuid(),
            DateTime.UtcNow,
            CancellationToken.None);

        Assert.False(result);
    }

    [Fact]
    public async Task RevokeIfActiveAsync_ShouldAllowOnlyOneConcurrentRequest()
    {
        var user = CreateUser();
        var token = CreateToken(user);

        await using (var setupDb = _fixture.CreateDbContext())
        {
            setupDb.Users.Add(user);
            setupDb.RefreshTokens.Add(token);
            await setupDb.SaveChangesAsync();
        }

        await using var db1 = _fixture.CreateDbContext();
        await using var db2 = _fixture.CreateDbContext();

        var repo1 = new RefreshTokenRepository(db1);
        var repo2 = new RefreshTokenRepository(db2);

        var revokedAt = DateTime.UtcNow;

        var task1 = repo1.RevokeIfActiveAsync(
            token.Id,
            revokedAt,
            CancellationToken.None);

        var task2 = repo2.RevokeIfActiveAsync(
            token.Id,
            revokedAt,
            CancellationToken.None);

        var results = await Task.WhenAll(task1, task2);

        Assert.Single(results.Where(x => x));
        Assert.Single(results.Where(x => !x));
    }
}
