
using EnterprisePlatform.Infrastructure.Security;
using Xunit;

namespace EnterprisePlatform.UnitTests.Security;

public sealed class PasswordServiceTests
{
    private readonly PasswordService _sut = new();

    [Fact]
    public void HashPassword_ReturnsNonEmptyHash()
    {
        // Arrange
        const string password = "Password123!";

        // Act
        var hash = _sut.HashPassword(password);

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(hash));
    }

    [Fact]
    public void HashPassword_DoesNotStorePlainText()
    {
        // Arrange
        const string password = "Password123!";

        // Act
        var hash = _sut.HashPassword(password);

        // Assert
        Assert.NotEqual(password, hash);
    }

    [Fact]
    public void VerifyPassword_WithCorrectPassword_ReturnsTrue()
    {
        // Arrange
        const string password = "Password123!";

        var hash = _sut.HashPassword(password);

        // Act
        var result = _sut.VerifyPassword(password, hash);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void VerifyPassword_WithWrongPassword_ReturnsFalse()
    {
        // Arrange
        const string password = "Password123!";
        const string wrongPassword = "WrongPassword123!";

        var hash = _sut.HashPassword(password);

        // Act
        var result = _sut.VerifyPassword(wrongPassword, hash);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void HashPassword_WithSamePassword_GeneratesDifferentHashes()
    {
        // Arrange
        const string password = "Password123!";

        // Act
        var firstHash = _sut.HashPassword(password);
        var secondHash = _sut.HashPassword(password);

        // Assert
        Assert.NotEqual(firstHash, secondHash);

        // Both hashes must still validate the same password
        Assert.True(_sut.VerifyPassword(password, firstHash));
        Assert.True(_sut.VerifyPassword(password, secondHash));
    }
}
