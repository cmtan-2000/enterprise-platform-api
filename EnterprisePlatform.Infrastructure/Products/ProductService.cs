using EnterprisePlatform.Application.Abstractions.Persistence;
using EnterprisePlatform.Application.Abstractions.Products;
using EnterprisePlatform.Domain.Entities;

namespace EnterprisePlatform.Infrastructure.Products
{
    public class ProductService : IProductService
    {
        private readonly IProductRepository _productRepository;

        public ProductService(IProductRepository productRepository)
        {
            _productRepository = productRepository;
        }

        public async Task<Product> AddAsync(Product product, CancellationToken cancellationToken)
        {
            await _productRepository.AddAsync(product, cancellationToken);
            return product;
        }

        public async Task<bool> ExistsBySkuAsync(string sku, CancellationToken cancellationToken)
        {
            return await _productRepository.ExistsBySkuAsync(sku, cancellationToken);
        }
    }
}