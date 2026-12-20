using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NUnit.Framework;
using WildTracker.Infrastructure.Auth;
using WildTracker.Unit.Tests.Builders;

namespace WildTracker.Unit.Tests.Infrastructure.Auth;

[TestFixture]
public class JwtTokenServiceTests
{
    private JwtTokenService _service = null!;
    private JwtSettings _settings = null!;

    [SetUp]
    public void SetUp()
    {
        _settings = new JwtSettings
        {
            Secret        = "wildtracker-test-secret-key-32chars!!",
            Issuer        = "wildtracker-test",
            Audience      = "wildtracker-test",
            ExpiryMinutes = 60
        };
        _service = new JwtTokenService(Options.Create(_settings));
    }

    [Test]
    public void GenerateToken_ReturnsNonEmptyToken()
    {
        var user         = new AppUserBuilder().Build();
        var (token, _)   = _service.GenerateToken(user);

        Assert.That(token, Is.Not.Null.And.Not.Empty);
    }

    [Test]
    public void GenerateToken_ExpiresAtIsInFuture()
    {
        var user           = new AppUserBuilder().Build();
        var (_, expiresAt) = _service.GenerateToken(user);

        Assert.That(expiresAt, Is.GreaterThan(DateTime.UtcNow));
    }

    [Test]
    public void GenerateToken_ExpiresAtMatchesConfiguredExpiryMinutes()
    {
        var user           = new AppUserBuilder().Build();
        var before         = DateTime.UtcNow.AddMinutes(_settings.ExpiryMinutes - 1);
        var after          = DateTime.UtcNow.AddMinutes(_settings.ExpiryMinutes + 1);
        var (_, expiresAt) = _service.GenerateToken(user);

        Assert.That(expiresAt, Is.InRange(before, after));
    }

    [Test]
    public void GenerateToken_TokenContainsExpectedClaims()
    {
        var user         = new AppUserBuilder().Build();
        var (token, _)   = _service.GenerateToken(user);
        var jwt          = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.Multiple(() =>
        {
            Assert.That(jwt.Subject, Is.EqualTo(user.Id.ToString()));
            Assert.That(jwt.Claims.First(c => c.Type == JwtRegisteredClaimNames.Email).Value,
                Is.EqualTo(user.Email));
            Assert.That(jwt.Claims.First(c => c.Type == ClaimTypes.Role).Value,
                Is.EqualTo(user.Role.ToString()));
            Assert.That(jwt.Issuer,   Is.EqualTo(_settings.Issuer));
        });
    }

    private TokenValidationParameters ValidationWith(string secret) => new()
    {
        ValidIssuer      = _settings.Issuer,
        ValidAudience    = _settings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
        ClockSkew        = TimeSpan.Zero,
    };

    [Test]
    public void GenerateToken_IsAcceptedByTheValidatorWithTheSameSecret()
    {
        var (token, _) = _service.GenerateToken(new AppUserBuilder().Build());

        new JwtSecurityTokenHandler().ValidateToken(token, ValidationWith(_settings.Secret), out var validated);

        Assert.That(validated, Is.InstanceOf<JwtSecurityToken>());
    }

    [Test]
    public void GenerateToken_IsRejectedWithAnotherSecret()
    {
        var (token, _) = _service.GenerateToken(new AppUserBuilder().Build());

        Assert.That(
            () => new JwtSecurityTokenHandler().ValidateToken(token, ValidationWith("another-secret-key-of-32-chars!!!!!"), out _),
            Throws.InstanceOf<SecurityTokenException>());
    }

    [Test]
    public void GenerateToken_IsRejectedWhenThePayloadIsTampered()
    {
        var (token, _) = _service.GenerateToken(new AppUserBuilder().WithRole(WildTracker.Domain.Enums.UserRole.Viewer).Build());
        var parts      = token.Split('.');
        var payload    = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(parts[1])).Replace("Viewer", "Admin");
        var forged     = $"{parts[0]}.{Base64UrlEncoder.Encode(payload)}.{parts[2]}";

        Assert.That(
            () => new JwtSecurityTokenHandler().ValidateToken(forged, ValidationWith(_settings.Secret), out _),
            Throws.InstanceOf<SecurityTokenException>());
    }

    [Test]
    public void GenerateToken_ExpiryClaimMatchesReturnedExpiresAt()
    {
        var (token, expiresAt) = _service.GenerateToken(new AppUserBuilder().Build());
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.That(jwt.ValidTo, Is.EqualTo(expiresAt).Within(TimeSpan.FromSeconds(1)));
    }

    [Test]
    public void GenerateToken_CarriesNamesAudienceAndAUniqueId()
    {
        var user = new AppUserBuilder().Build();

        var first  = new JwtSecurityTokenHandler().ReadJwtToken(_service.GenerateToken(user).Token);
        var second = new JwtSecurityTokenHandler().ReadJwtToken(_service.GenerateToken(user).Token);

        Assert.Multiple(() =>
        {
            Assert.That(first.Claims.First(c => c.Type == JwtRegisteredClaimNames.GivenName).Value,  Is.EqualTo(user.FirstName));
            Assert.That(first.Claims.First(c => c.Type == JwtRegisteredClaimNames.FamilyName).Value, Is.EqualTo(user.LastName));
            Assert.That(first.Audiences, Is.EqualTo(new[] { _settings.Audience }));
            Assert.That(first.Id, Is.Not.EqualTo(second.Id), "every token needs its own jti");
        });
    }
}
