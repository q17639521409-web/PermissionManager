using CoreFrameWebAPI.Abstractions;
using PermissionManagerWebAPI.Application.Auth;
using PermissionManagerWebAPI.Application.Common;
using PermissionManagerWebAPI.Domain.Entities;
using SqlSugar;

namespace PermissionManagerWebAPI.Application.SystemManage;

public interface IMenuAppService
{
    /// <summary>全量菜单树（管理页用，不做角色过滤）。</summary>
    Task<ResultModel<List<MenuDto>>> GetTree();

    Task<ResultModel> Create(MenuDto dto);
    Task<ResultModel> Update(MenuDto dto);
    Task<ResultModel> Delete(long id);
}

public class MenuAppService : IMenuAppService
{
    private static readonly string[] ValidTypes = { "dir", "menu", "button" };

    private readonly IDbContext<SysMenu> _menuDal;
    private readonly IDbContext<SysRoleMenu> _roleMenuDal;
    private readonly IUnitOfWork _unitOfWork;

    public MenuAppService(IDbContext<SysMenu> menuDal, IDbContext<SysRoleMenu> roleMenuDal, IUnitOfWork unitOfWork)
    {
        _menuDal = menuDal;
        _roleMenuDal = roleMenuDal;
        _unitOfWork = unitOfWork;
    }

    public async Task<ResultModel<List<MenuDto>>> GetTree()
    {
        try
        {
            var all = await _menuDal.Query();
            return ResultHelper.Ok<List<MenuDto>>(MenuTreeBuilder.Build(all));
        }
        catch (Exception ex)
        {
            return ResultHelper.Fail<List<MenuDto>>(ex.Message);
        }
    }

    public async Task<ResultModel> Create(MenuDto dto)
    {
        var error = await ValidateAsync(dto, null);
        if (error != null)
        {
            return error;
        }

        try
        {
            var entity = new SysMenu
            {
                ParentId = dto.ParentId,
                Name = dto.Name.Trim(),
                Title = dto.Title.Trim(),
                Path = dto.Path ?? "",
                Component = dto.Component ?? "",
                Icon = dto.Icon ?? "",
                Sort = dto.Sort,
                Hidden = dto.Hidden,
                Type = dto.Type,
                Perms = dto.Perms ?? "",
                CrtDatetime = DateTime.Now,
                ModDatetime = DateTime.Now
            };

            // 节点类型决定字段取值，避免前端漏填导致菜单树渲染异常
            if (entity.Type == "button")
            {
                entity.Path = "";
                entity.Component = "";
                entity.Icon = "";
                entity.Hidden = true;
            }
            else if (entity.Type == "dir" && string.IsNullOrWhiteSpace(entity.Component))
            {
                entity.Component = "ParentView";
            }

            await _menuDal.Db.Insertable(entity).ExecuteReturnBigIdentityAsync();
            return ResultHelper.Ok(null, "新增成功");
        }
        catch (Exception ex)
        {
            return ResultHelper.Fail(ex.Message);
        }
    }

    public async Task<ResultModel> Update(MenuDto dto)
    {
        if (dto == null || dto.Id <= 0)
        {
            return ResultHelper.Fail("缺少菜单id");
        }

        var error = await ValidateAsync(dto, dto.Id);
        if (error != null)
        {
            return error;
        }

        try
        {
            var entity = (await _menuDal.Query(x => x.Id == dto.Id)).FirstOrDefault();
            if (entity == null)
            {
                return ResultHelper.Fail("菜单不存在");
            }

            if (dto.Id == dto.ParentId)
            {
                return ResultHelper.Fail("父菜单不能是自己");
            }

            // 菜单表单为全量提交：除 Perms 外按传入值覆盖
            entity.ParentId = dto.ParentId;
            entity.Name = dto.Name.Trim();
            entity.Title = dto.Title.Trim();
            entity.Path = dto.Path ?? "";
            entity.Component = dto.Component ?? "";
            entity.Icon = dto.Icon ?? "";
            entity.Sort = dto.Sort;
            entity.Hidden = dto.Hidden;
            entity.Type = dto.Type;
            entity.Perms = dto.Perms ?? "";
            entity.ModDatetime = DateTime.Now;

            if (entity.Type == "button")
            {
                entity.Path = "";
                entity.Component = "";
                entity.Icon = "";
                entity.Hidden = true;
            }
            else if (entity.Type == "dir" && string.IsNullOrWhiteSpace(entity.Component))
            {
                entity.Component = "ParentView";
            }

            return await _menuDal.Update(entity)
                ? ResultHelper.Ok(null, "修改成功")
                : ResultHelper.Fail("更新失败");
        }
        catch (Exception ex)
        {
            return ResultHelper.Fail(ex.Message);
        }
    }

    public async Task<ResultModel> Delete(long id)
    {
        try
        {
            var all = await _menuDal.Query();
            if (all.All(x => x.Id != id))
            {
                return ResultHelper.Fail("菜单不存在");
            }

            // 递归收集所有子孙 id，避免留下孤儿节点
            var ids = new List<long> { id };
            var queue = new Queue<long>();
            queue.Enqueue(id);
            while (queue.Count > 0)
            {
                var parentId = queue.Dequeue();
                foreach (var child in all.Where(x => x.ParentId == parentId))
                {
                    ids.Add(child.Id);
                    queue.Enqueue(child.Id);
                }
            }

            _unitOfWork.BeginTran();
            try
            {
                // sys_role_menu 已由外键级联删除，这里显式清理一次防止历史数据残留
                await _roleMenuDal.Delete(x => ids.Contains(x.MenuId));
                await _menuDal.Delete(x => ids.Contains(x.Id));
                _unitOfWork.CommitTran();
                return ResultHelper.Ok(null, "删除成功");
            }
            catch
            {
                _unitOfWork.RollbackTran();
                throw;
            }
        }
        catch (Exception ex)
        {
            return ResultHelper.Fail(ex.Message);
        }
    }

    /// <summary>新增/修改共用的字段校验；selfId 为当前编辑的菜单 id（新增传 null）。</summary>
    private async Task<ResultModel> ValidateAsync(MenuDto dto, long? selfId)
    {
        if (dto == null)
        {
            return ResultHelper.Fail("请求体不能为空");
        }

        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            return ResultHelper.Fail("菜单名称不能为空");
        }

        if (string.IsNullOrWhiteSpace(dto.Title))
        {
            return ResultHelper.Fail("菜单标题不能为空");
        }

        if (!ValidTypes.Contains(dto.Type))
        {
            return ResultHelper.Fail("菜单类型只能是 dir / menu / button");
        }

        var name = dto.Name.Trim();
        var duplicated = selfId.HasValue
            ? await _menuDal.Query(x => x.Name == name && x.Id != selfId.Value)
            : await _menuDal.Query(x => x.Name == name);
        if (duplicated.Count > 0)
        {
            return ResultHelper.Fail("菜单名称已存在");
        }

        if (dto.ParentId != 0)
        {
            var parent = (await _menuDal.Query(x => x.Id == dto.ParentId)).FirstOrDefault();
            if (parent == null)
            {
                return ResultHelper.Fail("父菜单不存在");
            }

            if (parent.Type == "button")
            {
                return ResultHelper.Fail("按钮节点下不能再挂子节点");
            }
        }

        if (dto.Type == "button" && string.IsNullOrWhiteSpace(dto.Perms))
        {
            return ResultHelper.Fail("按钮节点必须填写权限标识");
        }

        return null;
    }
}