using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using WildTracker.Domain.Enums;
using WildTracker.Infrastructure.Auth;

namespace WildTracker.Integration.Tests.API.Builders;

/// <summary>
/// Forges JWTs with the same claims as JwtTokenService. Defaults produce a token the API accepts;
/// each With* method breaks exactly one thing, which is what the negative auth tests need.
/// </summary>
public sealed class TestJwtBuilder(JwtSettings settings)
{
    private string    _secret    = settings.Secret;
    private string    _issuer    = settings.Issuer;
    private string    _audience  = settings.Audience;
    private Guid      _subject   = Guid.NewGuid();
    private UserRole? _role      = UserRole.Viewer;
    private DateTime  _expiresAt = DateTime.UtcNow.AddMinutes(30);

    public TestJwtBuilder WithRole(UserRole? role)      { _role = role;          return this; }
    public TestJwtBuilder WithSubject(Guid userId)      { _subject = userId;     return this; }
    public TestJwtBuilder WithIssuer(string issuer)     { _issuer = issuer;      return this; }
    public TestJwtBuilder WithAudience(string audience) { _audience = audience;  return this; }
    public TestJwtBuilder SignedWith(string secret)     { _secret = secret;      return this; }
    public TestJwtBuilder ExpiringAt(DateTime utc)      { _expiresAt = utc;      return this; }

    // JwtBearer allows 5 minutes of clock skew, so "expired" has to be well in the past
    public TestJwtBuilder Expired() => ExpiringAt(DateTime.UtcNow.AddMinutes(-10));

    public string Build()
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, _subject.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        if (_role is not null)
            claims.Add(new Claim(ClaimTypes.Role, _role.Value.ToString()));

        var key   = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret));
        var token = new JwtSecurityToken(
            issuer:             _issuer,
            audience:           _audience,
            claims:             claims,
            notBefore:          _expiresAt.AddHours(-1),
            expires:            _expiresAt,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
