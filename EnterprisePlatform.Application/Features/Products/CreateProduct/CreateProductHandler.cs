using System;
using EnterprisePlatform.Application.Abstractions.Persistence;
using EnterprisePlatform.Application.Abstractions.Products;
using EnterprisePlatform.Application.Exceptions;
using EnterprisePlatform.Domain.Entities;
using MediatR;

namespace EnterprisePlatform.Application.Features.Products.CreateProduct;

public sealed class CreateProductHandler : IRequestHandler<CreateProductCommand, CreateProductResult>
{

    private readonly IProductService _productService;
    private readonly IUnitOfWork _unitOfWork;

    public CreateProductHandler(IProductService productService, IUnitOfWork unitOfWork)
    {
        _productService = productService;
        _unitOfWork = unitOfWork;
    }

    public async Task<CreateProductResult> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var sku = request.SKU.Trim();

        #region SKU Checking
        var exist = await _productService.ExistsBySkuAsync(sku, cancellationToken);
        if (exist)
        {
            throw new ConflictException($"Product with SKU '{sku}' already exists.");
        }
        #endregion

        #region Product Creation
        var product = new Product(name, request.Description, sku, request.ProductType, request.Price, request.StockQuantity);
        var result = await _productService.AddAsync(product, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        #endregion

        return new CreateProductResult(result.Id,
            result.Name,
            result.Description,
            result.Sku,
            result.ProductType,
            result.Price,
            result.StockQuantity,
            result.Status,
            result.CreatedAt,
            result.UpdatedAt);
    }
}

