using SqlSugar;

namespace PermissionManagerWebAPI.Domain.Entities;

/// <summary>
/// 菜单/按钮（权限点），对应表 sys_menu，契约对应 MenuVO。
/// </summary>
[SugarTable("sys_menu")]
public class SysMenu
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true, ColumnName = "id")]
    public long Id { get; set; }

    [SugarColumn(ColumnName = "parent_id")]
    public long ParentId { get; set; }

    [SugarColumn(ColumnName = "name")]
    public string Name { get; set; }

    [SugarColumn(ColumnName = "title")]
    public string Title { get; set; }

    [SugarColumn(ColumnName = "path")]
    public string Path { get; set; }

    [SugarColumn(ColumnName = "component")]
    public string Component { get; set; }

    [SugarColumn(ColumnName = "icon")]
    public string Icon { get; set; }

    [SugarColumn(ColumnName = "sort")]
    public int Sort { get; set; }

    [SugarColumn(ColumnName = "hidden")]
    public bool Hidden { get; set; }

    [SugarColumn(ColumnName = "type")]
    public string Type { get; set; }

    [SugarColumn(ColumnName = "perms")]
    public string Perms { get; set; }

    [SugarColumn(ColumnName = "crt_datetime", IsOnlyIgnoreUpdate = true)]
    public DateTime CrtDatetime { get; set; }

    [SugarColumn(ColumnName = "mod_datetime", IsOnlyIgnoreInsert = true)]
    public DateTime ModDatetime { get; set; }
}