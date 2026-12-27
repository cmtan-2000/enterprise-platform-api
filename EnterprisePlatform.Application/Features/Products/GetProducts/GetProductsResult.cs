using System;
using EnterprisePlatform.Domain.Entities;

namespace EnterprisePlatform.Application.Features.Products.GetProducts;

public sealed record GetProductsResult(
    Guid Id,
    string Name,
    string Description,
    string Sku,
    ProductType ProductType,
    decimal Price,
    int? StockQuantity,
    ProductStatus ProductStatus,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);
