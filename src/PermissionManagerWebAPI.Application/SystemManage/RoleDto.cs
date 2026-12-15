namespace PermissionManagerWebAPI.Application.SystemManage;

/// <summary>
/// 角色传输对象，字段对应 VueUI 的 RoleVO。
/// MenuIds 为该角色关联的菜单/按钮 id 集合，空/ null 语义见各服务实现。
/// </summary>
public class RoleDto
{
    public long Id { get; set; }
    public string Name { get; set; }
    public string Code { get; set; }
    public string Remark { get; set; }
    public List<long> MenuIds { get; set; }
}