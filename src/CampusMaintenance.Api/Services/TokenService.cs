using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CampusMaintenance.Domain.Entities;
using Microsoft.IdentityModel.Tokens;

namespace CampusMaintenance.Api.Services;

public sealed class JwtRuntimeOptions
{
    public string SecretKey { get; }
    public string Issuer { get; }
    public string Audience { get; }
    public int ExpiryHours { get; }

    public JwtRuntimeOptions(IConfiguration configuration, IHostEnvironment environment)
    {
        var secret = configuration["Jwt:SecretKey"];
        if (string.IsNullOrWhiteSpace(secret) || Encoding.UTF8.GetByteCount(secret) < 32)
        {
            if (!environment.IsDevelopment())
                throw new InvalidOperationException("Set Jwt__SecretKey to at least 32 bytes in non-development environments.");

            secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        }

        SecretKey = secret;
        Issuer = configuration["Jwt:Issuer"] ?? "CampusMaintenanceApi";
        Audience = configuration["Jwt:Audience"] ?? "CampusMaintenanceClients";
        ExpiryHours = int.TryParse(configuration["Jwt:ExpiryHours"], out var hours) ? hours : 24;
    }

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SecretKey));
}

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) GenerateToken(User user, bool bypassPasswordChange = false);
}

public sealed class TokenService(JwtRuntimeOptions jwtOptions) : ITokenService
{
    public (string Token, DateTime ExpiresAt) GenerateToken(User user, bool bypassPasswordChange = false)
    {
        ArgumentNullException.ThrowIfNull(user);

        var creds = new SigningCredentials(jwtOptions.CreateSigningKey(), SecurityAlgorithms.HmacSha256);
        var expiresAt = DateTime.UtcNow.AddHours(jwtOptions.ExpiryHours);
        var mustChangePassword = !bypassPasswordChange && user.MustChangePassword;

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("account_code", user.AccountCode),
            new("role", user.Role.ToString()),
            new("security_stamp", user.SecurityStamp),
            new("must_change_password", mustChangePassword ? "true" : "false"),
            new("auth_method", bypassPasswordChange ? "microsoft" : "password")
        };

        if (user.MaintenanceTeamId.HasValue)
        {
            claims.Add(new Claim("team_id", user.MaintenanceTeamId.Value.ToString()));
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = expiresAt,
            Issuer = jwtOptions.Issuer,
            Audience = jwtOptions.Audience,
            SigningCredentials = creds
        };

        var handler = new JwtSecurityTokenHandler();
        return (handler.WriteToken(handler.CreateToken(descriptor)), expiresAt);
    }
}
