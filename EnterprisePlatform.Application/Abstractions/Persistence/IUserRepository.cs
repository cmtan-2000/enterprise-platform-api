using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace EnterprisePlatform.Application.Abstractions.Persistence
{
    public interface IUserRepository
    {
        Task<bool> ExistsByEmailAsync(
            string email,
            CancellationToken cancellationToken);

        Task AddAsync(
            User user,
            CancellationToken cancellationToken);

        Task<User?> GetActiveByEmailAsync(
            string email,
            CancellationToken cancellationToken);

    }
}