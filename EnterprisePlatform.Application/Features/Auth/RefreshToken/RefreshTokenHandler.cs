using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnterprisePlatform.Application.Abstractions.Auth;
using EnterprisePlatform.Application.Features.Auth.LoginUser;
using MediatR;

namespace EnterprisePlatform.Application.Features.Auth.RefreshToken
{
    public class RefreshTokenHandler : IRequestHandler<RefreshTokenCommand, AuthTokenResult?>
    {
        private readonly IAuthService _authService;
        public RefreshTokenHandler(IAuthService authService)
        {
            _authService = authService;
        }

        public async Task<AuthTokenResult?> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
        {
            var result = await _authService.RefreshAsync(request, cancellationToken);

            if (result is null) throw new UnauthorizedAccessException("Invalid or expired refresh token.");

            return result;
        }
    }
}