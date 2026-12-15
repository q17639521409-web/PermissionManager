using CoreFrameWebAPI.Abstractions;
using PermissionManagerWebAPI.Application.Common;
using PermissionManagerWebAPI.Domain.Entities;

namespace PermissionManagerWebAPI.Application.Auth;

/// <summary>
/// 登录与当前用户认证信息。校验逻辑集中在此，控制器只做搬运。
/// </summary>
public interface IAuthAppService
{
    /// <summary>校验账号密码；失败返回 null（用户不存在 / 已停用 / 密码不匹配）。</summary>
    Task<LoginUser> ValidateLoginAsync(string username, string password);

    /// <summary>取当前用户信息；用户不存在或已停用返回 null。</summary>
    Task<UserInfoDto> GetUserInfoAsync(long userId);

    /// <summary>按角色过滤后的可见菜单树（含 button 节点），超管返回全量。</summary>
    Task<List<MenuDto>> GetMenusAsync(long userId);
}

/// <summary>登录校验通过后带出的用户与角色信息。</summary>
public class LoginUser
{
    public SysUser User { get; set; }
    public List<string> RoleCodes { get; set; } = new();
}

public class AuthAppService : IAuthAppService
{
    private const string SuperPerm = "*:*:*";

    private readonly IDbContext<SysUser> _userDal;
    private readonly IDbContext<SysRole> _roleDal;
    private readonly IDbContext<SysUserRole> _userRoleDal;
    private readonly IDbContext<SysRoleMenu> _roleMenuDal;
    private readonly IDbContext<SysMenu> _menuDal;

    public AuthAppService(
        IDbContext<SysUser> userDal,
        IDbContext<SysRole> roleDal,
        IDbContext<SysUserRole> userRoleDal,
        IDbContext<SysRoleMenu> roleMenuDal,
        IDbContext<SysMenu> menuDal)
    {
        _userDal = userDal;
        _roleDal = roleDal;
        _userRoleDal = userRoleDal;
        _roleMenuDal = roleMenuDal;
        _menuDal = menuDal;
    }

    public async Task<LoginUser> ValidateLoginAsync(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username) || password == null)
        {
            return null;
        }

        var user = (await _userDal.Query(x => x.Username == username)).FirstOrDefault();
        if (user == null || user.Status != 1)
        {
            return null;
        }

        var hash = PasswordHasher.Sha256Hex(password);
        if (!string.Equals(hash, user.PasswordHash, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return new LoginUser
        {
            User = user,
            RoleCodes = await GetRoleCodesAsync(user.Id)
        };
    }

    public async Task<UserInfoDto> GetUserInfoAsync(long userId)
    {
        var user = (await _userDal.Query(x => x.Id == userId)).FirstOrDefault();
        if (user == null || user.Status != 1)
        {
            return null;
        }

        return new UserInfoDto
        {
            Id = user.Id,
            Username = user.Username,
            Nickname = user.Nickname ?? "",
            Roles = await GetRoleCodesAsync(user.Id)
        };
    }

    public async Task<List<MenuDto>> GetMenusAsync(long userId)
    {
        var roleIds = await GetRoleIdsAsync(userId);
        if (roleIds.Count == 0)
        {
            return new List<MenuDto>();
        }

        var menuIds = (await _roleMenuDal.Query(x => roleIds.Contains(x.RoleId)))
            .Select(x => x.MenuId)
            .Distinct()
            .ToList();
        if (menuIds.Count == 0)
        {
            return new List<MenuDto>();
        }

        // 先拿到授权菜单，判断是否超管（含 *:*:* 通配按钮）
        var granted = await _menuDal.Query(x => menuIds.Contains(x.Id));
        var isSuper = granted.Any(x => x.Perms == SuperPerm);

        var visible = isSuper ? await _menuDal.Query() : granted;
        return MenuTreeBuilder.Build(visible);
    }

    /// <summary>用户拥有的角色 id 集。</summary>
    private async Task<List<long>> GetRoleIdsAsync(long userId)
        => (await _userRoleDal.Query(x => x.UserId == userId))
            .Select(x => x.RoleId)
            .Distinct()
            .ToList();

    /// <summary>用户拥有的角色 code 集（userinfo 的 roles 字段）。</summary>
    private async Task<List<string>> GetRoleCodesAsync(long userId)
    {
        var roleIds = await GetRoleIdsAsync(userId);
        if (roleIds.Count == 0)
        {
            return new List<string>();
        }

        return (await _roleDal.Query(x => roleIds.Contains(x.Id)))
            .Select(x => x.Code)
            .Where(x => !string.IsNullOrEmpty(x))
            .Distinct()
            .ToList();
    }
}