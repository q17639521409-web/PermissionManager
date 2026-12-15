using SqlSugar;

namespace PermissionManagerWebAPI.Domain.Entities;

/// <summary>
/// 角色-菜单（含按钮）关联，对应表 sys_role_menu，即权限授权表（复合主键）。
/// </summary>
[SugarTable("sys_role_menu")]
public class SysRoleMenu
{
    [SugarColumn(IsPrimaryKey = true, ColumnName = "role_id")]
    public long RoleId { get; set; }

    [SugarColumn(IsPrimaryKey = true, ColumnName = "menu_id")]
    public long MenuId { get; set; }
}