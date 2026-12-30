using CoreFrameWebAPI.Abstractions;
using Microsoft.AspNetCore.Mvc;
using PermissionManagerWebAPI.Application.Auth;
using PermissionManagerWebAPI.Application.Permissions;
using PermissionManagerWebAPI.Application.SystemManage;

namespace PermissionManagerWebAPI.WebApi.Controllers;

/// <summary>
/// 菜单管理。GET list 返回全量树（不做角色过滤）；写操作按 perms 独立鉴权。
/// </summary>
[Route("api/system/menu")]
public class SystemMenuController : PermissionControllerBase
{
    private readonly IMenuAppService _service;

    public SystemMenuController(IMenuAppService service, IPermissionChecker permChecker)
        : base(permChecker)
    {
        _service = service;
    }

    [HttpGet("list")]
    public async Task<ActionResult<ResultModel<List<MenuDto>>>> List() => Ok(await _service.GetTree());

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
