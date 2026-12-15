using SqlSugar;

namespace PermissionManagerWebAPI.Domain.Entities;

/// <summary>
/// 系统用户，对应表 sys_user，契约对应 UserVO。
/// </summary>
[SugarTable("sys_user")]
public class SysUser
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true, ColumnName = "id")]
    public long Id { get; set; }

    [SugarColumn(ColumnName = "username")]
    public string Username { get; set; }

    [SugarColumn(ColumnName = "password_hash")]
    public string PasswordHash { get; set; }

    [SugarColumn(ColumnName = "nickname")]
    public string Nickname { get; set; }

    [SugarColumn(ColumnName = "phone")]
    public string Phone { get; set; }

    [SugarColumn(ColumnName = "email")]
    public string Email { get; set; }

    [SugarColumn(ColumnName = "status")]
    public short Status { get; set; }

    [SugarColumn(ColumnName = "crt_datetime", IsOnlyIgnoreUpdate = true)]
    public DateTime CrtDatetime { get; set; }

    [SugarColumn(ColumnName = "mod_datetime", IsOnlyIgnoreInsert = true)]
    public DateTime ModDatetime { get; set; }
}