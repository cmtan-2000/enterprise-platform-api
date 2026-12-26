using System.Net;
using EnterprisePlatform.Application.Abstractions.Auth;
using EnterprisePlatform.Application.Abstractions.Persistence;
using EnterprisePlatform.Application.Exceptions;
using EnterprisePlatform.Application.Features.Auth.LoginUser;
using EnterprisePlatform.Application.Features.Auth.Logout;
using EnterprisePlatform.Application.Features.Auth.RefreshToken;
using EnterprisePlatform.Application.Features.Auth.RegisterUser;
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EnterprisePlatform.Infrastructure.Security
{
    public class AuthService : IAuthService
    {
        private readonly IUserRepository _userRepository;
        private readonly IRefreshTokenRepository _refreshTokenRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPasswordService _passwordService;
        private readonly IJwtTokenService _jwtTokenService;
        private readonly IRefreshTokenGenerator _refreshTokenGenerator;
        private readonly IOptions<JwtSettings> _jwtSettings;
        public AuthService(
            IUserRepository userRepository,
            IRefreshTokenRepository refreshTokenRepository,
            IUnitOfWork unitOfWork,
            IPasswordService passwordService,
            IJwtTokenService jwtTokenService,
            IRefreshTokenGenerator refreshTokenGenerator,
            IOptions<JwtSettings> jwtSettings)
        {
            _userRepository = userRepository;
            _refreshTokenRepository = refreshTokenRepository;
            _unitOfWork = unitOfWork;
            _passwordService = passwordService;
            _jwtTokenService = jwtTokenService;
            _refreshTokenGenerator = refreshTokenGenerator;
            _jwtSettings = jwtSettings;
        }

        public async Task<AuthTokenResult?> LoginAsync(LoginUserCommand request, CancellationToken cancellationToken = default)
        {
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();

            var user = await _userRepository.GetActiveByEmailAsync(normalizedEmail, cancellationToken);

            if (user is null)
                return null;

            var isPasswordValid = _passwordService.VerifyPassword(
                request.Password,
                user.PasswordHash
            );

            if (!isPasswordValid)
                return null;

            var tokens = GenerateTokenPair(user);

            //  Generate Access Token
            // var accessToken = _jwtTokenService.GenerateAccessToken(user);

            // //  Generate Refresh Token
            // var refreshToken = _refreshTokenGenerator.GenerateToken();

            // var tokenHash = _refreshTokenGenerator.HashToken(refreshToken);

            // var refreshTokenEntity = new RefreshToken
            // {
            //     Id = Guid.NewGuid(),
            //     UserId = user.Id,
            //     TokenHash = tokenHash,
            //     ExpiresAt = DateTime.UtcNow.AddDays(_jwtSettings.Value.RefreshTokenExpirationDays),
            //     CreatedAt = DateTime.UtcNow
            // };

            await _refreshTokenRepository.AddAsync(
                tokens.RefreshTokenEntity,
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return new AuthTokenResult(
                tokens.AccessToken,
                tokens.RefreshToken,
                user.Id,
                user.Email,
                user.Role
            );
        }

        public async Task<AuthTokenResult?> RefreshAsync(RefreshTokenCommand request, CancellationToken cancellationToken)
        {
            // 1. Hash incoming refresh token
            var tokenHash = _refreshTokenGenerator.HashToken(
                request.RefreshToken);

            // 2. Find existing refresh token
            var storedToken = await _refreshTokenRepository.GetByTokenHashAsync(
                tokenHash,
                cancellationToken);

            // 3. Validate token
            if (storedToken is null ||
                storedToken.RevokedAt.HasValue ||
                storedToken.ExpiresAt <= DateTime.UtcNow)
            {
                return null;
            }

            var user = storedToken.User;

            if (user is null || !user.IsActive)
                return null;

            // 5. Generate new token pair
            var tokens = GenerateTokenPair(user);

            // 4. Execute rotation in one transaction
            var rotated = await _unitOfWork.ExecuteInTransactionAsync(
                async ct =>
                {
                    // Revoke old token only if it is still active
                    var revoked = await _refreshTokenRepository
                        .RevokeIfActiveAsync(
                            storedToken.Id,
                            DateTime.UtcNow,
                            ct);

                    if (!revoked)
                        return false;

                    // Insert new refresh token
                    await _refreshTokenRepository.AddAsync(
                        tokens.RefreshTokenEntity,
                        ct);

                    return true;
                },
                cancellationToken);

            if (!rotated)
                return null;

            return new AuthTokenResult(
                tokens.AccessToken,
                tokens.RefreshToken,
                user.Id,
                user.Email,
                user.Role);
        }

        private GeneratedTokenPair GenerateTokenPair(User user)
        {
            var accessToken = _jwtTokenService.GenerateAccessToken(user);

            var refreshToken = _refreshTokenGenerator.GenerateToken();

            var tokenHash = _refreshTokenGenerator.HashToken(refreshToken);

            var refreshTokenEntity = new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TokenHash = tokenHash,
                ExpiresAt = DateTime.UtcNow.AddDays(
                    _jwtSettings.Value.RefreshTokenExpirationDays),
                CreatedAt = DateTime.UtcNow
            };

            return new GeneratedTokenPair(
                accessToken,
                refreshToken,
                refreshTokenEntity);
        }

        private sealed record GeneratedTokenPair(
            string AccessToken,
            string RefreshToken,
            RefreshToken RefreshTokenEntity
        );

        public async Task<RegisterUserResult> RegisterAsync(RegisterUserCommand request, CancellationToken cancellationToken)
        {
            var email = request.Email.Trim().ToLowerInvariant();

            Console.WriteLine("[REGISTER] Step 1: Checking existing email.");

            var existingUser = await _userRepository.ExistsByEmailAsync(
                email,
                cancellationToken);

            if (existingUser)
                throw new ConflictException(
                    "Email is already registered.",
                    HttpStatusCode.Conflict.ToString());

            Console.WriteLine("[REGISTER] Step 2: Hashing password.");

            var passwordHash = _passwordService.HashPassword(request.Password);

            Console.WriteLine("[REGISTER] Step 3: Creating user.");

            var user = new User
            {
                Id = Guid.NewGuid(),
                Email = email,
                PasswordHash = passwordHash,
                Role = "User",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            Console.WriteLine("[REGISTER] Step 4: Adding user.");

            await _userRepository.AddAsync(user, cancellationToken);

            Console.WriteLine("[REGISTER] Step 5: Saving changes.");

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            Console.WriteLine("[REGISTER] Step 6: Completed.");

            return new RegisterUserResult(
                user.Id,
                user.Email,
                user.Role);
        }

        public async Task LogoutAsync(LogoutCommand request, CancellationToken cancellationToken)
        {
            var tokenHash = _refreshTokenGenerator.HashToken(request.RefreshToken);

            var storedToken = await _refreshTokenRepository.GetByTokenHashAsync(
                tokenHash,
                cancellationToken);

            if (storedToken is null || storedToken.RevokedAt.HasValue)
                return;

            await _unitOfWork.ExecuteInTransactionAsync(
                async ct =>
                {
                    await _refreshTokenRepository.RevokeIfActiveAsync(
                        storedToken.Id,
                        DateTime.UtcNow,
                        ct);

                    return true;
                },
                cancellationToken);
        }
    }
}