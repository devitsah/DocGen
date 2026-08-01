using DocGen.Core.DTOs;
using DocGen.Core.Entities;
using DocGen.Core.Interfaces;
using DocGen.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocGen.Infrastructure.Services;

// Register, Login handle karta hai — password hashing BCrypt se hoti hai
public class AuthService(AppDbContext db, IJwtService jwt) : IAuthService
{
    public async Task<AuthUserDto> RegisterAsync(RegisterRequest req)
    {
        // Email already exist karta hai to conflict error
        if (await db.Users.AnyAsync(u => u.Email == req.Email.ToLower()))
            throw new InvalidOperationException("Email already registered.");

        var user = new AppUser
        {
            Email        = req.Email.ToLower().Trim(),
            FullName     = req.FullName.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password)
        };

        db.Users.Add(user);
        await db.SaveChangesAsync();

        return new AuthUserDto(user.Id, user.FullName, user.Email);
    }

    public async Task<(AuthUserDto user, string token)> LoginAsync(LoginRequest req)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == req.Email.ToLower())
            ?? throw new UnauthorizedAccessException("Invalid email or password.");

        if (!BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
            throw new UnauthorizedAccessException("Invalid email or password.");

        var token = jwt.GenerateToken(user);
        return (new AuthUserDto(user.Id, user.FullName, user.Email), token);
    }
}
