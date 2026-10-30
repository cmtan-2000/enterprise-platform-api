using MediatR;
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Application.Abstractions.Persistence;
using EnterprisePlatform.Contracts.Customers;
using MassTransit;

namespace EnterprisePlatform.Application.Features.Customers.CreateCustomer;

public sealed class CreateCustomerHandler
    : IRequestHandler<CreateCustomerCommand, CreateCustomerResult>
{
    private readonly ICustomerRepository _customerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPublishEndpoint _publishEndpoint;

    public CreateCustomerHandler(ICustomerRepository customerRepository, IUnitOfWork unitOfWork, IPublishEndpoint publishEndpoint)
    {
        _customerRepository = customerRepository;
        _unitOfWork = unitOfWork;
        _publishEndpoint = publishEndpoint;
    }

    public async Task<CreateCustomerResult> Handle(CreateCustomerCommand command, CancellationToken cancellationToken)
    {

        var customer = new Customer(
            command.FirstName,
            command.LastName,
            command.Email,
            command.PhoneNumber,
            command.DateOfBirth);

        await _customerRepository.AddAsync(customer, cancellationToken);

        await _publishEndpoint.Publish(
             new CustomerCreated(
                 customer.Id,
                 customer.FirstName,
                 customer.LastName,
                 customer.Email),
             cancellationToken);

        await _unitOfWork.SaveChangesAsync(
            cancellationToken);

        return new CreateCustomerResult(
            customer.Id,
            customer.FirstName,
            customer.LastName,
            customer.Email
        );
    }
}