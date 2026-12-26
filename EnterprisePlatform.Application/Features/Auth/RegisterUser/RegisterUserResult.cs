namespace EnterprisePlatform.Application.Features.Auth.RegisterUser;

public sealed record RegisterUserResult
(
    Guid userId,
    string email,
    string role
);
