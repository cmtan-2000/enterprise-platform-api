
using System.Security.Cryptography;
using System.Text;
using EnterprisePlatform.Infrastructure.Security;
using Xunit;

namespace EnterprisePlatform.UnitTests.Security;

public sealed class RefreshTokenGeneratorTests
{
    private readonly RefreshTokenGenerator _sut = new();

    [Fact]
    public void GenerateToken_ReturnsNonEmptyToken()
    {
        // Act
        var token = _sut.GenerateToken();

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(token));
    }

    [Fact]
    public void GenerateToken_Generates64RandomBytes()
    {
        // Act
        var token = _sut.GenerateToken();

        var decodedBytes = Convert.FromBase64String(token);

        // Assert
        Assert.Equal(64, decodedBytes.Length);
    }

    [Fact]
    public void GenerateToken_GeneratesDifferentTokens()
    {
        // Act
        var firstToken = _sut.GenerateToken();
        var secondToken = _sut.GenerateToken();

        // Assert
        Assert.NotEqual(firstToken, secondToken);
    }

    [Fact]
    public void HashToken_ReturnsExpectedSha256Hash()
    {
        // Arrange
        const string token = "test-refresh-token";

        var expectedHash = Convert.ToBase64String(
            SHA256.HashData(Encoding.UTF8.GetBytes(token)));

        // Act
        var actualHash = _sut.HashToken(token);

        // Assert
        Assert.Equal(expectedHash, actualHash);
    }

    [Fact]
    public void HashToken_WithSameInput_ReturnsSameHash()
    {
        // Arrange
        const string token = "test-refresh-token";

        // Act
        var firstHash = _sut.HashToken(token);
        var secondHash = _sut.HashToken(token);

        // Assert
        Assert.Equal(firstHash, secondHash);
    }
}
