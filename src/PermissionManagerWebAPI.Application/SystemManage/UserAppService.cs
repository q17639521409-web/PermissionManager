using CoreFrameWebAPI.Abstractions;
using PermissionManagerWebAPI.Application.Common;
using PermissionManagerWebAPI.Domain.Entities;
using SqlSugar;

namespace PermissionManagerWebAPI.Application.SystemManage;

public interface IUserAppService
{
    Task<ResultModel<PagedResult<UserDto>>> GetList(int page, int size, string keyword);
    Task<ResultModel> Create(UserDto dto);
    Task<ResultModel> Update(UserDto dto);
    Task<ResultModel> Delete(long id);
}

public class UserAppService : IUserAppService
{
    private const string DefaultPassword = "123456";
    private const long BuiltInAdminId = 1;

    private readonly IDbContext<SysUser> _userDal;
    private readonly IDbContext<SysUserRole> _userRoleDal;
    private readonly IUnitOfWork _unitOfWork;

    public UserAppService(IDbContext<SysUser> userDal, IDbContext<SysUserRole> userRoleDal, IUnitOfWork unitOfWork)
    {
        _userDal = userDal;
        _userRoleDal = userRoleDal;
        _unitOfWork = unitOfWork;
    }

    public async Task<ResultModel<PagedResult<UserDto>>> GetList(int page, int size, string keyword)
    {
        try
        {
            page = page < 1 ? 1 : page;
            size = size is < 1 or > 200 ? 10 : size;

            var total = new RefAsync<int>();
            var rows = await _userDal.Db.Queryable<SysUser>()
                .WhereIF(!string.IsNullOrWhiteSpace(keyword),
                    x => x.Username.Contains(keyword) || x.Nickname.Contains(keyword))
                .OrderBy(x => x.Id)
                .ToPageListAsync(page, size, total);

            var ids = rows.Select(x => x.Id).ToList();
            var relations = ids.Count == 0
                ? new List<SysUserRole>()
                : await _userRoleDal.Query(x => ids.Contains(x.UserId));

            var list = rows.Select(x => new UserDto
            {
                Id = x.Id,
                Username = x.Username,
                Nickname = x.Nickname ?? "",
                Phone = x.Phone ?? "",
                Email = x.Email ?? "",
                Status = x.Status,
                CreatedAt = x.CrtDatetime.ToString("yyyy-MM-dd HH:mm:ss"),
                RoleIds = relations.Where(r => r.UserId == x.Id).Select(r => r.RoleId).ToList(),
                Password = null
            }).ToList();

            return ResultHelper.Ok(new PagedResult<UserDto> { List = list, Total = total.Value });
        }
        catch (Exception ex)
        {
            return ResultHelper.Fail<PagedResult<UserDto>>(ex.Message);
        }
    }

    public async Task<ResultModel> Create(UserDto dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.Username))
        {
            return ResultHelper.Fail("用户名不能为空");
        }

        try
        {
            var username = dto.Username.Trim();
            if ((await _userDal.Query(x => x.Username == username)).Count > 0)
            {
                return ResultHelper.Fail("用户名已存在");
            }

            var entity = new SysUser
            {
                Username = username,
                PasswordHash = PasswordHasher.Sha256Hex(
                    string.IsNullOrEmpty(dto.Password) ? DefaultPassword : dto.Password),
                Nickname = dto.Nickname ?? "",
                Phone = dto.Phone ?? "",
                Email = dto.Email ?? "",
                Status = dto.Status ?? 1,
                CrtDatetime = DateTime.Now,
                ModDatetime = DateTime.Now
            };

            _unitOfWork.BeginTran();
            try
            {
                // IsIdentity 主键必须走 INSERT ... RETURNING 才能拿到新 id
                entity.Id = await _userDal.Db.Insertable(entity).ExecuteReturnBigIdentityAsync();

                var roleIds = (dto.RoleIds ?? new List<long>()).Distinct().ToList();
                if (roleIds.Count > 0)
                {
                    await _userRoleDal.Db.Insertable(
                        roleIds.Select(r => new SysUserRole { UserId = entity.Id, RoleId = r }).ToList()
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

    public async Task<ResultModel> Update(UserDto dto)
    {
        if (dto == null || dto.Id <= 0)
        {
            return ResultHelper.Fail("缺少用户id");
        }

        try
        {
            var entity = (await _userDal.Query(x => x.Id == dto.Id)).FirstOrDefault();
            if (entity == null)
            {
                return ResultHelper.Fail("用户不存在");
            }

            // Partial 语义：只有传了的字段才覆盖
            if (!string.IsNullOrWhiteSpace(dto.Username) && dto.Username != entity.Username)
            {
                var newName = dto.Username.Trim();
                if ((await _userDal.Query(x => x.Username == newName && x.Id != dto.Id)).Count > 0)
                {
                    return ResultHelper.Fail("用户名已存在");
                }

                entity.Username = newName;
            }

            if (dto.Nickname != null) entity.Nickname = dto.Nickname;
            if (dto.Phone != null) entity.Phone = dto.Phone;
            if (dto.Email != null) entity.Email = dto.Email;
            if (dto.Status.HasValue) entity.Status = dto.Status.Value;
            if (!string.IsNullOrEmpty(dto.Password)) entity.PasswordHash = PasswordHasher.Sha256Hex(dto.Password);
            entity.ModDatetime = DateTime.Now;

            _unitOfWork.BeginTran();
            try
            {
                if (!await _userDal.Update(entity))
                {
                    _unitOfWork.RollbackTran();
                    return ResultHelper.Fail("更新失败");
                }

                // 传了 RoleIds 才重建关联（前端全量提交）
                if (dto.RoleIds != null)
                {
                    await _userRoleDal.Delete(x => x.UserId == dto.Id);

                    var roleIds = dto.RoleIds.Distinct().ToList();
                    if (roleIds.Count > 0)
                    {
                        await _userRoleDal.Db.Insertable(
                            roleIds.Select(r => new SysUserRole { UserId = dto.Id, RoleId = r }).ToList()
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
        if (id == BuiltInAdminId)
        {
            return ResultHelper.Fail("不能删除内置管理员账号");
        }

        try
        {
            // sys_user_role 由外键 ON DELETE CASCADE 清理
            return await _userDal.Delete(x => x.Id == id)
                ? ResultHelper.Ok(null, "删除成功")
                : ResultHelper.Fail("用户不存在");
        }
        catch (Exception ex)
        {
            return ResultHelper.Fail(ex.Message);
        }
    }
}