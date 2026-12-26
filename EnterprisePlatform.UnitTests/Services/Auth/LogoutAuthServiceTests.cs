
using EnterprisePlatform.Application.Abstractions.Auth;
using EnterprisePlatform.Application.Abstractions.Persistence;
using EnterprisePlatform.Application.Features.Auth.Logout;
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace EnterprisePlatform.UnitTests.Services.Auth;

public sealed class LogoutAuthServiceTests
{
    private readonly Mock<IUserRepository> _userRepositoryMock;
    private readonly Mock<IRefreshTokenRepository> _refreshTokenRepositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IPasswordService> _passwordServiceMock;
    private readonly Mock<IJwtTokenService> _jwtTokenServiceMock;
    private readonly Mock<IRefreshTokenGenerator> _refreshTokenGeneratorMock;

    private readonly AuthService _sut;

    public LogoutAuthServiceTests()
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
    public async Task LogoutAsync_WhenTokenNotFound_ReturnsWithoutRevoking()
    {
        // Arrange
        var command = new LogoutCommand("invalid-token");

        SetupTokenHash(command.RefreshToken);

        _refreshTokenRepositoryMock
            .Setup(x => x.GetByTokenHashAsync(
                "hashed-token",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((RefreshToken?)null);

        // Act
        await _sut.LogoutAsync(command, CancellationToken.None);

        // Assert
        VerifyNoRevokeOrTransaction();
    }

    [Fact]
    public async Task LogoutAsync_WhenTokenAlreadyRevoked_ReturnsWithoutRevoking()
    {
        // Arrange
        var command = new LogoutCommand("revoked-token");

        var storedToken = CreateRevokedToken();

        SetupTokenHash(command.RefreshToken);

        _refreshTokenRepositoryMock
            .Setup(x => x.GetByTokenHashAsync(
                "hashed-token",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(storedToken);

        // Act
        await _sut.LogoutAsync(command, CancellationToken.None);

        // Assert
        VerifyNoRevokeOrTransaction();
    }

    [Fact]
    public async Task LogoutAsync_WithValidToken_RevokesToken()
    {
        // Arrange
        var command = new LogoutCommand("valid-token");

        var storedToken = CreateActiveToken();

        SetupTokenHash(command.RefreshToken);

        _refreshTokenRepositoryMock
            .Setup(x => x.GetByTokenHashAsync(
                "hashed-token",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(storedToken);

        SetupTransactionCallback();

        _refreshTokenRepositoryMock
            .Setup(x => x.RevokeIfActiveAsync(
                storedToken.Id,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        await _sut.LogoutAsync(command, CancellationToken.None);

        // Assert
        _refreshTokenRepositoryMock.Verify(
            x => x.RevokeIfActiveAsync(
                storedToken.Id,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _unitOfWorkMock.Verify(
            x => x.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<bool>>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task LogoutAsync_WhenConcurrentRequestAlreadyRevokedToken_ReturnsNormally()
    {
        // Arrange
        var command = new LogoutCommand("valid-token");

        var storedToken = CreateActiveToken();

        SetupTokenHash(command.RefreshToken);

        _refreshTokenRepositoryMock
            .Setup(x => x.GetByTokenHashAsync(
                "hashed-token",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(storedToken);

        SetupTransactionCallback();

        _refreshTokenRepositoryMock
            .Setup(x => x.RevokeIfActiveAsync(
                storedToken.Id,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var exception = await Record.ExceptionAsync(
            () => _sut.LogoutAsync(command, CancellationToken.None));

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public async Task LogoutAsync_HashesIncomingRefreshToken()
    {
        // Arrange
        var command = new LogoutCommand("raw-refresh-token");

        SetupTokenHash(command.RefreshToken);

        _refreshTokenRepositoryMock
            .Setup(x => x.GetByTokenHashAsync(
                "hashed-token",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((RefreshToken?)null);

        // Act
        await _sut.LogoutAsync(command, CancellationToken.None);

        // Assert
        _refreshTokenGeneratorMock.Verify(
            x => x.HashToken("raw-refresh-token"),
            Times.Once);

        _refreshTokenRepositoryMock.Verify(
            x => x.GetByTokenHashAsync(
                "hashed-token",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task LogoutAsync_PassesCancellationTokenToDependencies()
    {
        // Arrange
        var command = new LogoutCommand("valid-token");

        var storedToken = CreateActiveToken();

        using var cts = new CancellationTokenSource();
        var cancellationToken = cts.Token;

        SetupTokenHash(command.RefreshToken);

        _refreshTokenRepositoryMock
            .Setup(x => x.GetByTokenHashAsync(
                "hashed-token",
                cancellationToken))
            .ReturnsAsync(storedToken);

        _unitOfWorkMock
            .Setup(x => x.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<bool>>>(),
                cancellationToken))
            .Returns((
                Func<CancellationToken, Task<bool>> operation,
                CancellationToken ct) => operation(ct));

        _refreshTokenRepositoryMock
            .Setup(x => x.RevokeIfActiveAsync(
                storedToken.Id,
                It.IsAny<DateTime>(),
                cancellationToken))
            .ReturnsAsync(true);

        // Act
        await _sut.LogoutAsync(command, cancellationToken);

        // Assert
        _refreshTokenRepositoryMock.Verify(
            x => x.GetByTokenHashAsync(
                "hashed-token",
                cancellationToken),
            Times.Once);

        _refreshTokenRepositoryMock.Verify(
            x => x.RevokeIfActiveAsync(
                storedToken.Id,
                It.IsAny<DateTime>(),
                cancellationToken),
            Times.Once);
    }

    private void SetupTokenHash(string rawToken)
    {
        _refreshTokenGeneratorMock
            .Setup(x => x.HashToken(rawToken))
            .Returns("hashed-token");
    }

    private void SetupTransactionCallback()
    {
        _unitOfWorkMock
            .Setup(x => x.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<bool>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((
                Func<CancellationToken, Task<bool>> operation,
                CancellationToken ct) => operation(ct));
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

    private RefreshToken CreateActiveToken()
    {
        var user = CreateUser();

        return new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = "hashed-token",
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            RevokedAt = null,
            User = user
        };
    }

    private RefreshToken CreateRevokedToken()
    {
        var token = CreateActiveToken();
        token.RevokedAt = DateTime.UtcNow;

        return token;
    }

    private void VerifyNoRevokeOrTransaction()
    {
        _refreshTokenRepositoryMock.Verify(
            x => x.RevokeIfActiveAsync(
                It.IsAny<Guid>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _unitOfWorkMock.Verify(
            x => x.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task<bool>>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
