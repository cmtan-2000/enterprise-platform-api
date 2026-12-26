using MediatR;

namespace EnterprisePlatform.Application.Features.Auth.RegisterUser;

public sealed record RegisterUserCommand(
    string Email,
    string Password
) : IRequest<RegisterUserResult>;
