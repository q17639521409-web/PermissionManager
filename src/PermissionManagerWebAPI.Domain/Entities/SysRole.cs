using SqlSugar;

namespace PermissionManagerWebAPI.Domain.Entities;

/// <summary>
/// 系统角色，对应表 sys_role，契约对应 RoleVO。
/// </summary>
[SugarTable("sys_role")]
public class SysRole
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true, ColumnName = "id")]
    public long Id { get; set; }

    [SugarColumn(ColumnName = "name")]
    public string Name { get; set; }

    [SugarColumn(ColumnName = "code")]
    public string Code { get; set; }

    [SugarColumn(ColumnName = "remark")]
    public string Remark { get; set; }

    [SugarColumn(ColumnName = "crt_datetime", IsOnlyIgnoreUpdate = true)]
    public DateTime CrtDatetime { get; set; }

    [SugarColumn(ColumnName = "mod_datetime", IsOnlyIgnoreInsert = true)]
    public DateTime ModDatetime { get; set; }
}