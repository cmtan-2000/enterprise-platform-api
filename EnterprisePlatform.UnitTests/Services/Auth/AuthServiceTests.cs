
using EnterprisePlatform.Application.Abstractions.Auth;
using EnterprisePlatform.Application.Abstractions.Persistence;
using EnterprisePlatform.Application.Features.Auth.LoginUser;
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace EnterprisePlatform.UnitTests.Services.Auth;

public sealed class AuthServiceTests
{
    private readonly Mock<IUserRepository> _userRepositoryMock;
    private readonly Mock<IRefreshTokenRepository> _refreshTokenRepositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IPasswordService> _passwordServiceMock;
    private readonly Mock<IJwtTokenService> _jwtTokenServiceMock;
    private readonly Mock<IRefreshTokenGenerator> _refreshTokenGeneratorMock;

    private readonly AuthService _sut;

    public AuthServiceTests()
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
    public async Task LoginAsync_WithValidCredentials_ReturnsAuthTokenResult()
    {
        // Arrange
        var cancellationToken = CancellationToken.None;

        var command = new LoginUserCommand(
            "TEST@example.com",
            "Password123!"
        );

        var user = CreateUser();

        _userRepositoryMock
            .Setup(x => x.GetActiveByEmailAsync(
                "test@example.com",
                cancellationToken))
            .ReturnsAsync(user);

        _passwordServiceMock
            .Setup(x => x.VerifyPassword(
                command.Password,
                user.PasswordHash))
            .Returns(true);

        SetupSuccessfulTokenGeneration(user, cancellationToken);

        // Act
        var result = await _sut.LoginAsync(command, cancellationToken);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("access-token", result.AccessToken);
        Assert.Equal("refresh-token", result.RefreshToken);
        Assert.Equal(user.Id, result.UserId);
        Assert.Equal(user.Email, result.Email);
        Assert.Equal(user.Role, result.Role);

        _refreshTokenRepositoryMock.Verify(
            x => x.AddAsync(
                It.Is<RefreshToken>(token =>
                    token.UserId == user.Id &&
                    token.TokenHash == "hashed-refresh-token"),
                cancellationToken),
            Times.Once);

        _unitOfWorkMock.Verify(
            x => x.SaveChangesAsync(cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task LoginAsync_WhenUserNotFound_ReturnsNull()
    {
        // Arrange
        var command = new LoginUserCommand(
            "unknown@example.com",
            "Password123!"
        );

        _userRepositoryMock
            .Setup(x => x.GetActiveByEmailAsync(
                "unknown@example.com",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        // Act
        var result = await _sut.LoginAsync(command);

        // Assert
        Assert.Null(result);

        _passwordServiceMock.Verify(
            x => x.VerifyPassword(
                It.IsAny<string>(),
                It.IsAny<string>()),
            Times.Never);

        VerifyNoTokenGenerationOrPersistence();
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordIsInvalid_ReturnsNull()
    {
        // Arrange
        var user = CreateUser();

        var command = new LoginUserCommand(
            user.Email,
            "WrongPassword"
        );

        _userRepositoryMock
            .Setup(x => x.GetActiveByEmailAsync(
                user.Email,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        _passwordServiceMock
            .Setup(x => x.VerifyPassword(
                command.Password,
                user.PasswordHash))
            .Returns(false);

        // Act
        var result = await _sut.LoginAsync(command);

        // Assert
        Assert.Null(result);

        _passwordServiceMock.Verify(
            x => x.VerifyPassword(
                command.Password,
                user.PasswordHash),
            Times.Once);

        VerifyNoTokenGenerationOrPersistence();
    }

    [Fact]
    public async Task LoginAsync_NormalizesEmailBeforeQueryingRepository()
    {
        // Arrange
        var command = new LoginUserCommand(
            "  TEST@EXAMPLE.COM  ",
            "Password123!"
        );

        _userRepositoryMock
            .Setup(x => x.GetActiveByEmailAsync(
                "test@example.com",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        // Act
        await _sut.LoginAsync(command);

        // Assert
        _userRepositoryMock.Verify(
            x => x.GetActiveByEmailAsync(
                "test@example.com",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task LoginAsync_SavesHashedRefreshToken_NotRawToken()
    {
        // Arrange
        var user = CreateUser();

        var command = new LoginUserCommand(
            user.Email,
            "Password123!"
        );

        _userRepositoryMock
            .Setup(x => x.GetActiveByEmailAsync(
                user.Email,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        _passwordServiceMock
            .Setup(x => x.VerifyPassword(
                command.Password,
                user.PasswordHash))
            .Returns(true);

        SetupSuccessfulTokenGeneration(user, CancellationToken.None);

        RefreshToken? savedToken = null;

        _refreshTokenRepositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<RefreshToken>(),
                It.IsAny<CancellationToken>()))
            .Callback<RefreshToken, CancellationToken>(
                (token, _) => savedToken = token)
            .Returns(Task.CompletedTask);

        // Act
        await _sut.LoginAsync(command);

        // Assert
        Assert.NotNull(savedToken);

        Assert.Equal(user.Id, savedToken.UserId);
        Assert.Equal("hashed-refresh-token", savedToken.TokenHash);

        Assert.NotEqual(
            "refresh-token",
            savedToken.TokenHash);

        _unitOfWorkMock.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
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

    private void SetupSuccessfulTokenGeneration(
        User user,
        CancellationToken cancellationToken)
    {
        _jwtTokenServiceMock
            .Setup(x => x.GenerateAccessToken(user))
            .Returns("access-token");

        _refreshTokenGeneratorMock
            .Setup(x => x.GenerateToken())
            .Returns("refresh-token");

        _refreshTokenGeneratorMock
            .Setup(x => x.HashToken("refresh-token"))
            .Returns("hashed-refresh-token");

        _refreshTokenRepositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<RefreshToken>(),
                cancellationToken))
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(x => x.SaveChangesAsync(cancellationToken))
            .ReturnsAsync(1);
    }

    private void VerifyNoTokenGenerationOrPersistence()
    {
        _jwtTokenServiceMock.Verify(
            x => x.GenerateAccessToken(It.IsAny<User>()),
            Times.Never);

        _refreshTokenGeneratorMock.Verify(
            x => x.GenerateToken(),
            Times.Never);

        _refreshTokenRepositoryMock.Verify(
            x => x.AddAsync(
                It.IsAny<RefreshToken>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _unitOfWorkMock.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
