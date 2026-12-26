using EnterprisePlatform.Application.Features.Auth.LoginUser;
using EnterprisePlatform.Application.Features.Auth.Logout;
using EnterprisePlatform.Application.Features.Auth.RefreshToken;
using EnterprisePlatform.Application.Features.Auth.RegisterUser;

namespace EnterprisePlatform.Application.Abstractions.Auth
{
    public interface IAuthService
    {
        Task<AuthTokenResult?> LoginAsync(
            LoginUserCommand request,
            CancellationToken cancellationToken = default
        );

        Task<RegisterUserResult> RegisterAsync(
            RegisterUserCommand request,
            CancellationToken cancellationToken);

        Task<AuthTokenResult?> RefreshAsync(
            RefreshTokenCommand request,
            CancellationToken cancellationToken);

        Task LogoutAsync(
            LogoutCommand request,
            CancellationToken cancellationToken);
    }
}