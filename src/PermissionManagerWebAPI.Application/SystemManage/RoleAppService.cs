using CoreFrameWebAPI.Abstractions;
using PermissionManagerWebAPI.Application.Common;
using PermissionManagerWebAPI.Domain.Entities;
using SqlSugar;

namespace PermissionManagerWebAPI.Application.SystemManage;

public interface IRoleAppService
{
    Task<ResultModel<PagedResult<RoleDto>>> GetList(int page, int size, string keyword);
    Task<ResultModel> Create(RoleDto dto);
    Task<ResultModel> Update(RoleDto dto);
    Task<ResultModel> Delete(long id);
}

public class RoleAppService : IRoleAppService
{
    private const long BuiltInAdminRoleId = 1;

    private readonly IDbContext<SysRole> _roleDal;
    private readonly IDbContext<SysRoleMenu> _roleMenuDal;
    private readonly IDbContext<SysUserRole> _userRoleDal;
    private readonly IUnitOfWork _unitOfWork;

    public RoleAppService(
        IDbContext<SysRole> roleDal,
        IDbContext<SysRoleMenu> roleMenuDal,
        IDbContext<SysUserRole> userRoleDal,
        IUnitOfWork unitOfWork)
    {
        _roleDal = roleDal;
        _roleMenuDal = roleMenuDal;
        _userRoleDal = userRoleDal;
        _unitOfWork = unitOfWork;
    }

    public async Task<ResultModel<PagedResult<RoleDto>>> GetList(int page, int size, string keyword)
    {
        try
        {
            page = page < 1 ? 1 : page;
            size = size is < 1 or > 200 ? 10 : size;

            var total = new RefAsync<int>();
            var rows = await _roleDal.Db.Queryable<SysRole>()
                .WhereIF(!string.IsNullOrWhiteSpace(keyword),
                    x => x.Name.Contains(keyword) || x.Code.Contains(keyword))
                .OrderBy(x => x.Id)
                .ToPageListAsync(page, size, total);

            var ids = rows.Select(x => x.Id).ToList();
            var relations = ids.Count == 0
                ? new List<SysRoleMenu>()
                : await _roleMenuDal.Query(x => ids.Contains(x.RoleId));

            var list = rows.Select(x => new RoleDto
            {
                Id = x.Id,
                Name = x.Name,
                Code = x.Code,
                Remark = x.Remark ?? "",
                MenuIds = relations.Where(r => r.RoleId == x.Id).Select(r => r.MenuId).ToList()
            }).ToList();

            return ResultHelper.Ok(new PagedResult<RoleDto> { List = list, Total = total.Value });
        }
        catch (Exception ex)
        {
            return ResultHelper.Fail<PagedResult<RoleDto>>(ex.Message);
        }
    }

    public async Task<ResultModel> Create(RoleDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.Name))
        {
            return ResultHelper.Fail("角色名称不能为空");
        }

        if (string.IsNullOrWhiteSpace(dto.Code))
        {
            return ResultHelper.Fail("角色编码不能为空");
        }

        try
        {
            var code = dto.Code.Trim();
            if ((await _roleDal.Query(x => x.Code == code)).Count > 0)
            {
                return ResultHelper.Fail("角色编码已存在");
            }

            var entity = new SysRole
            {
                Name = dto.Name.Trim(),
                Code = code,
                Remark = dto.Remark ?? "",
                CrtDatetime = DateTime.Now,
                ModDatetime = DateTime.Now
            };

            _unitOfWork.BeginTran();
            try
            {
                entity.Id = await _roleDal.Db.Insertable(entity).ExecuteReturnBigIdentityAsync();

                var menuIds = (dto.MenuIds ?? new List<long>()).Distinct().ToList();
                if (menuIds.Count > 0)
                {
                    await _roleMenuDal.Db.Insertable(
                        menuIds.Select(m => new SysRoleMenu { RoleId = entity.Id, MenuId = m }).ToList()
                    ).ExecuteCommandAsync();
                }

                _unitOfWork.CommitTran();
                return ResultHelper.Ok(null, "新增成功");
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

    public async Task<ResultModel> Update(RoleDto dto)
    {
        if (dto == null || dto.Id <= 0)
        {
            return ResultHelper.Fail("缺少角色id");
        }

        try
        {
            var entity = (await _roleDal.Query(x => x.Id == dto.Id)).FirstOrDefault();
            if (entity == null)
            {
                return ResultHelper.Fail("角色不存在");
            }

            if (!string.IsNullOrWhiteSpace(dto.Name)) entity.Name = dto.Name.Trim();

            if (!string.IsNullOrWhiteSpace(dto.Code) && dto.Code.Trim() != entity.Code)
            {
                var code = dto.Code.Trim();
                if ((await _roleDal.Query(x => x.Code == code && x.Id != dto.Id)).Count > 0)
                {
                    return ResultHelper.Fail("角色编码已存在");
                }

                entity.Code = code;
            }

            if (dto.Remark != null) entity.Remark = dto.Remark;
            entity.ModDatetime = DateTime.Now;

            _unitOfWork.BeginTran();
            try
            {
                if (!await _roleDal.Update(entity))
                {
                    _unitOfWork.RollbackTran();
                    return ResultHelper.Fail("更新失败");
                }

                // 传了 MenuIds 才重建授权（前端全量提交）
                if (dto.MenuIds != null)
                {
                    await _roleMenuDal.Delete(x => x.RoleId == dto.Id);

                    var menuIds = dto.MenuIds.Distinct().ToList();
                    if (menuIds.Count > 0)
                    {
                        await _roleMenuDal.Db.Insertable(
                            menuIds.Select(m => new SysRoleMenu { RoleId = dto.Id, MenuId = m }).ToList()
                        ).ExecuteCommandAsync();
                    }
                }

                _unitOfWork.CommitTran();
                return ResultHelper.Ok(null, "修改成功");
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

    public async Task<ResultModel> Delete(long id)
    {
        if (id == BuiltInAdminRoleId)
        {
            return ResultHelper.Fail("不能删除内置管理员角色");
        }

        try
        {
            // 被用户引用的角色不允许直接删除，避免用户失去全部权限
            if ((await _userRoleDal.Query(x => x.RoleId == id)).Count > 0)
            {
                return ResultHelper.Fail("该角色已分配给用户，请先解除关联");
            }

            // sys_role_menu 由外键 ON DELETE CASCADE 清理
            return await _roleDal.Delete(x => x.Id == id)
                ? ResultHelper.Ok(null, "删除成功")
                : ResultHelper.Fail("角色不存在");
        }
        catch (Exception ex)
        {
            return ResultHelper.Fail(ex.Message);
        }
    }
}