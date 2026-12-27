using System;
using EnterprisePlatform.Domain.Entities;

namespace EnterprisePlatform.Application.Features.Products.CreateProduct;

public sealed record CreateProductResult(
    Guid Id,
    string Name,
    string? Description,
    string Sku,
    ProductType ProductType,
    decimal Price,
    int? StockQuantity,
    ProductStatus ProductStatus,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);
