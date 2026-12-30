using CoreFrameWebAPI.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using PermissionManagerWebAPI.Application.Auth;
using PermissionManagerWebAPI.Application.Common;
using PermissionManagerWebAPI.WebApi.Security;

namespace PermissionManagerWebAPI.WebApi.Controllers;

/// <summary>
/// 认证接口。路由固定为 api/auth/*，与 VueUI 契约一致（不复用 BasicController 的模板）。
/// login 允许匿名，其余 action 各自标注 [Authorize]，因此不继承 PermissionControllerBase。
/// </summary>
[Route("api/auth")]
public class AuthController : CurrentUserControllerBase
{
    private readonly IAuthAppService _auth;
    private readonly ITokenService _token;
    private readonly IMemoryCache _cache;

    public AuthController(IAuthAppService auth, ITokenService token, IMemoryCache cache)
    {
        _auth = auth;
        _token = token;
        _cache = cache;
    }

    /// <summary>登录：成功 resultCode=100000 且 data.token 有值；账号/密码错误返回 resultCode=10001。</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<ResultModel<LoginResult>>> Login([FromBody] LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request?.Username) || string.IsNullOrWhiteSpace(request?.Password))
        {
            return Ok(ResultHelper.Fail<LoginResult>("用户名和密码不能为空"));
        }

        var loginUser = await _auth.ValidateLoginAsync(request.Username.Trim(), request.Password);
        if (loginUser == null)
        {
            return Ok(ResultHelper.Fail<LoginResult>("用户名或密码错误"));
        }

        var token = _token.Issue(loginUser.User.Id, loginUser.User.Username, loginUser.RoleCodes);
        return Ok(ResultHelper.Ok(new LoginResult { Token = token }, "登录成功"));
    }

    /// <summary>当前用户信息（不含 perms）。用户不存在时按未登录处理：HTTP 401 + resultCode=401。</summary>
    [HttpGet("userinfo")]
    [Authorize]
    public async Task<ActionResult<ResultModel<UserInfoDto>>> UserInfo()
    {
        var info = await _auth.GetUserInfoAsync(CurrentUserId);
        if (info == null)
        {
            return Unauthorized(ResultHelper.Unauthorized());
        }

        return Ok(ResultHelper.Ok(info));
    }

    /// <summary>当前用户按角色过滤后的菜单树，前端据此生成侧边栏、动态路由与按钮权限。</summary>
    [HttpGet("menus")]
    [Authorize]
    public async Task<ActionResult<ResultModel<List<MenuDto>>>> Menus()
    {
        var menus = await _auth.GetMenusAsync(CurrentUserId);
        return Ok(ResultHelper.Ok(menus));
    }

    /// <summary>登出：把当前 jti 加入黑名单，剩余有效期内该 token 一律 401。</summary>
    [HttpPost("logout")]
    [Authorize]
    public ActionResult<ResultModel> Logout()
    {
        var jti = User.FindFirst("jti")?.Value;
        var exp = User.FindFirst("exp")?.Value;

        if (!string.IsNullOrEmpty(jti) && long.TryParse(exp, out var expSeconds))
        {
            var remaining = DateTimeOffset.FromUnixTimeSeconds(expSeconds) - DateTimeOffset.UtcNow;
            _cache.Set(TokenBlacklistMiddleware.KeyPrefix + jti, true,
                remaining > TimeSpan.Zero ? remaining : TimeSpan.FromSeconds(1));
        }

        return Ok(ResultHelper.Ok(null, "退出成功"));
    }
}
