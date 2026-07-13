using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;
using Ovrix.Api.Dtos;
using Ovrix.Api.Security;
using Ovrix.Api.Services;

namespace Ovrix.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly JwtService _jwt;
    private readonly AuditService _audit;
    public AuthController(AppDbContext db, JwtService jwt, AuditService audit) { _db = db; _jwt = jwt; _audit = audit; }

    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest req)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == req.Username && u.IsActive);
        if (user is null || !PasswordHasher.Verify(req.Password, user.PasswordHash))
        {
            _audit.Add(req.Username, "Auth.LoginFailed", nameof(AppUser), user?.Id, "Invalid credentials");
            await _db.SaveChangesAsync();
            return Unauthorized(new { message = "Invalid username or password." });
        }

        _audit.Add(user.Username, "Auth.Login", nameof(AppUser), user.Id, $"{user.Username} signed in", user.BranchId);
        await _db.SaveChangesAsync();
        return new LoginResponse(_jwt.Issue(user), user.Username, user.FullName, user.Role.ToString(), user.BranchId);
    }
}
