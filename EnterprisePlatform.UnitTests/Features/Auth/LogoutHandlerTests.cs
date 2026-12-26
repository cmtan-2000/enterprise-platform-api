
using EnterprisePlatform.Application.Abstractions.Auth;
using EnterprisePlatform.Application.Features.Auth.Logout;
using MediatR;
using Moq;
using Xunit;

namespace EnterprisePlatform.UnitTests.Features.Auth;

public sealed class LogoutHandlerTests
{
    private readonly Mock<IAuthService> _authServiceMock;
    private readonly LogoutHandler _sut;

    public LogoutHandlerTests()
    {
        _authServiceMock = new Mock<IAuthService>();
        _sut = new LogoutHandler(_authServiceMock.Object);
    }

    [Fact]
    public async Task Handle_WhenLogoutSucceeds_ReturnsUnitValue()
    {
        // Arrange
        var command = new LogoutCommand("refresh-token");

        _authServiceMock
            .Setup(x => x.LogoutAsync(
                command,
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _sut.Handle(
            command,
            CancellationToken.None
        );

        // Assert
        Assert.Equal(Unit.Value, result);

        _authServiceMock.Verify(
            x => x.LogoutAsync(command, CancellationToken.None),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_PassesCancellationTokenToAuthService()
    {
        // Arrange
        var command = new LogoutCommand("refresh-token");

        using var cts = new CancellationTokenSource();
        var cancellationToken = cts.Token;

        _authServiceMock
            .Setup(x => x.LogoutAsync(command, cancellationToken))
            .Returns(Task.CompletedTask);

        // Act
        await _sut.Handle(command, cancellationToken);

        // Assert
        _authServiceMock.Verify(
            x => x.LogoutAsync(command, cancellationToken),
            Times.Once
        );
    }

    [Fact]
    public async Task Handle_WhenServiceThrowsException_PropagatesException()
    {
        // Arrange
        var command = new LogoutCommand("refresh-token");

        _authServiceMock
            .Setup(x => x.LogoutAsync(
                command,
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database error"));

        // Act & Assert
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.Handle(command, CancellationToken.None)
        );

        Assert.Equal("Database error", exception.Message);
    }
}
