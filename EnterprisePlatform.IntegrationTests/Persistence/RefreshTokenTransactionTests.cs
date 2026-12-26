
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Infrastructure.Persistence;
using EnterprisePlatform.Infrastructure.Persistence.Repositories;
using EnterprisePlatform.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace EnterprisePlatform.IntegrationTests.Persistence;

[Collection("PostgreSQL")]
public sealed class RefreshTokenTransactionTests
{
    private readonly PostgreSqlFixture _fixture;

    public RefreshTokenTransactionTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_ShouldRollbackRevocation_WhenInsertFails()
    {
        await using var db = _fixture.CreateDbContext();

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = $"{Guid.NewGuid():N}@test.com",
            PasswordHash = "test-hash"
        };

        var existingToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = Guid.NewGuid().ToString("N"),
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            User = user
        };

        db.Users.Add(user);
        db.RefreshTokens.Add(existingToken);

        await db.SaveChangesAsync();

        var repository = new RefreshTokenRepository(db);

        var duplicateToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = existingToken.TokenHash,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            User = user
        };

        await Assert.ThrowsAsync<DbUpdateException>(
            async () =>
            {
                await db.ExecuteInTransactionAsync(
                    async ct =>
                    {
                        var revoked = await repository.RevokeIfActiveAsync(
                            existingToken.Id,
                            DateTime.UtcNow,
                            ct);

                        Assert.True(revoked);

                        await repository.AddAsync(duplicateToken, ct);

                        return true;
                    },
                    CancellationToken.None);
            });

        await using var verifyDb = _fixture.CreateDbContext();

        var originalToken = await verifyDb.RefreshTokens
            .AsNoTracking()
            .FirstAsync(x => x.Id == existingToken.Id);

        var duplicateExists = await verifyDb.RefreshTokens
            .AsNoTracking()
            .AnyAsync(x => x.Id == duplicateToken.Id);

        Assert.Null(originalToken.RevokedAt);
        Assert.False(duplicateExists);
    }
}
