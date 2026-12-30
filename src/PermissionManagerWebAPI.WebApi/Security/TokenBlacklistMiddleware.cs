using Microsoft.Extensions.Caching.Memory;
using PermissionManagerWebAPI.Application.Common;

namespace PermissionManagerWebAPI.WebApi.Security;

/// <summary>
/// 登出后的 token 黑名单。按 jti 记录，命中直接返回 HTTP 401（body 为 ResultModel 外壳，resultCode=401）。
/// 必须注册在 UseAuthentication 之后、UseAuthorization 之前。
/// </summary>
public class TokenBlacklistMiddleware
{
    public const string KeyPrefix = "jwt:blacklist:";

    private readonly RequestDelegate _next;

    public TokenBlacklistMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IMemoryCache cache)
    {
        if (context.User?.Identity?.IsAuthenticated == true)
        {
            var jti = context.User.FindFirst("jti")?.Value;
            if (!string.IsNullOrEmpty(jti) && cache.TryGetValue(KeyPrefix + jti, out _))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(ResultHelper.Unauthorized());
                return;
            }
        }

        await _next(context);
    }
}