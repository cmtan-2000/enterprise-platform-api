namespace EnterprisePlatform.Application.Abstractions.Products;

using EnterprisePlatform.Domain.Entities;

public interface IProductService
{
    //  AddAsync
    Task<Product> AddAsync(Product product, CancellationToken cancellationToken);
    Task<bool> ExistsBySkuAsync(string sku, CancellationToken cancellationToken);
    //  GetProductsAsync
    //  GetProductByIdAsync
}
