
using EnterprisePlatform.Application.Abstractions.Auth;
using EnterprisePlatform.Application.Abstractions.Persistence;
using EnterprisePlatform.Application.Features.Auth.LoginUser;
using EnterprisePlatform.Application.Features.Auth.RefreshToken;
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace EnterprisePlatform.UnitTests.Services.Auth;

public sealed class RefreshAuthServiceTests
{
    private readonly Mock<IUserRepository> _userRepositoryMock;
    private readonly Mock<IRefreshTokenRepository> _refreshTokenRepositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IPasswordService> _passwordServiceMock;
    private readonly Mock<IJwtTokenService> _jwtTokenServiceMock;
    private readonly Mock<IRefreshTokenGenerator> _refreshTokenGeneratorMock;

    private readonly AuthService _sut;

    public RefreshAuthServiceTests()
    {
        _userRepositoryMock = new Mock<IUserRepository>();
        _refreshTokenRepositoryMock = new Mock<IRefreshTokenRepository>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _passwordServiceMock = new Mock<IPasswordService>();
        _jwtTokenServiceMock = new Mock<IJwtTokenService>();
        _refreshTokenGeneratorMock = new Mock<IRefreshTokenGenerator>();

        var jwtSettings = Options.Create(new JwtSettings
        {
            RefreshTokenExpirationDays = 7
        });

        _sut = new AuthService(
            _userRepositoryMock.Object,
            _refreshTokenRepositoryMock.Object,
            _unitOfWorkMock.Object,
            _passwordServiceMock.Object,
            _jwtTokenServiceMock.Object,
            _refreshTokenGeneratorMock.Object,
            jwtSettings
        );
    }

    [Fact]
    public async Task RefreshAsync_WhenTokenNotFound_ReturnsNull()
    {
        // Arrange
        var command = new RefreshTokenCommand("invalid-token");

        _refreshTokenGeneratorMock
            .Setup(x => x.HashToken(command.RefreshToken))
            .Returns("hashed-token");

        _refreshTokenRepositoryMock
            .Setup(x => x.GetByTokenHashAsync(
                "hashed-token",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((RefreshToken?)null);

        // Act
        var result = await _sut.RefreshAsync(
            command,
            CancellationToken.None);

        // Assert
        Assert.Null(result);
        VerifyRotationDidNotHappen();
    }

    [Fact]
    public async Task RefreshAsync_WhenTokenAlreadyRevoked_ReturnsNull()
    {
        // Arrange
        var command = new RefreshTokenCommand("revoked-token");

        var storedToken = CreateStoredToken();
        storedToken.RevokedAt = DateTime.UtcNow;

        SetupStoredToken(command, storedToken);

        // Act
        var result = await _sut.RefreshAsync(
            command,
            CancellationToken.None);

        // Assert
        Assert.Null(result);
        VerifyRotationDidNotHappen();
    }

    [Fact]
    public async Task RefreshAsync_WhenTokenExpired_ReturnsNull()
    {
        // Arrange
        var command = new RefreshTokenCommand("expired-token");

        var storedToken = CreateStoredToken();
        storedToken.ExpiresAt = DateTime.UtcNow.AddMinutes(-5);

        SetupStoredToken(command, storedToken);

        // Act
        var result = await _sut.RefreshAsync(
            command,
            CancellationToken.None);

        // Assert
        Assert.Null(result);
        VerifyRotationDidNotHappen();
    }

    [Fact]
    public async Task RefreshAsync_WhenUserIsInactive_ReturnsNull()
    {
        // Arrange
        var command = new RefreshTokenCommand("valid-token");

        var storedToken = CreateStoredToken();
        storedToken.User.IsActive = false;

        SetupStoredToken(command, storedToken);

        // Act
        var result = await _sut.RefreshAsync(
            command,
            CancellationToken.None);

        // Assert
        Assert.Null(result);
        VerifyRotationDidNotHappen();
    }

    [Fact]
    public async Task RefreshAsync_WithValidToken_ReturnsNewAuthTokenResult()
    {
        // Arrange
        var command = new RefreshTokenCommand("old-refresh-token");
        var storedToken = CreateStoredToken();

        SetupStoredToken(command, storedToken);
        SetupSuccessfulRotation(storedToken);

        // Act
        var result = await _sut.RefreshAsync(
            command,
            CancellationToken.None);

        // Assert
        Assert.NotNull(result);

        Assert.Equal("new-access-token", result.AccessToken);
        Assert.Equal("new-refresh-token", result.RefreshToken);
        Assert.Equal(storedToken.User.Id, result.UserId);
        Assert.Equal(storedToken.User.Email, result.Email);
        Assert.Equal(storedToken.User.Role, result.Role);
    }

    [Fact]
    public async Task RefreshAsync_WhenRevokeFails_ReturnsNull()
    {
        // Arrange
        var command = new RefreshTokenCommand("old-refresh-token");
        var storedToken = CreateStoredToken();

        SetupStoredToken(command, storedToken);

        _unitOfWorkMock
            .Setup(x => x.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<bool>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((
                Func<CancellationToken, Task<bool>> operation,
                CancellationToken ct) => operation(ct));

        _refreshTokenRepositoryMock
            .Setup(x => x.RevokeIfActiveAsync(
                storedToken.Id,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await _sut.RefreshAsync(
            command,
            CancellationToken.None);

        // Assert
        Assert.Null(result);

        _refreshTokenRepositoryMock.Verify(
            x => x.AddAsync(
                It.IsAny<RefreshToken>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RefreshAsync_WhenRotationSucceeds_RevokesOldTokenAndSavesNewToken()
    {
        // Arrange
        var command = new RefreshTokenCommand("old-refresh-token");
        var storedToken = CreateStoredToken();

        SetupStoredToken(command, storedToken);
        SetupSuccessfulRotation(storedToken);

        RefreshToken? savedToken = null;

        _refreshTokenRepositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<RefreshToken>(),
                It.IsAny<CancellationToken>()))
            .Callback<RefreshToken, CancellationToken>(
                (token, _) => savedToken = token)
            .Returns(Task.CompletedTask);

        // Act
        await _sut.RefreshAsync(command, CancellationToken.None);

        // Assert
        _refreshTokenRepositoryMock.Verify(
            x => x.RevokeIfActiveAsync(
                storedToken.Id,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        Assert.NotNull(savedToken);
        Assert.Equal(storedToken.User.Id, savedToken.UserId);
        Assert.Equal("hashed-new-refresh-token", savedToken.TokenHash);

        _refreshTokenRepositoryMock.Verify(
            x => x.AddAsync(
                It.IsAny<RefreshToken>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    private User CreateUser()
    {
        return new User
        {
            Id = Guid.NewGuid(),
            Email = "test@example.com",
            PasswordHash = "hashed-password",
            Role = "User",
            IsActive = true
        };
    }

    private RefreshToken CreateStoredToken()
    {
        var user = CreateUser();

        return new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = "hashed-old-refresh-token",
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            RevokedAt = null,
            User = user
        };
    }

    private void SetupStoredToken(
        RefreshTokenCommand command,
        RefreshToken storedToken)
    {
        _refreshTokenGeneratorMock
            .Setup(x => x.HashToken(command.RefreshToken))
            .Returns("hashed-token");

        _refreshTokenRepositoryMock
            .Setup(x => x.GetByTokenHashAsync(
                "hashed-token",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(storedToken);
    }

    private void SetupSuccessfulRotation(RefreshToken storedToken)
    {
        _jwtTokenServiceMock
            .Setup(x => x.GenerateAccessToken(storedToken.User))
            .Returns("new-access-token");

        _refreshTokenGeneratorMock
            .Setup(x => x.GenerateToken())
            .Returns("new-refresh-token");

        _refreshTokenGeneratorMock
            .Setup(x => x.HashToken("new-refresh-token"))
            .Returns("hashed-new-refresh-token");

        _refreshTokenRepositoryMock
            .Setup(x => x.RevokeIfActiveAsync(
                storedToken.Id,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _refreshTokenRepositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<RefreshToken>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Execute the actual transaction callback.
        _unitOfWorkMock
            .Setup(x => x.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<bool>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((
                Func<CancellationToken, Task<bool>> operation,
                CancellationToken ct) => operation(ct));
    }

    private void VerifyRotationDidNotHappen()
    {
        _refreshTokenRepositoryMock.Verify(
            x => x.RevokeIfActiveAsync(
                It.IsAny<Guid>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _refreshTokenRepositoryMock.Verify(
            x => x.AddAsync(
                It.IsAny<RefreshToken>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _unitOfWorkMock.Verify(
            x => x.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<bool>>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
