
using EnterprisePlatform.Application.Abstractions.Auth;
using EnterprisePlatform.Application.Features.Auth.LoginUser;
using EnterprisePlatform.Application.Features.Auth.RefreshToken;
using Moq;
using Xunit;

namespace EnterprisePlatform.UnitTests.Features.Auth;

public sealed class RefreshTokenHandlerTests
{
    private readonly Mock<IAuthService> _authServiceMock;
    private readonly RefreshTokenHandler _sut;

    public RefreshTokenHandlerTests()
    {
        _authServiceMock = new Mock<IAuthService>();
        _sut = new RefreshTokenHandler(_authServiceMock.Object);
    }

    [Fact]
    public async Task Handle_WhenRefreshSucceeds_ReturnsNewAuthTokenResult()
    {
        // Arrange
        var command = new RefreshTokenCommand("old-refresh-token");

        var expectedResult = new AuthTokenResult(
            "new-access-token",
            "new-refresh-token",
            Guid.NewGuid(),
            "test@example.com",
            "User"
        );

        _authServiceMock
            .Setup(x => x.RefreshAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResult);

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        Assert.Equal(expectedResult, result);

        _authServiceMock.Verify(
            x => x.RefreshAsync(command, CancellationToken.None),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_WhenRefreshFails_ThrowsUnauthorizedAccessException()
    {
        // Arrange
        var command = new RefreshTokenCommand("invalid-refresh-token");

        _authServiceMock
            .Setup(x => x.RefreshAsync(command, It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuthTokenResult?)null);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _sut.Handle(command, CancellationToken.None)
        );

        Assert.Equal(
            "Invalid or expired refresh token.",
            exception.Message
        );

        _authServiceMock.Verify(
            x => x.RefreshAsync(command, CancellationToken.None),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_PassesCancellationTokenToAuthService()
    {
        // Arrange
        var command = new RefreshTokenCommand("old-refresh-token");

        using var cts = new CancellationTokenSource();
        var cancellationToken = cts.Token;

        var expectedResult = new AuthTokenResult(
            "new-access-token",
            "new-refresh-token",
            Guid.NewGuid(),
            "test@example.com",
            "User"
        );

        _authServiceMock
            .Setup(x => x.RefreshAsync(command, cancellationToken))
            .ReturnsAsync(expectedResult);

        // Act
        await _sut.Handle(command, cancellationToken);

        // Assert
        _authServiceMock.Verify(
            x => x.RefreshAsync(command, cancellationToken),
            Times.Once
        );
    }
}
