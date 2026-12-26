
using EnterprisePlatform.Application.Abstractions.Auth;
using EnterprisePlatform.Application.Abstractions.Persistence;
using EnterprisePlatform.Application.Exceptions;
using EnterprisePlatform.Application.Features.Auth.RegisterUser;
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace EnterprisePlatform.UnitTests.Services.Auth;

public sealed class RegisterAuthServiceTests
{
    private readonly Mock<IUserRepository> _userRepositoryMock;
    private readonly Mock<IRefreshTokenRepository> _refreshTokenRepositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IPasswordService> _passwordServiceMock;
    private readonly Mock<IJwtTokenService> _jwtTokenServiceMock;
    private readonly Mock<IRefreshTokenGenerator> _refreshTokenGeneratorMock;

    private readonly AuthService _sut;

    public RegisterAuthServiceTests()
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
    public async Task RegisterAsync_WithValidData_ReturnsRegisterUserResult()
    {
        // Arrange
        var command = new RegisterUserCommand(
            "test@example.com",
            "Password123!"
        );

        _userRepositoryMock
            .Setup(x => x.ExistsByEmailAsync(
                "test@example.com",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _passwordServiceMock
            .Setup(x => x.HashPassword(command.Password))
            .Returns("hashed-password");

        _userRepositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<User>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        var result = await _sut.RegisterAsync(
            command,
            CancellationToken.None);

        // Assert
        Assert.NotNull(result);
        Assert.NotEqual(Guid.Empty, result.userId);
        Assert.Equal("test@example.com", result.email);
        Assert.Equal("User", result.role);

        _userRepositoryMock.Verify(
            x => x.AddAsync(
                It.Is<User>(user =>
                    user.Email == "test@example.com" &&
                    user.PasswordHash == "hashed-password" &&
                    user.Role == "User" &&
                    user.IsActive),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _unitOfWorkMock.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_WhenEmailAlreadyExists_ThrowsConflictException()
    {
        // Arrange
        var command = new RegisterUserCommand(
            "test@example.com",
            "Password123!"
        );

        _userRepositoryMock
            .Setup(x => x.ExistsByEmailAsync(
                "test@example.com",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act & Assert
        await Assert.ThrowsAsync<ConflictException>(
            () => _sut.RegisterAsync(command, CancellationToken.None));

        _passwordServiceMock.Verify(
            x => x.HashPassword(It.IsAny<string>()),
            Times.Never);

        _userRepositoryMock.Verify(
            x => x.AddAsync(
                It.IsAny<User>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        _unitOfWorkMock.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_NormalizesEmailBeforeCheckingRepository()
    {
        // Arrange
        var command = new RegisterUserCommand(
            "  TEST@EXAMPLE.COM  ",
            "Password123!"
        );

        _userRepositoryMock
            .Setup(x => x.ExistsByEmailAsync(
                "test@example.com",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _passwordServiceMock
            .Setup(x => x.HashPassword(command.Password))
            .Returns("hashed-password");

        _userRepositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<User>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        var result = await _sut.RegisterAsync(command, CancellationToken.None);

        // Assert
        Assert.Equal("test@example.com", result.email);

        _userRepositoryMock.Verify(
            x => x.ExistsByEmailAsync(
                "test@example.com",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_HashesPasswordBeforeSavingUser()
    {
        // Arrange
        var command = new RegisterUserCommand(
            "test@example.com",
            "Password123!"
        );

        _userRepositoryMock
            .Setup(x => x.ExistsByEmailAsync(
                command.Email,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        _passwordServiceMock
            .Setup(x => x.HashPassword(command.Password))
            .Returns("hashed-password");

        _userRepositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<User>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        User? savedUser = null;

        _userRepositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<User>(),
                It.IsAny<CancellationToken>()))
            .Callback<User, CancellationToken>(
                (user, _) => savedUser = user)
            .Returns(Task.CompletedTask);

        // Act
        await _sut.RegisterAsync(command, CancellationToken.None);

        // Assert
        Assert.NotNull(savedUser);
        Assert.Equal("hashed-password", savedUser.PasswordHash);
        Assert.NotEqual(command.Password, savedUser.PasswordHash);

        _passwordServiceMock.Verify(
            x => x.HashPassword(command.Password),
            Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_PassesCancellationTokenToDependencies()
    {
        // Arrange
        var command = new RegisterUserCommand(
            "test@example.com",
            "Password123!"
        );

        using var cts = new CancellationTokenSource();
        var cancellationToken = cts.Token;

        _userRepositoryMock
            .Setup(x => x.ExistsByEmailAsync(
                command.Email,
                cancellationToken))
            .ReturnsAsync(false);

        _passwordServiceMock
            .Setup(x => x.HashPassword(command.Password))
            .Returns("hashed-password");

        _userRepositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<User>(),
                cancellationToken))
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(x => x.SaveChangesAsync(cancellationToken))
            .ReturnsAsync(1);

        // Act
        await _sut.RegisterAsync(command, cancellationToken);

        // Assert
        _userRepositoryMock.Verify(
            x => x.ExistsByEmailAsync(command.Email, cancellationToken),
            Times.Once);

        _userRepositoryMock.Verify(
            x => x.AddAsync(It.IsAny<User>(), cancellationToken),
            Times.Once);

        _unitOfWorkMock.Verify(
            x => x.SaveChangesAsync(cancellationToken),
            Times.Once);
    }
}
