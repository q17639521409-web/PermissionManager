using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PermissionManagerWebAPI.Application.Common;
using PermissionManagerWebAPI.Application.Permissions;
using PermissionManagerWebAPI.Application.SystemManage;

namespace PermissionManagerWebAPI.WebApi.Controllers;

/// <summary>
/// 角色管理。路由固定 api/system/role；写操作按 perms 独立鉴权。
/// </summary>
[ApiController]
[Route("api/system/role")]
[Authorize]
public class SystemRoleController : ControllerBase
{
    private readonly IRoleAppService _service;
    private readonly IPermissionChecker _permChecker;

    public SystemRoleController(IRoleAppService service, IPermissionChecker permChecker)
    {
        _service = service;
        _permChecker = permChecker;
    }

    private long CurrentUserId => long.Parse(User.FindFirst("uid")!.Value);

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
    public async Task<IActionResult> Create([FromBody] RoleDto dto)
    {
        var denied = await DenyIfNoPermAsync("system:role:add");
        if (denied != null) return Ok(denied);

        return Ok(await _service.Create(dto));
    }

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] RoleDto dto)
    {
        var denied = await DenyIfNoPermAsync("system:role:edit");
        if (denied != null) return Ok(denied);

        return Ok(await _service.Update(dto));
    }

    [HttpDelete]
    public async Task<IActionResult> Delete([FromQuery] long id)
    {
        var denied = await DenyIfNoPermAsync("system:role:delete");
        if (denied != null) return Ok(denied);

        return Ok(await _service.Delete(id));
    }
}