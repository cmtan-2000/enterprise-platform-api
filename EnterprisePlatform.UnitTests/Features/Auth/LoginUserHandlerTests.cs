
using EnterprisePlatform.Application.Abstractions.Auth;
using EnterprisePlatform.Application.Features.Auth.LoginUser;
using Moq;
using Xunit;

namespace EnterprisePlatform.UnitTests.Features.Auth;

public sealed class LoginUserHandlerTests
{
    private readonly Mock<IAuthService> _authServiceMock;
    private readonly LoginUserHandler _sut;

    public LoginUserHandlerTests()
    {
        _authServiceMock = new Mock<IAuthService>();
        _sut = new LoginUserHandler(_authServiceMock.Object);
    }

    [Fact]
    public async Task Handle_WhenLoginSucceeds_ReturnsAuthTokenResult()
    {
        // Arrange
        var command = new LoginUserCommand(
            "test@example.com",
            "Password123!"
        );

        var expectedResult = new AuthTokenResult(
            "access-token",
            "refresh-token",
            Guid.NewGuid(),
            "test@example.com",
            "User"
        );

        _authServiceMock
            .Setup(x => x.LoginAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResult);

        // Act
        var result = await _sut.Handle(
            command,
            CancellationToken.None
        );

        // Assert
        Assert.NotNull(result);
        Assert.Equal(expectedResult.AccessToken, result.AccessToken);
        Assert.Equal(expectedResult.RefreshToken, result.RefreshToken);
        Assert.Equal(expectedResult.UserId, result.UserId);
        Assert.Equal(expectedResult.Email, result.Email);
        Assert.Equal(expectedResult.Role, result.Role);

        _authServiceMock.Verify(
            x => x.LoginAsync(command, CancellationToken.None),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_WhenLoginFails_ThrowsUnauthorizedAccessException()
    {
        // Arrange
        var command = new LoginUserCommand(
            "test@example.com",
            "WrongPassword"
        );

        _authServiceMock
            .Setup(x => x.LoginAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuthTokenResult?)null);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _sut.Handle(command, CancellationToken.None)
        );

        Assert.Equal("Invalid email or password.", exception.Message);

        _authServiceMock.Verify(
            x => x.LoginAsync(command, CancellationToken.None),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_PassesCancellationTokenToAuthService()
    {
        // Arrange
        var command = new LoginUserCommand(
            "test@example.com",
            "Password123!"
        );

        using var cts = new CancellationTokenSource();
        var cancellationToken = cts.Token;

        var expectedResult = new AuthTokenResult(
            "access-token",
            "refresh-token",
            Guid.NewGuid(),
            "test@example.com",
            "User"
        );

        _authServiceMock
            .Setup(x => x.LoginAsync(command, cancellationToken))
            .ReturnsAsync(expectedResult);

        // Act
        await _sut.Handle(command, cancellationToken);

        // Assert
        _authServiceMock.Verify(
            x => x.LoginAsync(command, cancellationToken),
            Times.Once
        );
    }
}
