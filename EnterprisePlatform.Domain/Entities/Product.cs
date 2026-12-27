namespace EnterprisePlatform.Domain.Entities;

public sealed class Product
{
    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string Sku { get; private set; } = string.Empty;
    public ProductType ProductType { get; private set; }
    public decimal Price { get; private set; }
    public int? StockQuantity { get; private set; }
    public ProductStatus Status { get; private set; } = ProductStatus.Draft;
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public Product()
    {

    }

    public Product(string name, string? description, string sku, ProductType productType, decimal price, int? stockQuantity)
    {
        if (price <= 0)
            throw new ArgumentException("Price must be greater than zero.");

        if (!Enum.IsDefined(productType))
            throw new ArgumentException("Invalid product type.");

        if (productType is ProductType.Physical)
        {
            if (stockQuantity is null || stockQuantity < 0)
            {
                throw new ArgumentException(
                    "Physical product must have a non-negative stock quantity.");
            }
        }
        else if (productType is ProductType.Digital)
        {
            if (stockQuantity != null)
            {
                throw new ArgumentException("Digital products cannot have stock quantity");
            }
        }

        Id = Guid.NewGuid();
        Name = name;
        Description = description;
        Sku = sku;
        ProductType = productType;
        Price = price;
        StockQuantity = stockQuantity;
        CreatedAt = DateTime.UtcNow;
    }
}