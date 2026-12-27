using System;
using System.Data;
using EnterprisePlatform.Domain.Entities;
using FluentValidation;

namespace EnterprisePlatform.Application.Features.Products.CreateProduct;

public class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(x => !string.IsNullOrWhiteSpace(x))
            .WithMessage("Product name is required.")
            .MaximumLength(100);

        RuleFor(x => x.Description)
            .MaximumLength(100);

        RuleFor(x => x.SKU)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Must(x => !string.IsNullOrWhiteSpace(x))
            .WithMessage("SKU is required.");

        RuleFor(x => x.ProductType)
            .IsInEnum()
            .WithMessage("Invalid product type.");

        RuleFor(x => x.Price)
            .GreaterThan(0)
            .WithMessage("Price must be greater than zero.");

        When(x => x.ProductType == ProductType.Physical, () =>
        {
            RuleFor(x => x.StockQuantity)
                .NotNull()
                .WithMessage("Stock quantity is required for physical products.")
                .GreaterThanOrEqualTo(0)
                .When(x => x.StockQuantity.HasValue,
                    ApplyConditionTo.CurrentValidator);
        });

        When(x => x.ProductType == ProductType.Digital, () =>
        {
            RuleFor(x => x.StockQuantity)
                .Null()
                .WithMessage("Digital products cannot have stock quantity.");
        });
    }
}
