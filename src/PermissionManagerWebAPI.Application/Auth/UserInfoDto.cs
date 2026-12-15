namespace PermissionManagerWebAPI.Application.Auth;

/// <summary>
/// GET /api/auth/userinfo 的响应体。
/// 注意：不含 perms，按钮权限一律由前端从菜单树 button 节点收集。
/// </summary>
public class UserInfoDto
{
    public long Id { get; set; }
    public string Username { get; set; }
    public string Nickname { get; set; }
    public List<string> Roles { get; set; } = new();
}