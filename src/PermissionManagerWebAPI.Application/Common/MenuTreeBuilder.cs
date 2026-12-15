using PermissionManagerWebAPI.Application.Auth;
using PermissionManagerWebAPI.Domain.Entities;

namespace PermissionManagerWebAPI.Application.Common;

/// <summary>
/// 把扁平的 sys_menu 行组装成菜单树。认证接口（按角色过滤）与菜单管理（全量）共用。
/// </summary>
public static class MenuTreeBuilder
{
    public static List<MenuDto> Build(IEnumerable<SysMenu> rows)
    {
        var nodes = rows
            .OrderBy(x => x.Sort)
            .ThenBy(x => x.Id)
            .Select(x => new MenuDto
            {
                Id = x.Id,
                ParentId = x.ParentId,
                Name = x.Name,
                Title = x.Title,
                Path = x.Path ?? "",
                Component = x.Component ?? "",
                Icon = x.Icon ?? "",
                Sort = x.Sort,
                Hidden = x.Hidden,
                Type = x.Type,
                Perms = x.Perms ?? "",
                Children = x.Type == "button" ? null : new List<MenuDto>()
            })
            .ToList();

        var byId = nodes.ToDictionary(n => n.Id);
        var roots = new List<MenuDto>();

        foreach (var node in nodes)
        {
            // 父节点不在可见集合里时按根节点处理，避免权限子集导致整棵子树丢失
            if (node.ParentId != 0
                && byId.TryGetValue(node.ParentId, out var parent)
                && parent.Type != "button")
            {
                parent.Children.Add(node);
            }
            else
            {
                roots.Add(node);
            }
        }

        return roots;
    }
}