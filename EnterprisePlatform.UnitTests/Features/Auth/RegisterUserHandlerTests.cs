
using EnterprisePlatform.Application.Abstractions.Auth;
using EnterprisePlatform.Application.Features.Auth.RegisterUser;
using Moq;
using Xunit;

namespace EnterprisePlatform.UnitTests.Features.Auth;

public sealed class RegisterUserHandlerTests
{
    private readonly Mock<IAuthService> _authServiceMock;
    private readonly RegisterUserHandler _sut;

    public RegisterUserHandlerTests()
    {
        _authServiceMock = new Mock<IAuthService>();
        _sut = new RegisterUserHandler(_authServiceMock.Object);
    }

    [Fact]
    public async Task Handle_WhenRegistrationSucceeds_ReturnsRegisterUserResult()
    {
        // Arrange
        var command = new RegisterUserCommand(
            "test@example.com",
            "Password123!"
        );

        var expectedResult = new RegisterUserResult(
            Guid.NewGuid(),
            "test@example.com",
            "User"
        );

        _authServiceMock
            .Setup(x => x.RegisterAsync(
                command,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResult);

        // Act
        var result = await _sut.Handle(
            command,
            CancellationToken.None
        );

        // Assert
        Assert.Equal(expectedResult, result);

        _authServiceMock.Verify(
            x => x.RegisterAsync(command, CancellationToken.None),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_PassesCancellationTokenToAuthService()
    {
        // Arrange
        var command = new RegisterUserCommand(
            "test@example.com",
            "Password123!"
        );

        using var cts = new CancellationTokenSource();
        var cancellationToken = cts.Token;

        var expectedResult = new RegisterUserResult(
            Guid.NewGuid(),
            "test@example.com",
            "User"
        );

        _authServiceMock
            .Setup(x => x.RegisterAsync(command, cancellationToken))
            .ReturnsAsync(expectedResult);

        // Act
        await _sut.Handle(command, cancellationToken);

        // Assert
        _authServiceMock.Verify(
            x => x.RegisterAsync(command, cancellationToken),
            Times.Once
        );
    }
}
