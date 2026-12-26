namespace EnterprisePlatform.Application.Features.Auth.LoginUser;

public sealed record AuthTokenResult(
    string AccessToken,
    string RefreshToken,
    Guid UserId,
    string Email,
    string Role
);
