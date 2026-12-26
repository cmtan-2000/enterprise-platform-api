
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace EnterprisePlatform.UnitTests.Security;

public sealed class JwtTokenServiceTests
{
    private const string SecretKey =
        "ThisIsATestSecretKeyWithMoreThan32Bytes!";

    private const string Issuer = "EnterprisePlatform";
    private const string Audience = "EnterprisePlatform.Client";

    private readonly JwtTokenService _sut;
    private readonly User _user;

    public JwtTokenServiceTests()
    {
        var settings = Options.Create(new JwtSettings
        {
            SecretKey = SecretKey,
            Issuer = Issuer,
            Audience = Audience,
            AccessTokenExpirationMinutes = 15
        });

        _sut = new JwtTokenService(settings);

        _user = new User
        {
            Id = Guid.NewGuid(),
            Email = "test@example.com",
            PasswordHash = "hashed-password",
            Role = "Admin",
            IsActive = true
        };
    }

    [Fact]
    public void GenerateAccessToken_ReturnsValidJwt()
    {
        // Act
        var token = _sut.GenerateAccessToken(_user);

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(token));

        var handler = new JwtSecurityTokenHandler();

        Assert.True(handler.CanReadToken(token));

        var jwt = handler.ReadJwtToken(token);

        Assert.Equal(JwtConstants.HeaderType, jwt.Header.Typ);
        Assert.Equal(SecurityAlgorithms.HmacSha256, jwt.Header.Alg);
    }

    [Fact]
    public void GenerateAccessToken_ContainsCorrectClaims()
    {
        // Act
        var token = _sut.GenerateAccessToken(_user);

        var jwt = new JwtSecurityTokenHandler()
            .ReadJwtToken(token);

        // Assert
        Assert.Equal(
            _user.Id.ToString(),
            jwt.Claims.First(x => x.Type == JwtRegisteredClaimNames.Sub).Value);

        Assert.Contains(
            jwt.Claims,
            x => x.Type == JwtRegisteredClaimNames.Email &&
                 x.Value == _user.Email);

        Assert.Contains(
            jwt.Claims,
            x => x.Type == ClaimTypes.NameIdentifier &&
                 x.Value == _user.Id.ToString());

        Assert.Contains(
            jwt.Claims,
            x => x.Type == ClaimTypes.Email &&
                 x.Value == _user.Email);

        Assert.Contains(
            jwt.Claims,
            x => x.Type == ClaimTypes.Role &&
                 x.Value == _user.Role);

        var jti = jwt.Claims.First(
            x => x.Type == JwtRegisteredClaimNames.Jti).Value;

        Assert.False(string.IsNullOrWhiteSpace(jti));
        Assert.True(Guid.TryParse(jti, out _));
    }

    [Fact]
    public void GenerateAccessToken_ContainsCorrectIssuerAndAudience()
    {
        // Act
        var token = _sut.GenerateAccessToken(_user);

        var jwt = new JwtSecurityTokenHandler()
            .ReadJwtToken(token);

        // Assert
        Assert.Equal(Issuer, jwt.Issuer);
        Assert.Contains(Audience, jwt.Audiences);
    }

    [Fact]
    public void GenerateAccessToken_HasCorrectExpiration()
    {
        // Arrange
        var beforeGeneration = DateTime.UtcNow;

        // Act
        var token = _sut.GenerateAccessToken(_user);

        var afterGeneration = DateTime.UtcNow;

        var jwt = new JwtSecurityTokenHandler()
            .ReadJwtToken(token);

        // Assert
        var expectedMinimum = beforeGeneration.AddMinutes(15);
        var expectedMaximum = afterGeneration.AddMinutes(15);

        Assert.InRange(
            jwt.ValidTo,
            expectedMinimum.AddSeconds(-1),
            expectedMaximum.AddSeconds(1));
    }

    [Fact]
    public void GenerateAccessToken_HasValidSignature()
    {
        // Arrange
        var token = _sut.GenerateAccessToken(_user);

        var handler = new JwtSecurityTokenHandler();

        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = Issuer,

            ValidateAudience = true,
            ValidAudience = Audience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(SecretKey)),

            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };

        // Act
        var principal = handler.ValidateToken(
            token,
            validationParameters,
            out var validatedToken);

        // Assert
        Assert.NotNull(principal);
        Assert.NotNull(validatedToken);

        Assert.Equal(
            _user.Id.ToString(),
            principal.FindFirst(ClaimTypes.NameIdentifier)?.Value);

        Assert.IsType<JwtSecurityToken>(validatedToken);

        var jwt = (JwtSecurityToken)validatedToken;

        Assert.Equal(
            SecurityAlgorithms.HmacSha256,
            jwt.Header.Alg);
    }

    [Fact]
    public void GenerateAccessToken_GeneratesDifferentTokens()
    {
        // Act
        var firstToken = _sut.GenerateAccessToken(_user);
        var secondToken = _sut.GenerateAccessToken(_user);

        var handler = new JwtSecurityTokenHandler();

        var firstJwt = handler.ReadJwtToken(firstToken);
        var secondJwt = handler.ReadJwtToken(secondToken);

        // Assert
        Assert.NotEqual(firstToken, secondToken);

        var firstJti = firstJwt.Claims.First(
            x => x.Type == JwtRegisteredClaimNames.Jti).Value;

        var secondJti = secondJwt.Claims.First(
            x => x.Type == JwtRegisteredClaimNames.Jti).Value;

        Assert.NotEqual(firstJti, secondJti);
    }
}
