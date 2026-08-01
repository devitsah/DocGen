namespace DocGen.Core.DTOs;

public record RegisterRequest(string FullName, string Email, string Password);
public record LoginRequest(string Email, string Password);
public record AuthUserDto(Guid Id, string FullName, string Email);
