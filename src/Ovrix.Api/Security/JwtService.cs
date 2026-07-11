using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Ovrix.Api.Domain;

namespace Ovrix.Api.Security;

public class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "Ovrix";
    public string Audience { get; set; } = "Ovrix";
    public int ExpiryHours { get; set; } = 12;
}

public class JwtService
{
    private readonly JwtOptions _opt;
    public JwtService(JwtOptions opt) => _opt = opt;

    public string Issue(AppUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("fullName", user.FullName),
        };
        if (user.BranchId is not null)
            claims.Add(new Claim("branchId", user.BranchId.ToString()!));

        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_opt.Key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _opt.Issuer,
            audience: _opt.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(_opt.ExpiryHours),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
