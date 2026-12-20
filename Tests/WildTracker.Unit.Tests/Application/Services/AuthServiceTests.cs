using NUnit.Framework;
using NSubstitute;
using WildTracker.Application.Exceptions;
using WildTracker.Application.Interfaces;
using WildTracker.Application.Services;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Enums;
using WildTracker.Domain.Repositories;
using WildTracker.Unit.Tests.Builders;

namespace WildTracker.Unit.Tests.Application.Services;

[TestFixture]
public class AuthServiceTests
{
    private IAppUserRepository _userRepo = null!;
    private IPasswordHasher _passwordHasher = null!;
    private ITokenService _tokenService = null!;
    private AuthService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _userRepo       = Substitute.For<IAppUserRepository>();
        _passwordHasher = Substitute.For<IPasswordHasher>();
        _tokenService   = Substitute.For<ITokenService>();
        _service        = new AuthService(_userRepo, _passwordHasher, _tokenService);
    }

    [Test]
    public void LoginAsync_WhenUserNotFound_ThrowsUnauthorizedException()
    {
        _userRepo.GetByEmailAsync(Arg.Any<string>()).Returns((AppUser?)null);

        Assert.That(
            async () => await _service.LoginAsync(new LoginRequest { Email = "a@b.com", Password = "pass" }),
            Throws.TypeOf<UnauthorizedException>().With.Message.EqualTo("Invalid credentials."));
        _userRepo.Received(1).GetByEmailAsync("a@b.com");
        // the password is still hashed against a dummy value, so an unknown e-mail costs as much as a wrong password
        _passwordHasher.Received(1).Verify("pass", Arg.Any<string>());
        _tokenService.DidNotReceive().GenerateToken(Arg.Any<AppUser>());
    }

    [Test]
    public void LoginAsync_WhenUserIsDeactivated_ThrowsUnauthorizedException()
    {
        var user = new AppUserBuilder().Build();
        user.Deactivate();
        _userRepo.GetByEmailAsync(Arg.Any<string>()).Returns(user);
        _passwordHasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(true);

        Assert.That(
            async () => await _service.LoginAsync(new LoginRequest { Email = user.Email, Password = "pass" }),
            Throws.TypeOf<UnauthorizedException>().With.Message.EqualTo("Account is deactivated."));
        _tokenService.DidNotReceive().GenerateToken(Arg.Any<AppUser>());
    }

    [Test]
    public void LoginAsync_WhenUserIsDeactivatedAndPasswordIsWrong_DoesNotRevealAccountState()
    {
        var user = new AppUserBuilder().Build();
        user.Deactivate();
        _userRepo.GetByEmailAsync(Arg.Any<string>()).Returns(user);
        _passwordHasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(false);

        Assert.That(
            async () => await _service.LoginAsync(new LoginRequest { Email = user.Email, Password = "wrong" }),
            Throws.TypeOf<UnauthorizedException>().With.Message.EqualTo("Invalid credentials."));
    }

    [Test]
    public void LoginAsync_WhenPasswordIsInvalid_ThrowsUnauthorizedException()
    {
        var user = new AppUserBuilder().Build();
        _userRepo.GetByEmailAsync(Arg.Any<string>()).Returns(user);
        _passwordHasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(false);

        Assert.That(
            async () => await _service.LoginAsync(new LoginRequest { Email = user.Email, Password = "wrong" }),
            Throws.TypeOf<UnauthorizedException>());
        _tokenService.DidNotReceive().GenerateToken(Arg.Any<AppUser>());
    }

    [Test]
    public async Task LoginAsync_WhenCredentialsAreValid_ReturnsAuthResponseWithToken()
    {
        var user      = new AppUserBuilder().Build();
        var expiresAt = DateTime.UtcNow.AddHours(1);
        _userRepo.GetByEmailAsync(Arg.Any<string>()).Returns(user);
        _passwordHasher.Verify(Arg.Any<string>(), Arg.Any<string>()).Returns(true);
        _tokenService.GenerateToken(user).Returns(("test-token", expiresAt));

        var result = await _service.LoginAsync(new LoginRequest { Email = user.Email, Password = "correct" });

        // the password is checked against the stored hash of this very user
        _passwordHasher.Received(1).Verify("correct", user.PasswordHash);
        Assert.Multiple(() =>
        {
            Assert.That(result.Token,    Is.EqualTo("test-token"));
            Assert.That(result.ExpiresAt, Is.EqualTo(expiresAt));
            Assert.That(result.User.Id,  Is.EqualTo(user.Id));
        });
    }

    [Test]
    public void RegisterAsync_WhenEmailAlreadyExists_ThrowsConflictException()
    {
        _userRepo.GetByEmailAsync(Arg.Any<string>()).Returns(new AppUserBuilder().Build());

        Assert.That(
            async () => await _service.RegisterAsync(new RegisterRequest
            {
                FirstName = "Jane",
                LastName  = "Doe",
                Email     = "jane@example.com",
                Password  = "password123"
            }),
            Throws.TypeOf<ConflictException>());
        _passwordHasher.DidNotReceive().Hash(Arg.Any<string>());
        _userRepo.DidNotReceive().AddAsync(Arg.Any<AppUser>());
        _tokenService.DidNotReceive().GenerateToken(Arg.Any<AppUser>());
    }

    [Test]
    public async Task RegisterAsync_WithValidData_CreatesUserAndReturnsAuthResponse()
    {
        var expiresAt = DateTime.UtcNow.AddHours(1);
        _userRepo.GetByEmailAsync(Arg.Any<string>()).Returns((AppUser?)null);
        _passwordHasher.Hash(Arg.Any<string>()).Returns("hashed-password");
        _tokenService.GenerateToken(Arg.Any<AppUser>()).Returns(("test-token", expiresAt));

        var result = await _service.RegisterAsync(new RegisterRequest
        {
            FirstName = "Jane",
            LastName  = "Doe",
            Email     = "jane@example.com",
            Password  = "password123"
        });

        // what is stored matters, not just that something was: the hash, never the plain password
        await _userRepo.Received(1).AddAsync(Arg.Is<AppUser>(u =>
            u.PasswordHash == "hashed-password"
            && u.Email == "jane@example.com"
            && u.FirstName == "Jane"
            && u.LastName == "Doe"
            && u.Role == UserRole.Viewer
            && u.IsActive));
        _passwordHasher.Received(1).Hash("password123");
        Assert.Multiple(() =>
        {
            Assert.That(result.Token,          Is.EqualTo("test-token"));
            Assert.That(result.User.Email,     Is.EqualTo("jane@example.com"));
            Assert.That(result.User.FirstName, Is.EqualTo("Jane"));
        });
    }
}
