using DocGen.Core.DTOs;
using DocGen.Core.Entities;

namespace DocGen.Core.Interfaces;

public interface IAuthService
{
    Task<AuthUserDto> RegisterAsync(RegisterRequest request);
    Task<(AuthUserDto user, string token)> LoginAsync(LoginRequest request);
}

public interface IJwtService
{
    string GenerateToken(AppUser user);
}
