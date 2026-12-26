namespace EnterprisePlatform.Application.Abstractions.Auth;

public interface IRefreshTokenGenerator
{
    string GenerateToken();

    string HashToken(string token);
}