using DocGen.Core.DTOs;
using DocGen.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocGen.API.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService authService) : ControllerBase
{
    private const string CookieName = "docgen_token";

    // Naya user register karo
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.FullName) ||
            string.IsNullOrWhiteSpace(req.Email) ||
            string.IsNullOrWhiteSpace(req.Password))
            return BadRequest(new { error = "All fields are required." });

        if (req.Password.Length < 6)
            return BadRequest(new { error = "Password must be at least 6 characters." });

        try
        {
            var user = await authService.RegisterAsync(req);
            return Ok(new { message = "Registration successful. Please login.", user });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    // Login karo — JWT token HTTP-only cookie mein set hota hai
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        try
        {
            var (user, token) = await authService.LoginAsync(req);

            // HTTP-only cookie — JavaScript se accessible nahi — XSS safe
            Response.Cookies.Append(CookieName, token, new CookieOptions
            {
                HttpOnly = true,
                Secure   = false,          // Production mein true karo (HTTPS)
                SameSite = SameSiteMode.Strict,
                Expires  = DateTimeOffset.UtcNow.AddHours(24)
            });

            return Ok(new { user });
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new { error = ex.Message });
        }
    }

    // Current logged-in user ki info return karo
    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        var id       = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var email    = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;
        var fullName = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;

        return Ok(new AuthUserDto(Guid.Parse(id!), fullName!, email!));
    }

    // Logout — cookie clear karo
    [HttpPost("logout")]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(CookieName);
        return Ok(new { message = "Logged out successfully." });
    }
}
