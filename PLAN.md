# PermissionManagerWebAPI 实施计划（登录 + 权限管理）

> 本文档交给执行模型逐阶段实施。**每个阶段结束必须通过该阶段的验收命令，再进入下一阶段。**
> 遇到本文档未覆盖的情况：停止，报告问题，不要自由发挥。

---

## 0. 执行边界（禁止事项，违反即失败）

1. **禁止修改** `C:\Achong\Project-Main\GitHub\CoreFrame` 下任何文件（框架源码只读）。
2. **禁止修改** VueUI 的 `src/**` 任何代码；前端只允许改两个配置文件（见阶段 6）。
3. **禁止改动数据库**：表结构与种子数据已定稿（`sql/001`、`sql/002` 已执行），不建表、不改列、不重建库。
4. **禁止改** 端口 `19103`、`Audience` 配置节、`DBS` 连接串。
5. **禁止使用**以下框架既有件（原因见 §3）：`ResultModel`、`BasicController`、`"Permission"` 授权策略、`JwtHelper`。
6. **禁止新增 NuGet 包**：所需类型（SqlSugar、JwtBearer、MemoryCache）均已传递引用。
7. **禁止改 JSON 序列化配置**：ASP.NET Core 默认 camelCase 正是契约要求。
8. **禁止添加 CORS 中间件**：前端走 vite proxy 同域，无需跨域。
9. 编译失败只修自己新写的代码，不得靠删除框架调用（`AddFrame*`）来"修复"。
10. 不写领域事件、不用 `AggregateRoot`/`IUnitOfWork.Stage`；实体是普通 POCO。事务只用 `BeginTran / CommitTran / RollbackTran`。

---

## 1. 目标与范围

**本期实现（13 个接口）**

| 分组 | 接口 |
|---|---|
| 认证（4） | `POST /api/auth/login`、`GET /api/auth/userinfo`、`GET /api/auth/menus`、`POST /api/auth/logout` |
| 用户管理（4） | `GET /api/system/user/list`、`POST /api/system/user`、`PUT /api/system/user`、`DELETE /api/system/user?id=` |
| 角色管理（4） | `GET /api/system/role/list`、`POST /api/system/role`、`PUT /api/system/role`、`DELETE /api/system/role?id=` |
| 菜单管理（4） | `GET /api/system/menu/list`、`POST /api/system/menu`、`PUT /api/system/menu`、`DELETE /api/system/menu?id=` |

共 16 个端点（认证 4 + 管理 12）。

**本期不做**：注册/找回密码、验证码、刷新 token、多语言、审计日志页、部门/岗位、数据权限、单元测试新增（tests 项目保留为空即可）、Docker 部署、HTTPS。

---

## 2. 已验证的基线（不要重做）

以下事项已完成并验证，执行模型直接从阶段 1 开始：

- 骨架 `PermissionManagerWebAPI.sln` 编译通过（0 警告 0 错误），net9.0。
- 框架包 `CoreFrameWebAPI 1.1.0` 已 pack 到 `C:\Achong\Project-Main\GitHub\CoreFrame\CoreFrameWebAPI\artifacts`，本项目 `nuget.config` 已加 `coreframe-local` 源，restore 正常。**nuget.org 上只有 1.0.0，缺包时先检查本地源，禁止降版本。**
- 数据库 `permissionmanager_db`（localhost:5432，用户 postgres）已建好，`public` schema 下 5 张表 + 种子数据：
  - `sys_user`：admin(id=1)、user(id=2)，密码均 `123456`，存 **SHA-256 小写 hex**：`8d969eef6ecad3c29a3a629280e686cf0c3f5d5a86aff3ca12020c923adc6c92`
  - `sys_role`：admin(id=1)、common(id=2)
  - `sys_menu`：14 条，id 与 VueUI `MENU_TREE` 一致（1/10/101-103/11/111-113/12/121-123/999），999 为 `*:*:*` 通配按钮
  - `sys_user_role`：admin→admin 角色，user→common 角色
  - `sys_role_menu`：admin 全量 14 条；common 仅 1、10（目录+用户管理页，无按钮）
- 服务端口 **19103**（`appsettings.json` 的 `Urls`），Swagger 在 `http://localhost:19103/index.html`（仅 Development）。
- VueUI 前端在 `C:\Achong\Project-Main\GitHub\VueUI`，当前 `VITE_APP_MOCK=true`、proxy target `http://localhost:5000`（阶段 6 修改）。

**关键路径**

| 项 | 路径 |
|---|---|
| 后端项目根 | `C:\Achong\Project-Main\GitHub\PermissionManager` |
| 前端项目根 | `C:\Achong\Project-Main\GitHub\VueUI` |
| psql | `C:\Achong\app\postgresql-16\bin\psql.exe` |
| 启动后端 | 项目根下 `dotnet run --project src/PermissionManagerWebAPI.WebApi` |
| 编译检查 | 项目根下 `dotnet build PermissionManagerWebAPI.sln` |

---

## 3. 架构决策（已定死，不得更改）

| # | 决策 | 原因 |
|---|---|---|
| D1 | 新控制器**直接继承 `ControllerBase`**，显式路由 `[Route("api/auth")]` 等 | `BasicController` 的路由是 `api/[controller]/[action]`，与契约 URL 不符 |
| D2 | 自定义 `ApiResult { code:int, message, data }` 作为所有新接口响应，**不用 `ResultModel`** | `ResultModel` 成功码是字符串 `"100000"`，前端要求数字 `200` |
| D3 | 认证用 `[Authorize]`（默认 JwtBearer scheme），**不用 `"Permission"` 策略** | 框架 `PermissionHandler` 是空壳：带 `x-token` 头就放行 |
| D4 | 自写 `TokenService` 签发 JWT，**不用 `JwtHelper.IssueJwt`** | 框架签发硬编码 3600 秒过期、claim 语义混乱 |
| D5 | JWT 校验复用 `builder.AddFrameJwt()`，用 `PostConfigure<JwtBearerOptions>` 补 401 响应体与 claim 映射 | 框架校验参数正确，但 OnChallenge 只加头不写 body |
| D6 | 登出失效用 `IMemoryCache` 黑名单（key=jti）+ 中间件拦截 | 已注册 MemoryCache，无需 Redis；单实例部署够用 |
| D7 | 接口级权限用 `IPermissionChecker` 在 action 开头**显式调用**，不用 Attribute/Filter | 显式代码对执行模型最不易出错 |
| D8 | 权限每次请求查库，**不做缓存** | 表小；权限变更即时生效 |
| D9 | 超管判定：perms 集合含 `*:*:*` → 菜单下发全量、写操作全放行 | 与 VueUI mock 行为一致 |
| D10 | 命名空间用 `SystemManage` 而不是 `System` | 避免与 `System.DateTime` 等解析冲突 |
| D11 | claim 约定：`uid`=用户id、`jti`=Guid、`unique_name`=用户名、`role`=角色code（短名）；`MapInboundClaims=false` | 避免默认 claim 映射改名导致取不到值 |

**HTTP 状态码约定**：业务响应一律 HTTP 200 + body 里的 code（200 成功 / 500 业务失败 / 403 无权限）；**只有 JWT 校验失败和黑名单命中返回 HTTP 401**（body 也是 `{code:401,...}`）。前端两种 401 都识别。

**新增文件总览**（命名空间与目录一致）：

```
src/PermissionManagerWebAPI.Domain/
  Entities/SysUser.cs  SysRole.cs  SysMenu.cs  SysUserRole.cs  SysRoleMenu.cs
src/PermissionManagerWebAPI.Application/
  Common/ApiResult.cs  PagedResult.cs  PasswordHasher.cs
  Auth/LoginRequest.cs  UserInfoDto.cs  MenuDto.cs  IAuthAppService.cs  AuthAppService.cs
  Permissions/IPermissionChecker.cs  PermissionChecker.cs
  SystemManage/UserDto.cs  RoleDto.cs
  SystemManage/IUserAppService.cs  UserAppService.cs
  SystemManage/IRoleAppService.cs  RoleAppService.cs
  SystemManage/IMenuAppService.cs  MenuAppService.cs
src/PermissionManagerWebAPI.WebApi/
  Security/TokenService.cs  TokenBlacklistMiddleware.cs
  Controllers/AuthController.cs  SystemUserController.cs  SystemRoleController.cs  SystemMenuController.cs
```

服务注册规则：Application 里的服务**必须有接口**，Autofac 按 `AsImplementedInterfaces()` 自动注册；`TokenService` 在 WebApi 程序集，需在 Program.cs 手动 `AddSingleton`。

---

## 4. 硬契约速查（实现时逐条对照）

完整契约见 VueUI skill 的 `references/api-contract.md`，要点：

- 响应外壳：`{ "code": 200, "message": "操作成功", "data": ... }`；无数据的写操作 `data:null`。
- 登录：body `{"username","password"}`（明文密码，后端 SHA-256 比对）；成功 `data` 仅 `{"token":"<jwt>"}`；失败 `code:500, message:"用户名或密码错误"`。
- 请求头：`Authorization: Bearer <token>`。
- `userinfo` 返回 `{id, username, nickname, roles:["admin"]}`，**不含 perms**。
- `menus` 返回**按角色过滤后**的菜单树；`/system/menu/list` 才是全量。
- MenuVO 字段：`id, parentId, name, title, path, component, icon, sort, hidden, type('dir'|'menu'|'button'), perms, children`。根 `parentId=0`；同级按 `sort` 升序；button 节点 `path/component/icon` 空串、`hidden:true`、不生成路由只贡献 perms。
- 分页：query `page`（从 1 起）、`size`、可选 `keyword`；响应 `data:{list,total}`。
- 删除：`DELETE ?id=x`（query 传参）。
- 时间字段输出字符串 `"yyyy-MM-dd HH:mm:ss"`。
- JSON 全部 camelCase（默认即是，不要动）。

---

## 阶段 1：清理 Demo + 实体 + 公共件

### 1.1 删除 Demo 文件（仅以下 7 个，其余不动）

```
src/PermissionManagerWebAPI.Domain/Orders/            （整个目录，4 个文件）
src/PermissionManagerWebAPI.Application/Orders/       （整个目录，2 个文件）
src/PermissionManagerWebAPI.WebApi/Controllers/DemoOrderController.cs
src/PermissionManagerWebAPI.WebApi/Controllers/IntegrationEventsController.cs
tests/PermissionManagerWebAPI.Tests/DemoOrderTests.cs
```

（IntegrationEventsController 引用了 Orders 里的事件类型，必须一起删。）

### 1.2 实体（Domain/Entities，普通 POCO）

`SysUser` 完整代码（其余 4 个按字段映射表照写）：

```csharp
using SqlSugar;

namespace PermissionManagerWebAPI.Domain.Entities;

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
```

字段映射表（所有实体统一：`id` long 主键自增；`crt_datetime`/`mod_datetime` DateTime，特性同上；**表名不带 schema 前缀**）：

| 实体 | 表 | 其余列 → 属性（类型） |
|---|---|---|
| SysRole | sys_role | name→Name(string)、code→Code(string)、remark→Remark(string) |
| SysMenu | sys_menu | parent_id→ParentId(long)、name→Name(string)、title→Title(string)、path→Path(string)、component→Component(string)、icon→Icon(string)、sort→Sort(int)、hidden→Hidden(bool)、type→Type(string)、perms→Perms(string) |
| SysUserRole | sys_user_role | user_id→UserId(long)、role_id→RoleId(long)。**复合主键无自增**：两列都 `IsPrimaryKey = true`，无 Id 属性，无审计列 |
| SysRoleMenu | sys_role_menu | role_id→RoleId(long)、menu_id→MenuId(long)。同上 |

### 1.3 公共件（Application/Common）

```csharp
namespace PermissionManagerWebAPI.Application.Common;

public class ApiResult
{
    public int Code { get; set; } = 200;
    public string Message { get; set; } = "操作成功";
    public object Data { get; set; }

    public static ApiResult Ok(object data = null, string message = "操作成功")
        => new() { Code = 200, Message = message, Data = data };

    public static ApiResult Fail(string message, int code = 500)
        => new() { Code = code, Message = message, Data = null };

    public static ApiResult Unauthorized(string message = "登录已过期，请重新登录")
        => new() { Code = 401, Message = message, Data = null };

    public static ApiResult Forbidden(string message = "没有操作权限")
        => new() { Code = 403, Message = message, Data = null };
}

public class PagedResult<T>
{
    public List<T> List { get; set; } = new();
    public int Total { get; set; }
}

public static class PasswordHasher
{
    // 与种子数据一致：SHA-256 小写 hex。禁止换算法。
    public static string Sha256Hex(string input)
        => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
               System.Text.Encoding.UTF8.GetBytes(input ?? ""))).ToLowerInvariant();
}
```

### 1.4 Program.cs 程序集锚点

`typeof(DemoOrderAppService).Assembly` 暂时改为 `typeof(Program).Assembly`（阶段 2 再改成 `typeof(AuthAppService).Assembly`），并删除 `using PermissionManagerWebAPI.Application.Orders;`。

### 1.5 验收

```powershell
dotnet build PermissionManagerWebAPI.sln   # 必须 0 错误
```

---

## 阶段 2：认证闭环（login / userinfo / menus / logout）

### 2.1 TokenService（WebApi/Security/TokenService.cs）

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CoreFrameWebAPI.Core;
using Microsoft.IdentityModel.Tokens;

namespace PermissionManagerWebAPI.WebApi.Security;

public interface ITokenService
{
    string Issue(long userId, string username, IEnumerable<string> roleCodes);
}

public class TokenService : ITokenService
{
    public string Issue(long userId, string username, IEnumerable<string> roleCodes)
    {
        var issuer = AppSetting.App("Audience", "Issuer");
        var audience = AppSetting.App("Audience", "Audience");
        var secret = AppSetting.App("Audience", "Secret");
        var minutes = int.TryParse(AppSetting.App("Audience", "Expiration"), out var m) && m > 0 ? m : 120;

        var claims = new List<Claim>
        {
            new("jti", Guid.NewGuid().ToString("N")),
            new("uid", userId.ToString()),
            new("unique_name", username),
        };
        claims.AddRange(roleCodes.Select(r => new Claim("role", r)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(minutes),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
```

### 2.2 黑名单中间件（WebApi/Security/TokenBlacklistMiddleware.cs）

```csharp
using Microsoft.Extensions.Caching.Memory;

namespace PermissionManagerWebAPI.WebApi.Security;

public class TokenBlacklistMiddleware
{
    public const string KeyPrefix = "jwt:blacklist:";
    private readonly RequestDelegate _next;

    public TokenBlacklistMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, IMemoryCache cache)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var jti = context.User.FindFirst("jti")?.Value;
            if (!string.IsNullOrEmpty(jti) && cache.TryGetValue(KeyPrefix + jti, out _))
            {
                context.Response.StatusCode = 401;
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsync("{\"code\":401,\"message\":\"登录已过期，请重新登录\",\"data\":null}");
                return;
            }
        }
        await _next(context);
    }
}
```

### 2.3 DTO（Application/Auth）

```csharp
namespace PermissionManagerWebAPI.Application.Auth;

public class LoginRequest
{
    public string Username { get; set; }
    public string Password { get; set; }
}

public class UserInfoDto
{
    public long Id { get; set; }
    public string Username { get; set; }
    public string Nickname { get; set; }
    public List<string> Roles { get; set; } = new();
}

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
    public List<MenuDto> Children { get; set; }   // button 节点为 null
}
```

### 2.4 AuthAppService（Application/Auth）

接口：

```csharp
public interface IAuthAppService
{
    // 校验失败返回 null
    Task<(Domain.Entities.SysUser User, List<string> RoleCodes)?> ValidateLoginAsync(string username, string password);
    // 用户不存在或停用返回 null
    Task<UserInfoDto> GetUserInfoAsync(long userId);
    Task<List<MenuDto>> GetMenusAsync(long userId);
}
```

实现要点（注入 `IDbContext<SysUser>`、`IDbContext<SysUserRole>`、`IDbContext<SysRole>`、`IDbContext<SysMenu>`、`IDbContext<SysRoleMenu>`）：

1. `ValidateLoginAsync`：按 username 查用户 → 不存在 / `Status != 1` / `PasswordHasher.Sha256Hex(password) != user.PasswordHash`（用 `StringComparison.OrdinalIgnoreCase`）→ 返回 null；否则查角色 codes 返回。
2. `GetUserInfoAsync`：查用户（不存在或停用→null）→ 查角色 codes → 组 UserInfoDto。
3. `GetMenusAsync`：
   - 取用户角色 id 集 → `sys_role_menu` 得 menuId 集 → 得 perms 集（menu.perms 非空）。
   - **perms 含 `*:*:*` → 查全量菜单**；否则只取 menuId 集内的菜单。
   - 组树（下面代码照抄）：

```csharp
private static List<MenuDto> BuildTree(List<SysMenu> rows)
{
    var nodes = rows.OrderBy(x => x.Sort).Select(x => new MenuDto
    {
        Id = x.Id, ParentId = x.ParentId, Name = x.Name, Title = x.Title,
        Path = x.Path, Component = x.Component, Icon = x.Icon,
        Sort = x.Sort, Hidden = x.Hidden, Type = x.Type, Perms = x.Perms,
        Children = x.Type == "button" ? null : new List<MenuDto>()
    }).ToList();

    var byId = nodes.ToDictionary(n => n.Id);
    var roots = new List<MenuDto>();
    foreach (var n in nodes)
    {
        // 父节点不在可见集合里的，按根节点处理，避免菜单丢失
        if (n.ParentId != 0 && byId.TryGetValue(n.ParentId, out var parent) && parent.Type != "button")
            parent.Children.Add(n);
        else
            roots.Add(n);
    }
    return roots;   // 同级顺序已由 OrderBy(Sort) 保证
}
```

### 2.5 AuthController（WebApi/Controllers）

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using PermissionManagerWebAPI.Application.Auth;
using PermissionManagerWebAPI.Application.Common;
using PermissionManagerWebAPI.WebApi.Security;

namespace PermissionManagerWebAPI.WebApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthAppService _auth;
    private readonly ITokenService _token;
    private readonly IMemoryCache _cache;

    public AuthController(IAuthAppService auth, ITokenService token, IMemoryCache cache)
    {
        _auth = auth; _token = token; _cache = cache;
    }

    private long Uid => long.Parse(User.FindFirst("uid")!.Value);

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        if (string.IsNullOrWhiteSpace(req?.Username) || string.IsNullOrWhiteSpace(req?.Password))
            return Ok(ApiResult.Fail("用户名和密码不能为空"));

        var valid = await _auth.ValidateLoginAsync(req.Username.Trim(), req.Password);
        if (valid == null)
            return Ok(ApiResult.Fail("用户名或密码错误"));

        var token = _token.Issue(valid.Value.User.Id, valid.Value.User.Username, valid.Value.RoleCodes);
        return Ok(ApiResult.Ok(new { token }, "登录成功"));
    }

    [HttpGet("userinfo")]
    [Authorize]
    public async Task<IActionResult> UserInfo()
    {
        var info = await _auth.GetUserInfoAsync(Uid);
        return Ok(info == null ? ApiResult.Unauthorized() : ApiResult.Ok(info));
    }

    [HttpGet("menus")]
    [Authorize]
    public async Task<IActionResult> Menus()
        => Ok(ApiResult.Ok(await _auth.GetMenusAsync(Uid)));

    [HttpPost("logout")]
    [Authorize]
    public IActionResult Logout()
    {
        var jti = User.FindFirst("jti")?.Value;
        var expStr = User.FindFirst("exp")?.Value;
        if (!string.IsNullOrEmpty(jti) && long.TryParse(expStr, out var exp))
        {
            var remaining = DateTimeOffset.FromUnixTimeSeconds(exp) - DateTimeOffset.UtcNow;
            _cache.Set(TokenBlacklistMiddleware.KeyPrefix + jti, true,
                remaining > TimeSpan.Zero ? remaining : TimeSpan.FromSeconds(1));
        }
        return Ok(ApiResult.Ok(null, "退出成功"));
    }
}
```

### 2.6 Program.cs 最终形态（整文件替换，顺序不得调整）

```csharp
using Autofac;
using Autofac.Extensions.DependencyInjection;
using CoreFrameWebAPI.Abstractions;
using CoreFrameWebAPI.AspNetCore;
using CoreFrameWebAPI.Core;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using PermissionManagerWebAPI.Application.Auth;
using PermissionManagerWebAPI.WebApi.Security;

var builder = WebApplication.CreateBuilder(args);

// ① 配置必须最先注入
builder.Services.AddSingleton(new AppSetting(builder.Configuration));

builder.Services.AddEndpointsApiExplorer();
builder.AddFrameJwt();
builder.Services.AddFrameAuthorization();
builder.Services.AddFrameSwagger();
builder.Services.AddFrameSqlSugar();
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddControllers();
builder.Services.AddFrameEventBus(builder.Configuration);
builder.Services.AddFrameHttpClients(builder.Configuration);
builder.Services.AddSingleton<ITokenService, TokenService>();   // WebApi 程序集，手动注册

// ② 补 JWT：claim 不改名 + 401 响应体按契约外壳
builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters.NameClaimType = "unique_name";
    options.TokenValidationParameters.RoleClaimType = "role";
    options.Events.OnChallenge = async context =>
    {
        context.HandleResponse();
        context.Response.StatusCode = 401;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync("{\"code\":401,\"message\":\"登录已过期，请重新登录\",\"data\":null}");
    };
});

// ③ 业务程序集锚点
builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
builder.Host.ConfigureContainer<ContainerBuilder>(container =>
    container.RegisterModule(new AutofacModuleRegister(typeof(AuthAppService).Assembly)));

var app = builder.Build();

app.UseRouting();
app.UseStaticHttpContexts();
if (app.Environment.IsDevelopment())
{
    app.UseFrameSwagger();
}

app.UseAuthentication();
app.UseMiddleware<TokenBlacklistMiddleware>();   // 必须在 UseAuthentication 之后
app.UseAuthorization();
app.MapControllers();
app.Run();
```

### 2.7 验收（先启动服务，另开终端执行）

```powershell
# 1 登录成功 → code=200，data.token 非空
$r = Invoke-RestMethod -Method Post -Uri http://localhost:19103/api/auth/login -ContentType 'application/json' -Body '{"username":"admin","password":"123456"}'
$r | ConvertTo-Json -Depth 5
$H = @{ Authorization = "Bearer $($r.data.token)" }

# 2 密码错误 → code=500，message=用户名或密码错误
Invoke-RestMethod -Method Post -Uri http://localhost:19103/api/auth/login -ContentType 'application/json' -Body '{"username":"admin","password":"wrong"}' | ConvertTo-Json

# 3 userinfo → roles=["admin"]，无 perms 字段
Invoke-RestMethod -Uri http://localhost:19103/api/auth/userinfo -Headers $H | ConvertTo-Json -Depth 5

# 4 admin 菜单 → 根节点 System(1) + SuperAdminWildcard(999)，System 下 3 个 menu 各带 3 个 button
Invoke-RestMethod -Uri http://localhost:19103/api/auth/menus -Headers $H | ConvertTo-Json -Depth 10

# 5 user 登录 → 菜单只有 System(1)→SystemUser(10)，无 button
$u = Invoke-RestMethod -Method Post -Uri http://localhost:19103/api/auth/login -ContentType 'application/json' -Body '{"username":"user","password":"123456"}'
Invoke-RestMethod -Uri http://localhost:19103/api/auth/menus -Headers @{ Authorization = "Bearer $($u.data.token)" } | ConvertTo-Json -Depth 10

# 6 无 token → HTTP 401（Invoke-RestMethod 抛异常即正确）
Invoke-RestMethod -Uri http://localhost:19103/api/auth/userinfo

# 7 登出后旧 token → HTTP 401
Invoke-RestMethod -Method Post -Uri http://localhost:19103/api/auth/logout -Headers $H | ConvertTo-Json
Invoke-RestMethod -Uri http://localhost:19103/api/auth/userinfo -Headers $H
```

---

## 阶段 3：权限校验器 + 用户管理

### 3.1 PermissionChecker（Application/Permissions）

```csharp
using CoreFrameWebAPI.Abstractions;
using PermissionManagerWebAPI.Domain.Entities;

namespace PermissionManagerWebAPI.Application.Permissions;

public interface IPermissionChecker
{
    Task<HashSet<string>> GetPermsAsync(long userId);
}

public class PermissionChecker : IPermissionChecker
{
    private readonly IDbContext<SysUserRole> _userRole;
    private readonly IDbContext<SysRoleMenu> _roleMenu;
    private readonly IDbContext<SysMenu> _menu;

    public PermissionChecker(IDbContext<SysUserRole> userRole, IDbContext<SysRoleMenu> roleMenu, IDbContext<SysMenu> menu)
    {
        _userRole = userRole; _roleMenu = roleMenu; _menu = menu;
    }

    public async Task<HashSet<string>> GetPermsAsync(long userId)
    {
        var roleIds = (await _userRole.Query(x => x.UserId == userId)).Select(x => x.RoleId).Distinct().ToList();
        if (roleIds.Count == 0) return new HashSet<string>();
        var menuIds = (await _roleMenu.Query(x => roleIds.Contains(x.RoleId))).Select(x => x.MenuId).Distinct().ToList();
        if (menuIds.Count == 0) return new HashSet<string>();
        var perms = (await _menu.Query(x => menuIds.Contains(x.Id) && x.Perms != ""))
                    .Select(x => x.Perms).ToHashSet();
        return perms;
    }
}
```

### 3.2 控制器权限检查模式（所有 system 控制器统一照抄）

```csharp
private async Task<ApiResult> DenyIfNoPermAsync(string perm)
{
    var uid = long.Parse(User.FindFirst("uid")!.Value);
    var perms = await _permChecker.GetPermsAsync(uid);
    return perms.Contains("*:*:*") || perms.Contains(perm) ? null : ApiResult.Forbidden();
}

// action 内第一行：
var denied = await DenyIfNoPermAsync("system:user:add");
if (denied != null) return Ok(denied);
```

**权限要求矩阵（不得增减）**：

| 端点 | 要求 |
|---|---|
| 所有 GET list | 仅登录（`[Authorize]`），不查 perms（common 用户要能看列表页） |
| POST /system/user | `system:user:add` |
| PUT /system/user | `system:user:edit` |
| DELETE /system/user | `system:user:delete` |
| POST/PUT/DELETE /system/role | `system:role:add` / `edit` / `delete` |
| POST/PUT/DELETE /system/menu | `system:menu:add` / `edit` / `delete` |

### 3.3 UserDto（Application/SystemManage）

```csharp
namespace PermissionManagerWebAPI.Application.SystemManage;

public class UserDto
{
    public long Id { get; set; }
    public string Username { get; set; }
    public string Nickname { get; set; }
    public string Phone { get; set; }
    public string Email { get; set; }
    public short? Status { get; set; }          // null = 未传，不更新
    public List<long> RoleIds { get; set; }     // null = 未传，不动关联
    public string CreatedAt { get; set; }       // 输出 "yyyy-MM-dd HH:mm:ss"
    public string Password { get; set; }        // 仅入参用；输出一律置 null
}
```

### 3.4 IUserAppService / UserAppService（完整模板，角色/菜单照此套路）

```csharp
public interface IUserAppService
{
    Task<ApiResult> GetList(int page, int size, string keyword);
    Task<ApiResult> Create(UserDto dto);
    Task<ApiResult> Update(UserDto dto);
    Task<ApiResult> Delete(long id);
}
```

实现（注入 `IDbContext<SysUser>`、`IDbContext<SysUserRole>`、`IUnitOfWork`）：

```csharp
public async Task<ApiResult> GetList(int page, int size, string keyword)
{
    page = page < 1 ? 1 : page;
    size = size is < 1 or > 200 ? 10 : size;
    var total = new RefAsync<int>();
    var rows = await _dal.Db.Queryable<SysUser>()
        .WhereIF(!string.IsNullOrWhiteSpace(keyword),
                 x => x.Username.Contains(keyword) || x.Nickname.Contains(keyword))
        .OrderBy(x => x.Id)
        .ToPageListAsync(page, size, total);

    var ids = rows.Select(x => x.Id).ToList();
    var relations = await _userRoleDal.Query(x => ids.Contains(x.UserId));

    var list = rows.Select(x => new UserDto
    {
        Id = x.Id, Username = x.Username, Nickname = x.Nickname,
        Phone = x.Phone, Email = x.Email, Status = x.Status,
        CreatedAt = x.CrtDatetime.ToString("yyyy-MM-dd HH:mm:ss"),
        RoleIds = relations.Where(r => r.UserId == x.Id).Select(r => r.RoleId).ToList(),
        Password = null
    }).ToList();

    return ApiResult.Ok(new PagedResult<UserDto> { List = list, Total = total.Value });
}

public async Task<ApiResult> Create(UserDto dto)
{
    if (string.IsNullOrWhiteSpace(dto?.Username)) return ApiResult.Fail("用户名不能为空");
    if ((await _dal.Query(x => x.Username == dto.Username)).Count > 0)
        return ApiResult.Fail("用户名已存在");

    var entity = new SysUser
    {
        Username = dto.Username.Trim(),
        PasswordHash = PasswordHasher.Sha256Hex(string.IsNullOrEmpty(dto.Password) ? "123456" : dto.Password),
        Nickname = dto.Nickname ?? "", Phone = dto.Phone ?? "", Email = dto.Email ?? "",
        Status = dto.Status ?? 1,
        CrtDatetime = DateTime.Now, ModDatetime = DateTime.Now
    };

    _unitOfWork.BeginTran();
    try
    {
        // IsIdentity 主键必须用 ExecuteReturnBigIdentityAsync 拿新 id
        entity.Id = await _dal.Db.Insertable(entity).ExecuteReturnBigIdentityAsync();
        if (dto.RoleIds is { Count: > 0 })
            await _userRoleDal.Db.Insertable(
                dto.RoleIds.Distinct().Select(r => new SysUserRole { UserId = entity.Id, RoleId = r }).ToList()
            ).ExecuteCommandAsync();
        _unitOfWork.CommitTran();
        return ApiResult.Ok(null, "新增成功");
    }
    catch (Exception ex)
    {
        _unitOfWork.RollbackTran();
        return ApiResult.Fail(ex.Message);
    }
}

public async Task<ApiResult> Update(UserDto dto)
{
    if (dto == null || dto.Id <= 0) return ApiResult.Fail("缺少用户id");
    var entity = (await _dal.Query(x => x.Id == dto.Id)).FirstOrDefault();
    if (entity == null) return ApiResult.Fail("用户不存在");

    if (!string.IsNullOrWhiteSpace(dto.Username) && dto.Username != entity.Username)
    {
        if ((await _dal.Query(x => x.Username == dto.Username && x.Id != dto.Id)).Count > 0)
            return ApiResult.Fail("用户名已存在");
        entity.Username = dto.Username.Trim();
    }
    // Partial 语义：只覆盖传了的字段
    if (dto.Nickname != null) entity.Nickname = dto.Nickname;
    if (dto.Phone != null) entity.Phone = dto.Phone;
    if (dto.Email != null) entity.Email = dto.Email;
    if (dto.Status.HasValue) entity.Status = dto.Status.Value;
    if (!string.IsNullOrEmpty(dto.Password)) entity.PasswordHash = PasswordHasher.Sha256Hex(dto.Password);
    entity.ModDatetime = DateTime.Now;

    _unitOfWork.BeginTran();
    try
    {
        await _dal.Update(entity);
        if (dto.RoleIds != null)   // 传了才重建关联（先删后插）
        {
            await _userRoleDal.Delete(x => x.UserId == dto.Id);
            if (dto.RoleIds.Count > 0)
                await _userRoleDal.Db.Insertable(
                    dto.RoleIds.Distinct().Select(r => new SysUserRole { UserId = dto.Id, RoleId = r }).ToList()
                ).ExecuteCommandAsync();
        }
        _unitOfWork.CommitTran();
        return ApiResult.Ok(null, "修改成功");
    }
    catch (Exception ex)
    {
        _unitOfWork.RollbackTran();
        return ApiResult.Fail(ex.Message);
    }
}

public async Task<ApiResult> Delete(long id)
{
    if (id == 1) return ApiResult.Fail("不能删除内置管理员账号");
    if (!await _dal.Delete(x => x.Id == id)) return ApiResult.Fail("用户不存在");
    return ApiResult.Ok(null, "删除成功");   // sys_user_role 由外键级联删除
}
```

### 3.5 SystemUserController

```csharp
[ApiController]
[Route("api/system/user")]
[Authorize]
public class SystemUserController : ControllerBase
{
    private readonly IUserAppService _svc;
    private readonly IPermissionChecker _permChecker;
    // 构造注入两者；DenyIfNoPermAsync 见 3.2

    [HttpGet("list")]
    public async Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int size = 10, [FromQuery] string keyword = null)
        => Ok(await _svc.GetList(page, size, keyword));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] UserDto dto)
    {
        var denied = await DenyIfNoPermAsync("system:user:add");
        if (denied != null) return Ok(denied);
        return Ok(await _svc.Create(dto));
    }

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] UserDto dto)
    {
        var denied = await DenyIfNoPermAsync("system:user:edit");
        if (denied != null) return Ok(denied);
        return Ok(await _svc.Update(dto));
    }

    [HttpDelete]
    public async Task<IActionResult> Delete([FromQuery] long id)
    {
        var denied = await DenyIfNoPermAsync("system:user:delete");
        if (denied != null) return Ok(denied);
        return Ok(await _svc.Delete(id));
    }
}
```

### 3.6 验收

```powershell
# admin 登录拿 $H（同阶段 2）
# 1 列表 → data.list 2 条、total=2，含 roleIds/createdAt，无密码
Invoke-RestMethod -Uri 'http://localhost:19103/api/system/user/list?page=1&size=10' -Headers $H | ConvertTo-Json -Depth 5
# 2 keyword 过滤 → total=1
Invoke-RestMethod -Uri 'http://localhost:19103/api/system/user/list?page=1&size=10&keyword=admin' -Headers $H | ConvertTo-Json -Depth 5
# 3 新增 tester → 新增成功；重复用户名 → 用户名已存在
Invoke-RestMethod -Method Post -Uri http://localhost:19103/api/system/user -Headers $H -ContentType 'application/json' -Body '{"username":"tester","nickname":"测试","roleIds":[2],"password":"123456"}' | ConvertTo-Json
# 4 修改 tester 昵称（先查列表拿 id）→ 修改成功，再查确认 nickname 变了、roleIds 未丢
# 5 user 账号登录 → POST 新增返回 code=403；GET list 正常
# 6 删除 tester → 删除成功；删除 id=1 → code=500 不能删除内置管理员账号
```

---

## 阶段 4：角色管理（照阶段 3 模板）

### 4.1 RoleDto

```csharp
public class RoleDto
{
    public long Id { get; set; }
    public string Name { get; set; }
    public string Code { get; set; }
    public string Remark { get; set; }
    public List<long> MenuIds { get; set; }   // null = 未传，不动关联
}
```

### 4.2 与用户模板的差异点（其余照抄）

1. 路由 `api/system/role`； perms 前缀 `system:role:*`。
2. list keyword 匹配 `Name.Contains || Code.Contains`；输出 RoleDto 含 MenuIds（查 `sys_role_menu`）。
3. Create：`Code` 必填且唯一，重复 → `Fail("角色编码已存在")`；Name 必填。插入角色拿 id 后写 `sys_role_menu`（MenuIds 可为空）。
4. Update：code 改重校验排除自身；MenuIds 传了才先删后插。
5. Delete：`id == 1` → `Fail("不能删除内置管理员角色")`；`sys_user_role`/`sys_role_menu` 外键级联。

### 4.3 验收

```powershell
# 1 list → 2 条，admin 角色 menuIds 14 个、common 2 个
# 2 新增 role {name:"审计",code:"auditor",menuIds:[1,10]} → 成功；code 重复 → 角色编码已存在
# 3 PUT 改 menuIds 为 [1,10,101] → 再查确认 3 个
# 4 给 tester 授 auditor 角色后登录 → menus 含 SystemUserAdd 按钮
# 5 删除 auditor → 成功；删除 id=1 → 500
```

---

## 阶段 5：菜单管理

### 5.1 接口

```csharp
public interface IMenuAppService
{
    Task<ApiResult> GetTree();              // 全量树，不做角色过滤（管理页用）
    Task<ApiResult> Create(MenuDto dto);
    Task<ApiResult> Update(MenuDto dto);
    Task<ApiResult> Delete(long id);
}
```

复用 `MenuDto`（Application/Auth）。路由 `api/system/menu`；perms 前缀 `system:menu:*`。

### 5.2 业务规则

1. `GetTree`：查全量 → 用阶段 2 的 `BuildTree`（把它移到 `Application/Common/MenuTreeBuilder.cs` 静态类，两处共用）。
2. Create 校验：
   - `Name` 必填、全局唯一（重复 → `Fail("菜单名称已存在")`）；`Title` 必填；`Type` 必须是 dir/menu/button。
   - `ParentId != 0` 时父节点必须存在且不是 button。
   - `Type == "button"`：强制 `Path/Component/Icon = ""`、`Hidden = true`、`Perms` 必填。
   - `Type == "dir"`：`Component` 缺省补 `"ParentView"`。
3. Update：Partial 语义（string null 不覆盖、Sort/Hidden 用可空包装或按传入值覆盖——**MenuDto 的 Sort/Hidden 是非可空，Update 时一律以 dto 传入值覆盖**，前端菜单表单是全量提交）；Name 改重校验排除自身。
4. Delete：**递归删除所有子孙**（`sys_role_menu` 外键级联）：

```csharp
public async Task<ApiResult> Delete(long id)
{
    var all = await _dal.Query();
    if (all.All(x => x.Id != id)) return ApiResult.Fail("菜单不存在");

    var ids = new List<long> { id };
    var queue = new Queue<long>();
    queue.Enqueue(id);
    while (queue.Count > 0)
    {
        var pid = queue.Dequeue();
        foreach (var child in all.Where(x => x.ParentId == pid))
        {
            ids.Add(child.Id);
            queue.Enqueue(child.Id);
        }
    }

    _unitOfWork.BeginTran();
    try
    {
        await _dal.Delete(x => ids.Contains(x.Id));
        _unitOfWork.CommitTran();
        return ApiResult.Ok(null, "删除成功");
    }
    catch (Exception ex)
    {
        _unitOfWork.RollbackTran();
        return ApiResult.Fail(ex.Message);
    }
}
```

### 5.3 验收

```powershell
# 1 GET list → 全量树（含 999），与种子一致
# 2 新增 dir {parentId:0,name:"Report",title:"报表",path:"/report",type:"dir"} → 成功，component 自动 ParentView
# 3 新增 menu 挂 Report 下、再新增 button 挂 menu 下（perms:"report:view:export"）→ 成功
# 4 name 重复 → 菜单名称已存在；button 缺 perms → 500
# 5 删除 Report → 其 menu/button 子孙一起消失（查 list 确认）
# 6 admin 的 /auth/menus 仍含 999 通配（超管全量下发不受影响）
```

---

## 阶段 6：前端切换 + 端到端验收

### 6.1 前端仅改两处

1. `C:\Achong\Project-Main\GitHub\VueUI\.env.development`：`VITE_APP_MOCK=true` → `VITE_APP_MOCK=false`
2. `C:\Achong\Project-Main\GitHub\VueUI\vite.config.ts`：proxy `'/api'` 的 `target: 'http://localhost:5000'` → `target: 'http://localhost:19103'`

然后 `npm run dev`（前端 5173）。后端保持运行。

### 6.2 端到端验收清单（浏览器逐项勾）

- [ ] admin/123456 登录 → localStorage 出现 `VueUI-Token`，进入首页
- [ ] 侧边栏显示 系统管理 → 用户/角色/菜单 三个页面
- [ ] 刷新页面 → 路由恢复、菜单正常（守卫重拉 userinfo+menus）
- [ ] 用户管理页：新增/编辑/删除按钮可见可用；新增用户后列表刷新可见
- [ ] 角色管理页：给角色勾菜单保存后，对应用户重新登录菜单变化
- [ ] 菜单管理页：全量树显示（含按钮节点）
- [ ] user/123456 登录 → 只见 用户管理 页，**所有操作按钮不渲染**（v-hasPerm）
- [ ] user 直接调 POST /api/system/user（curl 带 token）→ code 403（后端独立鉴权生效）
- [ ] 登出 → 回登录页；旧 token 调接口 → 401
- [ ] 手改 localStorage token 为垃圾值 → 刷新 → 整页回登录页

### 6.3 收尾

- `dotnet build` 0 错误 0 警告。
- 删除 `tests` 之外无用的临时脚本（如有）。
- 不提交 git（由用户决定）。

---

## 7. 已知坑速查（执行中随时对照）

| 坑 | 对策 |
|---|---|
| **PG 实例默认 `client_encoding=GBK`，Npgsql 按 GBK 解码 UTF-8 字节，读中文字段抛 `Unable to translate bytes [B3]...`，SqlSugar 表现为 "Nickname bind error"** | 连接串必须带 **`;Client Encoding=UTF8`**（appsettings.json 的 DBS[0].Connection 已配置）。`Encoding=UTF8`、`ALTER DATABASE SET client_encoding` 均无效 |
| 框架 `JwtExt` 的 `OnAuthenticationFailed` 会对畸形 token 二次解析并抛异常 → 500 | 在自己的 `PostConfigure<JwtBearerOptions>` 里覆盖为 `context.NoResult()`，由 OnChallenge 统一回 401 |
| nuget.org 只有框架 1.0.0 | 用本地源 coreframe-local（已配好），禁止降版本 |
| psql 跑 SQL 报 GBK 编码错 | 先 `$env:PGCLIENTENCODING='UTF8'`（本期不需要跑 SQL） |
| 框架 `JwtHelper` 过期硬编码 3600s | 不用它，用自写 TokenService |
| 框架 `PermissionHandler` 是空壳 | 不用 `"Permission"` 策略，用 `[Authorize]` + PermissionChecker |
| `IDbContext.Insert` 拿不到自增 id | 用 `_dal.Db.Insertable(e).ExecuteReturnBigIdentityAsync()` |
| claim 被默认映射改名 | Program.cs 已设 `MapInboundClaims=false`；取 `uid`/`jti`/`exp` 原始名 |
| 实体表名带 schema | 一律不带前缀（库是 public） |
| 密码哈希 | SHA-256 小写 hex，与种子一致；输出 DTO 永远不带密码/哈希 |
| 菜单 name 重复 | 前端 addRoute 会覆盖，后端必须唯一校验 |
| 普通用户菜单树为空 | 种子已给 common 授父目录 System(1)；BuildTree 对孤儿节点按根处理兜底 |
| 时间序列化 | DTO 里转 `"yyyy-MM-dd HH:mm:ss"` 字符串，不输出 DateTime |
| 分页 total | `RefAsync<int>` + `ToPageListAsync(page,size,total)`，取 `total.Value` |
| 删除关联表 | 靠外键级联，不要手动删 sys_user_role/sys_role_menu（重建关联的先删后插除外） |
| 401 语义 | 仅 JWT 失败/黑名单返回 HTTP 401；业务失败 HTTP 200 + code 500/403 |

## 8. 完成定义

16 个端点全部实现且通过各阶段验收 + §6.2 清单全勾 + 编译零错误零警告 + 未触碰 §0 禁止事项。