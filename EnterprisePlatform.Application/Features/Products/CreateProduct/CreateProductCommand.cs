using System;
using EnterprisePlatform.Domain.Entities;
using MediatR;

namespace EnterprisePlatform.Application.Features.Products.CreateProduct;

public sealed record CreateProductCommand(
    string Name,
    string? Description,
    string SKU,
    ProductType ProductType,
    decimal Price,
    int? StockQuantity
) : IRequest<CreateProductResult>;
