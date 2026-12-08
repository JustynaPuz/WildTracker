using System.Net;
using NUnit.Framework;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;

namespace WildTracker.Integration.Tests.API.Tests.Auth;

/// <summary>
/// Hits a protected endpoint with forged tokens. The first test proves the forged token is valid,
/// so each negative case fails for the one reason it is meant to test.
/// </summary>
[TestFixture]
public class JwtValidationTests : ApiTestBase
{
    private const string OtherSecret = "a-completely-different-signing-secret-0123456789";

    [Test]
    public async Task Correctly_signed_token_is_accepted()
    {
        var viewer = await SessionOf(UserRole.Viewer);

        var response = await WithToken(Jwt().WithSubject(viewer.User.Id).Build()).Animals.GetAllAsync();

        ApiAssert.Status(response, HttpStatusCode.OK);
    }

    [Test]
    public async Task Request_without_token_returns_401()
    {
        var response = await Anonymous.Animals.GetAllAsync();

        ApiAssert.Status(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Expired_token_returns_401()
    {
        var response = await WithToken(Jwt().Expired().Build()).Animals.GetAllAsync();

        ApiAssert.Status(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Token_signed_with_other_key_returns_401()
    {
        var response = await WithToken(Jwt().SignedWith(OtherSecret).Build()).Animals.GetAllAsync();

        ApiAssert.Status(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Token_with_wrong_issuer_returns_401()
    {
        var response = await WithToken(Jwt().WithIssuer("SomeoneElse").Build()).Animals.GetAllAsync();

        ApiAssert.Status(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Token_with_wrong_audience_returns_401()
    {
        var response = await WithToken(Jwt().WithAudience("SomeoneElse").Build()).Animals.GetAllAsync();

        ApiAssert.Status(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Malformed_token_returns_401()
    {
        var response = await WithToken("not.a.jwt").Animals.GetAllAsync();

        ApiAssert.Status(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Valid_token_without_role_is_forbidden_on_role_protected_endpoint()
    {
        var viewer = await SessionOf(UserRole.Viewer);

        var response = await WithToken(Jwt().WithSubject(viewer.User.Id).WithRole(null).Build()).Users.GetAllAsync();

        ApiAssert.Status(response, HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Token_of_unknown_account_returns_401()
    {
        var response = await WithToken(Jwt().Build()).Animals.GetAllAsync();

        ApiAssert.Status(response, HttpStatusCode.Unauthorized);
    }
}
