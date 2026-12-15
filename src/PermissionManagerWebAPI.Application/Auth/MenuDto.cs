namespace PermissionManagerWebAPI.Application.Auth;

/// <summary>
/// 菜单树节点，字段与 VueUI 的 MenuVO / 表 sys_menu 一一对应。
/// type: dir 目录 / menu 页面 / button 按钮（仅贡献 perms，不生成路由）。
/// </summary>
public class MenuDto
{
    public long Id { get; set; }
    public long ParentId { get; set; }
    public string Name { get; set; }
    public string Title { get; set; }
    public string Path { get; set; } = "";
    public string Component { get; set; } = "";
    public string Icon { get; set; } = "";
    public int Sort { get; set; }
    public bool Hidden { get; set; }
    public string Type { get; set; }
    public string Perms { get; set; } = "";

    /// <summary>button 节点为 null；目录/页面为空集合。</summary>
    public List<MenuDto> Children { get; set; }
}