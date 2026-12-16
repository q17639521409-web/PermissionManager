using CoreFrameWebAPI.AspNetCore;

namespace PermissionManagerWebAPI.WebApi.Security;

public interface ITokenService
{
    /// <summary>签发 JWT，有效期取 Audience:Expiration（分钟，缺省 120）。</summary>
    string Issue(long userId, string username, IEnumerable<string> roleCodes);
}

/// <summary>
/// 签发逻辑已下沉 CoreFrame <see cref="JwtHelper.IssueToken(JwtIssueOptions)"/>；
/// 本类仅保留业务侧接口与 claim 约定，AuthController/黑名单中间件/DI 注册均不变。
/// claim：jti=唯一标识（登出黑名单）、uid、unique_name、role=角色 code。
/// </summary>
public class TokenService : ITokenService
{
    public string Issue(long userId, string username, IEnumerable<string> roleCodes)
        => JwtHelper.IssueToken(new JwtIssueOptions
        {
            Uid = userId.ToString(),
            UserName = username,
            Roles = roleCodes
            // Lifetime 不传：框架按 Audience:Expiration（分钟）解析，缺省 120
        });
}
