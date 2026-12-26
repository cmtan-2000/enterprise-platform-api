using MediatR;

namespace EnterprisePlatform.Application.Features.Auth.LoginUser;

public sealed record LoginUserCommand(
    string Email,
    string Password
) : IRequest<AuthTokenResult>;
