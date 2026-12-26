using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnterprisePlatform.Application.Abstractions.Auth;

using MediatR;

namespace EnterprisePlatform.Application.Features.Auth.LoginUser
{
    public sealed class LoginUserHandler : IRequestHandler<LoginUserCommand, AuthTokenResult>
    {
        private readonly IAuthService _authService;

        public LoginUserHandler(IAuthService authService)
        {
            _authService = authService;
        }

        public async Task<AuthTokenResult> Handle(LoginUserCommand request, CancellationToken cancellationToken)
        {
            var result = await _authService.LoginAsync(
                request,
                cancellationToken
            );

            if (result is null)
            {
                throw new UnauthorizedAccessException(
                    "Invalid email or password."
                );
            }

            return new AuthTokenResult(
                result.AccessToken!,
                result.RefreshToken!,
                result.UserId!,
                result.Email!,
                result.Role!
            );
        }
    }
}