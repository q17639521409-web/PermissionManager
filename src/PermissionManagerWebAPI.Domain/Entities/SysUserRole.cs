using SqlSugar;

namespace PermissionManagerWebAPI.Domain.Entities;

/// <summary>
/// 用户-角色关联，对应表 sys_user_role（复合主键，无自增、无审计列）。
/// </summary>
[SugarTable("sys_user_role")]
public class SysUserRole
{
    [SugarColumn(IsPrimaryKey = true, ColumnName = "user_id")]
    public long UserId { get; set; }

    [SugarColumn(IsPrimaryKey = true, ColumnName = "role_id")]
    public long RoleId { get; set; }
}