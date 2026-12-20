using System.Net;
using NUnit.Framework;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Auth;
using WildTracker.Integration.Tests.API.Builders;

namespace WildTracker.Integration.Tests.API.Tests.Users;

/// <summary>
/// /api/users is Admin-only. Every test that changes a user works on a freshly registered one
/// (Given.UserAsync) — never on the seeded accounts other tests log in with.
/// </summary>
[TestFixture]
public class UsersTests : ApiTestBase
{
    private static UpdateUserRoleRequest RoleOf(UserRole role) => new() { Role = role };

    // ── RBAC: whole controller is [Authorize(Roles = "Admin")] ───────────────

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Rbac_get_all(UserRole? role, HttpStatusCode expected)
    {
        var client = await As(role);

        ApiAssert.Status(await client.Users.GetAllAsync(), expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Rbac_get(UserRole? role, HttpStatusCode expected)
    {
        var (_, target) = await Given.UserAsync();
        var client = await As(role);

        ApiAssert.Status(await client.Users.GetAsync(target.User.Id), expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Rbac_change_role(UserRole? role, HttpStatusCode expected)
    {
        var (_, target) = await Given.UserAsync();
        var client = await As(role);
        var admin  = await As(UserRole.Admin);

        ApiAssert.Status(await client.Users.ChangeRoleAsync(target.User.Id, RoleOf(UserRole.Ranger)), expected);

        Assert.That((await admin.Users.GetAsync(target.User.Id)).Body.Role,
            Is.EqualTo(ApiAssert.IsSuccess(expected) ? UserRole.Ranger : UserRole.Viewer));
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Rbac_deactivate(UserRole? role, HttpStatusCode expected)
    {
        var (_, target) = await Given.UserAsync();
        var client = await As(role);
        var admin  = await As(UserRole.Admin);

        ApiAssert.Status(await client.Users.DeactivateAsync(target.User.Id), expected);

        Assert.That((await admin.Users.GetAsync(target.User.Id)).Body.IsActive, Is.EqualTo(!ApiAssert.IsSuccess(expected)));
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Rbac_activate(UserRole? role, HttpStatusCode expected)
    {
        var (_, target) = await Given.UserAsync();
        var admin  = await As(UserRole.Admin);
        // activating an active account changes nothing, so start from a deactivated one
        ApiAssert.Status(await admin.Users.DeactivateAsync(target.User.Id), HttpStatusCode.OK);
        var client = await As(role);

        ApiAssert.Status(await client.Users.ActivateAsync(target.User.Id), expected);

        Assert.That((await admin.Users.GetAsync(target.User.Id)).Body.IsActive, Is.EqualTo(ApiAssert.IsSuccess(expected)));
    }

    [Test]
    public async Task Forbidden_role_change_leaves_role_unchanged()
    {
        var (_, target) = await Given.UserAsync();
        var ranger = await As(UserRole.Ranger);
        var admin  = await As(UserRole.Admin);

        await ranger.Users.ChangeRoleAsync(target.User.Id, RoleOf(UserRole.Admin));

        Assert.That((await admin.Users.GetAsync(target.User.Id)).Body.Role, Is.EqualTo(UserRole.Viewer));
    }

    // ── Read ─────────────────────────────────────────────────────────────────

    [Test]
    public async Task GetAll_lists_seeded_and_newly_registered_users()
    {
        var (credentials, _) = await Given.UserAsync();
        var admin = await As(UserRole.Admin);

        var emails = (await admin.Users.GetAllAsync()).Body.Items.Select(u => u.Email).ToList();

        Assert.That(emails, Does.Contain(credentials.Email)
            .And.Contain(TestUsers.For(UserRole.Admin).Email)
            .And.Contain(TestUsers.For(UserRole.Ranger).Email));
    }

    [Test]
    public async Task Get_returns_profile_without_password_data()
    {
        var (credentials, session) = await Given.UserAsync();
        var admin = await As(UserRole.Admin);

        var response = await admin.Users.GetAsync(session.User.Id);

        ApiAssert.Status(response, HttpStatusCode.OK);
        Assert.Multiple(() =>
        {
            Assert.That(response.Body.Email, Is.EqualTo(credentials.Email));
            Assert.That(response.Body.FirstName, Is.EqualTo(credentials.FirstName));
            Assert.That(response.Body.LastName, Is.EqualTo(credentials.LastName));
            Assert.That(response.Body.Role, Is.EqualTo(UserRole.Viewer));
            Assert.That(response.Body.IsActive, Is.True);
            Assert.That(response.RawBody, Does.Not.Contain("password").IgnoreCase);
        });
    }

    [Test]
    public async Task GetAll_does_not_expose_password_data()
    {
        var admin = await As(UserRole.Admin);

        var response = await admin.Users.GetAllAsync();

        Assert.That(response.RawBody, Does.Not.Contain("password").IgnoreCase);
    }

    [Test]
    public async Task Get_unknown_user_returns_404()
    {
        var admin = await As(UserRole.Admin);

        ApiAssert.Problem(await admin.Users.GetAsync(Guid.NewGuid()), HttpStatusCode.NotFound);
    }

    // ── Change role ──────────────────────────────────────────────────────────

    [TestCase(UserRole.Ranger)]
    [TestCase(UserRole.Admin)]
    [TestCase(UserRole.Viewer)]
    public async Task Change_role_is_persisted(UserRole newRole)
    {
        var (_, target) = await Given.UserAsync();
        var admin = await As(UserRole.Admin);

        var response = await admin.Users.ChangeRoleAsync(target.User.Id, RoleOf(newRole));

        ApiAssert.Status(response, HttpStatusCode.OK);
        Assert.That(response.Body.Role, Is.EqualTo(newRole));
        Assert.That((await admin.Users.GetAsync(target.User.Id)).Body.Role, Is.EqualTo(newRole));
    }

    [Test]
    public async Task Promoted_user_gets_new_permissions_after_logging_in_again()
    {
        var (credentials, before) = await Given.UserAsync();
        var admin = await As(UserRole.Admin);
        var newAnimal = new CreateAnimalRequestBuilder();

        ApiAssert.Status(await WithToken(before.Token).Animals.CreateAsync(newAnimal.Build()), HttpStatusCode.Forbidden);

        await admin.Users.ChangeRoleAsync(before.User.Id, RoleOf(UserRole.Ranger));
        var after = (await Anonymous.Auth.LoginAsync(new LoginRequest
        {
            Email    = credentials.Email,
            Password = credentials.Password,
        })).Body;

        Assert.That(after.User.Role, Is.EqualTo(UserRole.Ranger));
        ApiAssert.Status(await WithToken(after.Token).Animals.CreateAsync(new CreateAnimalRequestBuilder().Build()), HttpStatusCode.Created);
    }

    [Test]
    public async Task Change_role_to_undefined_numeric_value_returns_validation_error()
    {
        var (_, target) = await Given.UserAsync();
        var admin = await As(UserRole.Admin);

        // 2 sits between Viewer (1) and Ranger (3) but is not a defined role
        var response = await admin.Users.ChangeRoleRawAsync(target.User.Id, new { role = 2 });

        ApiAssert.ValidationError(response, "Role");
    }

    [Test]
    public async Task Change_role_to_unknown_name_returns_400()
    {
        var (_, target) = await Given.UserAsync();
        var admin = await As(UserRole.Admin);

        var response = await admin.Users.ChangeRoleRawAsync(target.User.Id, new { role = "SuperAdmin" });

        ApiAssert.Problem(response, HttpStatusCode.BadRequest);
        Assert.That((await admin.Users.GetAsync(target.User.Id)).Body.Role, Is.EqualTo(UserRole.Viewer));
    }

    [Test]
    public async Task Change_role_of_unknown_user_returns_404()
    {
        var admin = await As(UserRole.Admin);

        ApiAssert.Problem(await admin.Users.ChangeRoleAsync(Guid.NewGuid(), RoleOf(UserRole.Ranger)), HttpStatusCode.NotFound);
    }

    // ── Activate / deactivate ────────────────────────────────────────────────

    [Test]
    public async Task Deactivate_marks_user_inactive()
    {
        var (_, target) = await Given.UserAsync();
        var admin = await As(UserRole.Admin);

        var response = await admin.Users.DeactivateAsync(target.User.Id);

        ApiAssert.Status(response, HttpStatusCode.OK);
        Assert.That(response.Body.IsActive, Is.False);
        Assert.That((await admin.Users.GetAsync(target.User.Id)).Body.IsActive, Is.False);
    }

    [Test]
    public async Task Reactivated_user_can_log_in_again()
    {
        var (credentials, target) = await Given.UserAsync();
        var admin = await As(UserRole.Admin);
        var login = new LoginRequest { Email = credentials.Email, Password = credentials.Password };
        await admin.Users.DeactivateAsync(target.User.Id);
        ApiAssert.Problem(await Anonymous.Auth.LoginAsync(login), HttpStatusCode.Unauthorized);

        var response = await admin.Users.ActivateAsync(target.User.Id);

        ApiAssert.Status(response, HttpStatusCode.OK);
        Assert.That(response.Body.IsActive, Is.True);
        ApiAssert.Status(await Anonymous.Auth.LoginAsync(login), HttpStatusCode.OK);
    }

    [Test]
    public async Task Deactivate_and_activate_are_idempotent()
    {
        var (_, target) = await Given.UserAsync();
        var admin = await As(UserRole.Admin);

        var activateActive = await admin.Users.ActivateAsync(target.User.Id);
        await admin.Users.DeactivateAsync(target.User.Id);
        var deactivateInactive = await admin.Users.DeactivateAsync(target.User.Id);

        Assert.Multiple(() =>
        {
            ApiAssert.Status(activateActive, HttpStatusCode.OK);
            Assert.That(activateActive.Body.IsActive, Is.True);
            ApiAssert.Status(deactivateInactive, HttpStatusCode.OK);
            Assert.That(deactivateInactive.Body.IsActive, Is.False);
        });
    }

    [Test]
    public async Task Activate_unknown_user_returns_404()
    {
        var admin = await As(UserRole.Admin);

        ApiAssert.Problem(await admin.Users.ActivateAsync(Guid.NewGuid()), HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Deactivate_unknown_user_returns_404()
    {
        var admin = await As(UserRole.Admin);

        ApiAssert.Problem(await admin.Users.DeactivateAsync(Guid.NewGuid()), HttpStatusCode.NotFound);
    }

    // ── Tokens issued before an account change ───────────────────────────────

    [Test]
    public async Task Token_of_deactivated_user_stops_working()
    {
        var (_, target) = await Given.UserAsync();
        var admin = await As(UserRole.Admin);
        ApiAssert.Status(await WithToken(target.Token).Animals.GetAllAsync(), HttpStatusCode.OK);

        await admin.Users.DeactivateAsync(target.User.Id);

        ApiAssert.Status(await WithToken(target.Token).Animals.GetAllAsync(), HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Token_issued_before_role_change_stops_working()
    {
        var (_, target) = await Given.UserAsync();
        var admin = await As(UserRole.Admin);

        await admin.Users.ChangeRoleAsync(target.User.Id, RoleOf(UserRole.Ranger));

        ApiAssert.Status(await WithToken(target.Token).Animals.GetAllAsync(), HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Admin_cannot_deactivate_or_demote_own_account()
    {
        var self = await SessionOf(UserRole.Admin);
        var admin = await As(UserRole.Admin);

        var deactivate = await admin.Users.DeactivateAsync(self.User.Id);
        var demote = await admin.Users.ChangeRoleAsync(self.User.Id, RoleOf(UserRole.Viewer));

        Assert.Multiple(() =>
        {
            ApiAssert.Problem(deactivate, HttpStatusCode.Conflict);
            ApiAssert.Problem(demote, HttpStatusCode.Conflict);
        });
    }

    // ── HATEOAS ──────────────────────────────────────────────────────────────

    [Test]
    public async Task Links_offer_only_the_activation_change_that_makes_sense()
    {
        var (_, target) = await Given.UserAsync();
        var admin = await As(UserRole.Admin);

        var active   = (await admin.Users.GetAsync(target.User.Id)).Body;
        var inactive = (await admin.Users.DeactivateAsync(target.User.Id)).Body;

        ApiAssert.HasExactlyLinks(active.Links,   "self", "change-role", "reports", "deactivate");
        ApiAssert.HasExactlyLinks(inactive.Links, "self", "change-role", "reports", "activate");
    }
}
