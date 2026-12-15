using Microsoft.Extensions.Caching.Memory;

namespace PermissionManagerWebAPI.WebApi.Security;

/// <summary>
/// 登出后的 token 黑名单。按 jti 记录，命中直接返回 HTTP 401（body 按契约外壳）。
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
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsync(
                    "{\"code\":401,\"message\":\"登录已过期，请重新登录\",\"data\":null}");
                return;
            }
        }

        await _next(context);
    }
}