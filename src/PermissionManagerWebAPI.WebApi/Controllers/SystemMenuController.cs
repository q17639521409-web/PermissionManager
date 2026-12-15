using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PermissionManagerWebAPI.Application.Auth;
using PermissionManagerWebAPI.Application.Common;
using PermissionManagerWebAPI.Application.Permissions;
using PermissionManagerWebAPI.Application.SystemManage;

namespace PermissionManagerWebAPI.WebApi.Controllers;

/// <summary>
/// 菜单管理。GET list 返回全量树（不做角色过滤）；写操作按 perms 独立鉴权。
/// </summary>
[ApiController]
[Route("api/system/menu")]
[Authorize]
public class SystemMenuController : ControllerBase
{
    private readonly IMenuAppService _service;
    private readonly IPermissionChecker _permChecker;

    public SystemMenuController(IMenuAppService service, IPermissionChecker permChecker)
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
    public async Task<IActionResult> List() => Ok(await _service.GetTree());

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] MenuDto dto)
    {
        var denied = await DenyIfNoPermAsync("system:menu:add");
        if (denied != null) return Ok(denied);

        return Ok(await _service.Create(dto));
    }

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] MenuDto dto)
    {
        var denied = await DenyIfNoPermAsync("system:menu:edit");
        if (denied != null) return Ok(denied);

        return Ok(await _service.Update(dto));
    }

    [HttpDelete]
    public async Task<IActionResult> Delete([FromQuery] long id)
    {
        var denied = await DenyIfNoPermAsync("system:menu:delete");
        if (denied != null) return Ok(denied);

        return Ok(await _service.Delete(id));
    }
}