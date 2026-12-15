using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CoreFrameWebAPI.Core;
using Microsoft.IdentityModel.Tokens;

namespace PermissionManagerWebAPI.WebApi.Security;

public interface ITokenService
{
    /// <summary>签发 JWT，有效期取 Audience:Expiration（分钟）。</summary>
    string Issue(long userId, string username, IEnumerable<string> roleCodes);
}

/// <summary>
/// 自建 JWT 签发。不使用框架 JwtHelper：其过期时间硬编码 3600 秒、claim 语义混乱。
/// claim 约定：jti=唯一标识（登出黑名单用）、uid=用户id、unique_name=用户名、role=角色code。
/// </summary>
public class TokenService : ITokenService
{
    public string Issue(long userId, string username, IEnumerable<string> roleCodes)
    {
        var issuer = AppSetting.App("Audience", "Issuer");
        var audience = AppSetting.App("Audience", "Audience");
        var secret = AppSetting.App("Audience", "Secret");
        var minutes = int.TryParse(AppSetting.App("Audience", "Expiration"), out var m) && m > 0 ? m : 120;

        var claims = new List<Claim>
        {
            new("jti", Guid.NewGuid().ToString("N")),
            new("uid", userId.ToString()),
            new("unique_name", username ?? "")
        };

        claims.AddRange((roleCodes ?? Enumerable.Empty<string>())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => new Claim("role", x)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret ?? ""));
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(minutes),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}