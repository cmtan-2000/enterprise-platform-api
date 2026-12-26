using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnterprisePlatform.Application.Abstractions.Persistence;
using EnterprisePlatform.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EnterprisePlatform.Infrastructure.Persistence.Repositories
{
    public class RefreshTokenRepository : IRefreshTokenRepository
    {
        private readonly AppDbContext _dbContext;

        public RefreshTokenRepository(AppDbContext appDbContext)
        {
            _dbContext = appDbContext;
        }

        public async Task AddAsync(RefreshToken refreshToken, CancellationToken cancellationToken)
        {
            await _dbContext.RefreshTokens.AddAsync(refreshToken, cancellationToken);
        }

        public Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken)
        {
            return _dbContext.RefreshTokens
                .Include(x => x.User)
                .FirstOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);
        }

        public async Task<bool> RevokeIfActiveAsync(Guid tokenId, DateTime revokedAt, CancellationToken cancellationToken)
        {
            var affectedRows = await _dbContext.RefreshTokens
                .Where(x =>
                    x.Id == tokenId &&
                    x.RevokedAt == null &&
                    x.ExpiresAt > revokedAt)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(x => x.RevokedAt, revokedAt),
                    cancellationToken);

            return affectedRows == 1;
        }
    }
}