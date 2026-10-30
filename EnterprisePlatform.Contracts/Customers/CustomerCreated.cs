namespace EnterprisePlatform.Contracts.Customers;

public sealed record CustomerCreated(
    Guid CustomerId,
    string FirstName,
    string LastName,
    string Email
);