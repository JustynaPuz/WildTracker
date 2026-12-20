using WildTracker.Application.Exceptions;
using WildTracker.Application.Interfaces;
using WildTracker.Application.Mappers;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Repositories;

namespace WildTracker.Application.Services;

public class AuthService : IAuthService
{
    // valid bcrypt hash of a throw-away value; verifying against it makes an unknown e-mail cost as much as a wrong password
    private const string TimingEqualizerHash = "$2b$11$eVoELIk1olbqzXaz.kDCwucRa.Z7.2e1kj3UyN9leXa1bSqEt5jPm";

    private readonly IAppUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;

    public AuthService(
        IAppUserRepository userRepository,
        IPasswordHasher passwordHasher,
        ITokenService tokenService)
    {
        _userRepository  = userRepository;
        _passwordHasher  = passwordHasher;
        _tokenService    = tokenService;
    }

    public async Task<AuthResponseDto> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByEmailAsync(request.Email, cancellationToken);

        if (user is null)
        {
            _passwordHasher.Verify(request.Password, TimingEqualizerHash);
            throw new UnauthorizedException("Invalid credentials.");
        }

        // the password is checked first, so the account state is revealed only to someone who knows it
        if (!_passwordHasher.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedException("Invalid credentials.");

        if (!user.IsActive)
            throw new UnauthorizedException("Account is deactivated.");

        return ToResponse(user);
    }

    public async Task<AuthResponseDto> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await _userRepository.GetByEmailAsync(request.Email, cancellationToken);
        if (existing is not null)
            throw new ConflictException($"A user with email '{request.Email}' already exists.");

        var passwordHash = _passwordHasher.Hash(request.Password);
        var user         = new AppUser(request.FirstName, request.LastName, request.Email, passwordHash);

        await _userRepository.AddAsync(user, cancellationToken);

        return ToResponse(user);
    }

    private AuthResponseDto ToResponse(AppUser user)
    {
        var (token, expiresAt) = _tokenService.GenerateToken(user);

        return new AuthResponseDto
        {
            Token     = token,
            ExpiresAt = expiresAt,
            User      = UserMapper.ToDto(user),
        };
    }
}
