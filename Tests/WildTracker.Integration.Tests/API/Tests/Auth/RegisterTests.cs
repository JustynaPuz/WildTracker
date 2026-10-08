using System.Net;
using NUnit.Framework;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Builders;

namespace WildTracker.Integration.Tests.API.Tests.Auth;

[TestFixture]
public class RegisterTests : ApiTestBase
{
    [Test]
    public async Task Register_creates_active_viewer_and_returns_token()
    {
        var request = new RegisterRequestBuilder().Build();

        var response = await Anonymous.Auth.RegisterAsync(request);

        ApiAssert.Status(response, HttpStatusCode.Created);
        Assert.Multiple(() =>
        {
            Assert.That(response.Body.Token, Is.Not.Empty);
            Assert.That(response.Body.User.Email, Is.EqualTo(request.Email));
            Assert.That(response.Body.User.Role, Is.EqualTo(UserRole.Viewer));
            Assert.That(response.Body.User.IsActive, Is.True);
        });
    }

    [Test]
    public async Task Token_from_registration_is_accepted_by_protected_endpoints()
    {
        var token = (await Anonymous.Auth.RegisterAsync(new RegisterRequestBuilder().Build())).Body.Token;

        var response = await WithToken(token).Animals.GetAllAsync();

        ApiAssert.Status(response, HttpStatusCode.OK);
    }

    [Test]
    public async Task Register_with_existing_email_returns_409()
    {
        var request = new RegisterRequestBuilder().Build();
        await Anonymous.Auth.RegisterAsync(request);

        var response = await Anonymous.Auth.RegisterAsync(new RegisterRequestBuilder().WithEmail(request.Email).Build());

        ApiAssert.Problem(response, HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Register_with_too_short_password_returns_validation_error()
    {
        var request = new RegisterRequestBuilder().WithPassword("Short1!").Build();

        var response = await Anonymous.Auth.RegisterAsync(request);

        ApiAssert.ValidationError(response, "Password");
    }
}
