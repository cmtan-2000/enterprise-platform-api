using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnterprisePlatform.Domain.Entities;

namespace EnterprisePlatform.Application.Abstractions.Persistence
{
    public interface IRefreshTokenRepository
    {
        Task AddAsync(
            RefreshToken refreshToken,
            CancellationToken cancellationToken);

        Task<RefreshToken?> GetByTokenHashAsync(
            string tokenHash,
            CancellationToken cancellationToken);

        Task<bool> RevokeIfActiveAsync(
            Guid tokenId,
            DateTime revokedAt,
            CancellationToken cancellationToken);
    }
}