using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.Tokens;
using UavRoutePlanner.BLL.Models.Options;
using UavRoutePlanner.BLL.Services;
using UavRoutePlanner.DAL.Entities;

namespace UavRoutePlanner.Tests;

public class JwtServiceTests
{
    private const string Secret = "0123456789abcdef0123456789abcdef";

    private readonly FakeTimeProvider _time = new();

    private JwtService Create(int expiresMinutes = 60) => new(
        Options.Create(new AuthOptions { SecretKey = Secret, Issuer = "uav", ExpiresMinutes = expiresMinutes }),
        _time);

    private static JwtSecurityToken Read(string token) => new JwtSecurityTokenHandler().ReadJwtToken(token);

    [Fact]
    public void GenerateToken_ContainsUserIdClaim()
    {
        var token = Read(Create().GenerateToken(new UserEntity { Id = 42 }));

        Assert.Equal("42", token.Claims.Single(c => c.Type == "userId").Value);
    }

    [Fact]
    public void GenerateToken_ContainsIssuer()
    {
        var token = Read(Create().GenerateToken(new UserEntity { Id = 1 }));

        Assert.Equal("uav", token.Issuer);
    }

    [Fact]
    public void GenerateToken_ExpiresAfterConfiguredMinutes()
    {
        var token = Read(Create(30).GenerateToken(new UserEntity { Id = 1 }));

        Assert.Equal(_time.GetUtcNow().UtcDateTime.AddMinutes(30), token.ValidTo);
    }

    [Fact]
    public void GenerateToken_SignatureValidatesWithSameKey()
    {
        var jwt = Create().GenerateToken(new UserEntity { Id = 1 });

        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "uav",
            ValidateAudience = false,
            ValidateLifetime = false,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret))
        };

        new JwtSecurityTokenHandler().ValidateToken(jwt, parameters, out var validated);

        Assert.NotNull(validated);
    }

    [Fact]
    public void GenerateToken_WrongKeyFailsValidation()
    {
        var jwt = Create().GenerateToken(new UserEntity { Id = 1 });

        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = false,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("ffffffffffffffffffffffffffffffff"))
        };

        Assert.ThrowsAny<SecurityTokenException>(
            () => new JwtSecurityTokenHandler().ValidateToken(jwt, parameters, out _));
    }

    [Fact]
    public void GenerateToken_AfterExpiry_FailsLifetimeValidation()
    {
        var jwt = Create(10).GenerateToken(new UserEntity { Id = 1 });
        _time.Advance(TimeSpan.FromMinutes(30));

        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            LifetimeValidator = (_, expires, _, _) => expires > _time.GetUtcNow().UtcDateTime,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret))
        };

        Assert.ThrowsAny<SecurityTokenException>(
            () => new JwtSecurityTokenHandler().ValidateToken(jwt, parameters, out _));
    }

    [Fact]
    public void GenerateToken_DifferentUsers_ProduceDifferentTokens()
    {
        var service = Create();

        Assert.NotEqual(
            service.GenerateToken(new UserEntity { Id = 1 }),
            service.GenerateToken(new UserEntity { Id = 2 }));
    }
}
