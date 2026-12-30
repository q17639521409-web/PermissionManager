using CoreFrameWebAPI.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PermissionManagerWebAPI.Application.Common;
using PermissionManagerWebAPI.Application.Permissions;

namespace PermissionManagerWebAPI.WebApi.Controllers;

/// <summary>
/// 需要登录的控制器基类：统一提供当前用户 id。
/// </summary>
[ApiController]
public abstract class CurrentUserControllerBase : ControllerBase
{
    /// <summary>当前登录用户 id（JWT uid claim）。</summary>
    protected long CurrentUserId => long.Parse(User.FindFirst("uid")!.Value);
}

/// <summary>
/// 管理类控制器基类：类级要求登录，并提供按 perms 的显式接口鉴权。
/// 前端 v-hasPerm 只是体验层，后端每个写操作必须独立调用 <see cref="DenyIfNoPermAsync"/>。
/// </summary>
[Authorize]
public abstract class PermissionControllerBase : CurrentUserControllerBase
{
    private readonly IPermissionChecker _permissionChecker;

    protected PermissionControllerBase(IPermissionChecker permissionChecker)
    {
        _permissionChecker = permissionChecker;
    }

    /// <summary>当前用户无该权限时返回 resultCode=10001「没有操作权限」；放行返回 null。超管 *:*:* 全放行。</summary>
    protected async Task<ResultModel> DenyIfNoPermAsync(string perm)
    {
        var perms = await _permissionChecker.GetPermsAsync(CurrentUserId);
        return perms.Contains("*:*:*") || perms.Contains(perm)
            ? null
            : ResultHelper.Forbidden();
    }
}
