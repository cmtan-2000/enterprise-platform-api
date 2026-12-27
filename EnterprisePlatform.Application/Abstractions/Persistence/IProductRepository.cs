using System;
using EnterprisePlatform.Domain.Entities;

namespace EnterprisePlatform.Application.Abstractions.Persistence;

public interface IProductRepository
{
    Task AddAsync(Product product, CancellationToken cancellationToken);

    Task<bool> ExistsBySkuAsync(string sku, CancellationToken cancellationToken);
}
