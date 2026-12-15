using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PermissionManagerWebAPI.Application.Common;
using PermissionManagerWebAPI.Application.Permissions;
using PermissionManagerWebAPI.Application.SystemManage;

namespace PermissionManagerWebAPI.WebApi.Controllers;

/// <summary>
/// 用户管理。路由固定 api/system/user，与 VueUI 契约一致。
/// GET list 仅需登录；写操作按 perms 独立鉴权，不信任前端。
/// </summary>
[ApiController]
[Route("api/system/user")]
[Authorize]
public class SystemUserController : ControllerBase
{
    private readonly IUserAppService _service;
    private readonly IPermissionChecker _permChecker;

    public SystemUserController(IUserAppService service, IPermissionChecker permChecker)
    {
        _service = service;
        _permChecker = permChecker;
    }

    private long CurrentUserId => long.Parse(User.FindFirst("uid")!.Value);

    /// <summary>当前用户无该权限时返回 403 结果，否则返回 null。</summary>
    private async Task<ApiResult> DenyIfNoPermAsync(string perm)
    {
        var perms = await _permChecker.GetPermsAsync(CurrentUserId);
        return perms.Contains("*:*:*") || perms.Contains(perm) ? null : ApiResult.Forbidden();
    }

    [HttpGet("list")]
    public async Task<IActionResult> List(
        [FromQuery] int page = 1, [FromQuery] int size = 10, [FromQuery] string keyword = null)
        => Ok(await _service.GetList(page, size, keyword));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] UserDto dto)
    {
        var denied = await DenyIfNoPermAsync("system:user:add");
        if (denied != null) return Ok(denied);

        return Ok(await _service.Create(dto));
    }

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] UserDto dto)
    {
        var denied = await DenyIfNoPermAsync("system:user:edit");
        if (denied != null) return Ok(denied);

        return Ok(await _service.Update(dto));
    }

    [HttpDelete]
    public async Task<IActionResult> Delete([FromQuery] long id)
    {
        var denied = await DenyIfNoPermAsync("system:user:delete");
        if (denied != null) return Ok(denied);

        return Ok(await _service.Delete(id));
    }
}