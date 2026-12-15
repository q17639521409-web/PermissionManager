using CoreFrameWebAPI.Abstractions;
using PermissionManagerWebAPI.Domain.Entities;

namespace PermissionManagerWebAPI.Application.Permissions;

/// <summary>
/// 接口级权限校验。前端 v-hasPerm 只是体验层，后端每个写接口必须独立校验。
/// </summary>
public interface IPermissionChecker
{
    /// <summary>取用户拥有的权限标识集合（不缓存，权限变更即时生效）。</summary>
    Task<HashSet<string>> GetPermsAsync(long userId);
}

public class PermissionChecker : IPermissionChecker
{
    private readonly IDbContext<SysUserRole> _userRoleDal;
    private readonly IDbContext<SysRoleMenu> _roleMenuDal;
    private readonly IDbContext<SysMenu> _menuDal;

    public PermissionChecker(
        IDbContext<SysUserRole> userRoleDal,
        IDbContext<SysRoleMenu> roleMenuDal,
        IDbContext<SysMenu> menuDal)
    {
        _userRoleDal = userRoleDal;
        _roleMenuDal = roleMenuDal;
        _menuDal = menuDal;
    }

    public async Task<HashSet<string>> GetPermsAsync(long userId)
    {
        var roleIds = (await _userRoleDal.Query(x => x.UserId == userId))
            .Select(x => x.RoleId)
            .Distinct()
            .ToList();
        if (roleIds.Count == 0)
        {
            return new HashSet<string>();
        }

        var menuIds = (await _roleMenuDal.Query(x => roleIds.Contains(x.RoleId)))
            .Select(x => x.MenuId)
            .Distinct()
            .ToList();
        if (menuIds.Count == 0)
        {
            return new HashSet<string>();
        }

        return (await _menuDal.Query(x => menuIds.Contains(x.Id)))
            .Select(x => x.Perms)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet();
    }
}