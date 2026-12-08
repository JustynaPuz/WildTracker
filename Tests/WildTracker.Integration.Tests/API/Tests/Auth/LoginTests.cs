using System.Net;
using NUnit.Framework;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Auth;
using WildTracker.Integration.Tests.API.Builders;

namespace WildTracker.Integration.Tests.API.Tests.Auth;

[TestFixture]
public class LoginTests : ApiTestBase
{
    [TestCase(UserRole.Viewer)]
    [TestCase(UserRole.Ranger)]
    [TestCase(UserRole.Admin)]
    public async Task Login_with_valid_credentials_returns_token_and_user(UserRole role)
    {
        var credentials = TestUsers.For(role);

        var response = await Anonymous.Auth.LoginAsync(credentials);

        ApiAssert.Status(response, HttpStatusCode.OK);
        Assert.Multiple(() =>
        {
            Assert.That(response.Body.Token, Is.Not.Empty);
            Assert.That(response.Body.ExpiresAt, Is.GreaterThan(DateTime.UtcNow));
            Assert.That(response.Body.User.Email, Is.EqualTo(credentials.Email));
            Assert.That(response.Body.User.Role, Is.EqualTo(role));
        });
    }

    [Test]
    public async Task Login_with_wrong_password_returns_401()
    {
        var request = new LoginRequest { Email = TestUsers.For(UserRole.Ranger).Email, Password = "WrongPassword1!" };

        var response = await Anonymous.Auth.LoginAsync(request);

        ApiAssert.Problem(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Login_with_unknown_email_returns_same_401_as_wrong_password()
    {
        var unknown = await Anonymous.Auth.LoginAsync(new LoginRequest { Email = Unique.Email(), Password = "Whatever123!" });
        var wrongPw = await Anonymous.Auth.LoginAsync(new LoginRequest { Email = TestUsers.For(UserRole.Ranger).Email, Password = "Whatever123!" });

        ApiAssert.Problem(unknown, HttpStatusCode.Unauthorized);
        // no user enumeration: both failures look identical to the caller
        Assert.That(unknown.Problem.Detail, Is.EqualTo(wrongPw.Problem.Detail));
    }

    [TestCase("not-an-email", "Password123!", "Email")]
    [TestCase("",             "Password123!", "Email")]
    [TestCase("a@b.pl",       "",             "Password")]
    public async Task Login_with_invalid_payload_returns_validation_error(string email, string password, string field)
    {
        var response = await Anonymous.Auth.LoginAsync(new LoginRequest { Email = email, Password = password });

        ApiAssert.ValidationError(response, field);
    }

    [Test]
    public async Task Deactivated_user_cannot_log_in()
    {
        var registration = new RegisterRequestBuilder().Build();
        var user         = (await Anonymous.Auth.RegisterAsync(registration)).Body.User;
        var admin        = await As(UserRole.Admin);
        ApiAssert.Status(await admin.Users.DeactivateAsync(user.Id), HttpStatusCode.OK);

        var response = await Anonymous.Auth.LoginAsync(new LoginRequest
        {
            Email    = registration.Email,
            Password = registration.Password,
        });

        ApiAssert.Problem(response, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Deactivated_user_with_wrong_password_gets_the_generic_401()
    {
        var registration = new RegisterRequestBuilder().Build();
        var user         = (await Anonymous.Auth.RegisterAsync(registration)).Body.User;
        var admin        = await As(UserRole.Admin);
        ApiAssert.Status(await admin.Users.DeactivateAsync(user.Id), HttpStatusCode.OK);

        var deactivated = await Anonymous.Auth.LoginAsync(new LoginRequest { Email = registration.Email, Password = "Whatever123!" });
        var wrongPw     = await Anonymous.Auth.LoginAsync(new LoginRequest { Email = TestUsers.For(UserRole.Ranger).Email, Password = "Whatever123!" });

        ApiAssert.Problem(deactivated, HttpStatusCode.Unauthorized);
        // without the right password the caller must not learn that the account exists but is deactivated
        Assert.That(deactivated.Problem.Detail, Is.EqualTo(wrongPw.Problem.Detail));
    }
}
