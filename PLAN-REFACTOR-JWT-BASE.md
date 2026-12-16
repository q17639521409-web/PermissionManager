# 重构计划：JWT 签发能力下沉框架 + 控制器基类去重

> 目标（两件事，行为零变化）：
> 1. **CoreFrame 框架**：给 `JwtHelper` 增加可配置签发重载（过期时间、唯一 jti、uid/用户名/角色 claim、自定义 claim），旧 `IssueJwt` 一行不动；版本号升到 **1.2.0**。
> 2. **PermissionManager**：从 nuget.org 升级到 1.2.0，`TokenService` 改为委托框架新 API（保留 `ITokenService` 外壳，控制器无感）；抽取控制器基类，消除 `CurrentUserId` / `DenyIfNoPermAsync` 重复代码。
>
> **协作顺序（用户确认）**：助手完成框架源码改动 + 框架测试（**不本地 pack**）→ 用户自行提交/推送并在 GitHub Actions 发布 1.2.0 到 nuget.org → 用户确认发布成功后，助手再执行 B/C/D（PM 升级、基类重构、45 项回归）。
>
> **⚠️ 实际执行更新（2026-12-16，详见第 10 节）**：框架代码已推送（commit `bc67731`）且 Actions 运行成功，但 nuget.org 暂查不到 1.2.0。经用户确认「本地打包先跑通」，已用同源码在本机 pack 1.2.0 并完成 PM 全部接入与回归；云端上架问题仍需按第 10.4 节排查。

---

## 0. 已核实事实（不要重新摸索）

### 框架侧（`C:\Achong\M\Project\GitHub\CoreFrame\CoreFrameWebAPI`）

- `src/CoreFrameWebAPI.AspNetCore/Security/JwtHelper.cs`：
  - 旧 `IssueJwt(TokenModelJwt)` 过期硬编码 `3600` 秒；`TokenModelJwt.PastDueTime` 定义了但**没被读取**；`jti` 塞的是 `Uid`；role 用长 URI claim；无用户名 claim。
  - 旧 `SerializeJwt` 读长 role claim 与 `expiration` 字符串 claim，**保持不动**。
- 签名参数来源：`AppSetting.App("Audience","Issuer"/"Audience"/"Secret")`；HS256；`AppSetting` 实例构造 `new AppSetting(IConfiguration)` 会给**静态** Configuration 赋值。
- 版本：根 `Directory.Build.props` 的 `<Version>1.1.0</Version>`，`PackageOutputPath=$(MSBuildThisFileDirectory)artifacts`；当前 artifacts 有 1.0.0/1.1.0 三个 nupkg。
- 测试：`tests/CoreFrameWebAPI.Tests`（net9.0 + xunit + ProjectReference AspNetCore），现有 ValueObject/EventBus/UoW 等测试。
- 打包：三个包分别在 `src/CoreFrameWebAPI.{Abstractions,Core,AspNetCore}`；**逐个 pack 最稳**（避免把 samples 打进去）。

### 业务侧（`C:\Achong\M\Project\GitHub\PermissionManager`）

- 版本集中在 `Directory.Packages.props`：`<CoreFrameWebAPIVersion>1.1.0</CoreFrameWebAPIVersion>`，WebApi 引 `CoreFrameWebAPI.AspNetCore`、Application 引 `CoreFrameWebAPI.Abstractions`（Core 传递可用）。
- `nuget.config` 本地源已指向 `C:\Achong\M\Project\GitHub\CoreFrame\CoreFrameWebAPI\artifacts`。
- `WebApi/Security/TokenService.cs`：自签 JWT，claim 为 `jti=Guid("N")`、`uid`、`unique_name`、多个同名 `role`；过期读 `Audience:Expiration`（分钟，默认 120）；iss/aud/key 同源。`ITokenService` 仅 `Issue(...)`，`AuthController` 注入、`Program.cs` 注册单例。
- `WebApi/Controllers/`：
  - `SystemUser/Role/MenuController` 三个结构同构：类级 `[ApiController][Route][Authorize]`，各有 `_permChecker`、`CurrentUserId`、`DenyIfNoPermAsync(perm)`；路由分别 `api/system/user|role|menu`。
  - `AuthController` 特殊：类上**无** `[Authorize]`（login 匿名），仅 action 级 `[Authorize]`；有自己的 `CurrentUserId`，**没有** PermissionChecker。
- `PermissionChecker.GetPermsAsync(long uid)` 返回 `Task<HashSet<string>>`；超管通配 `*:*:*`；`ApiResult.Forbidden()` 为 code=403 外壳。
- 回归脚本：`%TEMP%\pm_regression.ps1`（45 项断言）。若临时文件丢失，按 `PLAN-SQLITE.md` 第 4 节重建。
- 服务当前可能仍以后台进程跑在 19103；重构后需停旧进程再重启。

---

## 1. 边界（禁止事项）

1. **禁止修改旧 `JwtHelper.IssueJwt` / `TokenModelJwt` / `SerializeJwt` 的行为与签名**，新能力全部以新增类、新增方法提供，保证 1.2.0 对旧引用方二进制/源码兼容。
2. 禁止改 VueUI、数据库脚本、端口、`Audience` 配置值、JWT claim 名称与过期语义（120 分钟）。
3. 禁止改任何控制器的路由、HTTP 方法、action 签名、请求/响应 DTO 与鉴权 perm 字符串；本次只做"继承去重"，diff 不得出现业务分支变化。
4. 禁止升级/新增其他 NuGet 包；框架测试不新增依赖（签发核心方法显式传参，不依赖静态配置）。
5. 禁止覆盖 artifacts 里的 1.1.0 包；新版本号统一 **1.2.0**。
6. 不自动 git commit；两个仓库的提交由用户审阅后自行决定。
7. 框架只允许动：`Directory.Build.props`（版本）、`Security/` 下新增文件与 `JwtHelper.cs`（仅追加方法）、`tests/` 新增测试。

---

## 2. 阶段 A：框架新增可配置签发 API（CoreFrame）

### A1. 新增 `src/CoreFrameWebAPI.AspNetCore/Security/JwtIssueOptions.cs`

```csharp
using System.Collections.Generic;

namespace CoreFrameWebAPI.AspNetCore;

/// <summary>
/// 可配置的 JWT 签发参数。区别于旧 TokenModelJwt：
/// 支持唯一 jti、用户名/uid/角色 claim 名定制、自定义 claim 与显式有效期。
/// </summary>
public class JwtIssueOptions
{
    /// <summary>用户 id（写入 <see cref="UidClaimType"/>），必填。</summary>
    public string Uid { get; set; }

    /// <summary>用户名（写入 <see cref="UserNameClaimType"/>）。</summary>
    public string UserName { get; set; }

    /// <summary>角色编码集合，每个角色写一条同名 <see cref="RoleClaimType"/> claim。</summary>
    public IEnumerable<string> Roles { get; set; } = System.Array.Empty<string>();

    /// <summary>有效期；为 null 时使用签名设置中的默认有效期，再缺省 120 分钟。</summary>
    public TimeSpan? Lifetime { get; set; }

    /// <summary>jti；为 null/空时自动生成 32 位无连字符 Guid。</summary>
    public string Jti { get; set; }

    public string UidClaimType { get; set; } = "uid";
    public string UserNameClaimType { get; set; } = "unique_name";
    public string RoleClaimType { get; set; } = "role";

    /// <summary>额外 claim（值统一按字符串写入）。</summary>
    public IDictionary<string, string> ExtraClaims { get; set; }
}
```

### A2. 新增 `src/CoreFrameWebAPI.AspNetCore/Security/JwtSigningSettings.cs`

```csharp
using CoreFrameWebAPI.Core;

namespace CoreFrameWebAPI.AspNetCore;

/// <summary>JWT 签发参数（issuer/audience/key/默认有效期）。可显式构造以便单元测试。</summary>
public class JwtSigningSettings
{
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    public string Secret { get; set; } = "";

    /// <summary>默认有效期；null 时由签发方法兜底 120 分钟。</summary>
    public TimeSpan? DefaultLifetime { get; set; }

    /// <summary>从 AppSetting 的 Audience 节读取；Expiration 按"分钟"解析（与业务侧既有约定一致）。</summary>
    public static JwtSigningSettings FromAppSetting()
    {
        var minutes = int.TryParse(AppSetting.App("Audience", "Expiration"), out var m) && m > 0 ? m : 120;
        return new JwtSigningSettings
        {
            Issuer = AppSetting.App("Audience", "Issuer"),
            Audience = AppSetting.App("Audience", "Audience"),
            Secret = AppSetting.App("Audience", "Secret"),
            DefaultLifetime = TimeSpan.FromMinutes(minutes)
        };
    }
}
```

### A3. 在 `JwtHelper.cs` 中**追加**两个静态方法（旧方法不动）

```csharp
/// <summary>
/// 可配置签发：参数取自 AppSetting（Audience 节）。
/// 过期优先级：<paramref name="options"/>.<see cref="JwtIssueOptions.Lifetime"/>
/// &gt; Audience:Expiration（分钟）&gt; 120 分钟。
/// </summary>
public static string IssueToken(JwtIssueOptions options)
    => IssueToken(JwtSigningSettings.FromAppSetting(), options);

/// <summary>可配置签发：显式传入签名参数（便于测试与多租户/多密钥场景）。</summary>
public static string IssueToken(JwtSigningSettings settings, JwtIssueOptions options)
{
    if (settings == null) throw new ArgumentNullException(nameof(settings));
    if (options == null) throw new ArgumentNullException(nameof(options));
    if (string.IsNullOrWhiteSpace(settings.Secret))
        throw new InvalidOperationException("JWT Secret 未配置（Audience:Secret）");
    if (string.IsNullOrWhiteSpace(options.Uid))
        throw new ArgumentException("Uid 不能为空", nameof(options));

    var lifetime = options.Lifetime
        ?? settings.DefaultLifetime
        ?? TimeSpan.FromMinutes(120);

    var claims = new List<Claim>
    {
        new Claim("jti", string.IsNullOrWhiteSpace(options.Jti)
            ? Guid.NewGuid().ToString("N")
            : options.Jti),
        new Claim(options.UidClaimType, options.Uid),
        new Claim(options.UserNameClaimType, options.UserName ?? "")
    };

    foreach (var role in (options.Roles ?? Enumerable.Empty<string>())
                 .Where(x => !string.IsNullOrWhiteSpace(x)))
    {
        claims.Add(new Claim(options.RoleClaimType, role));
    }

    if (options.ExtraClaims != null)
    {
        foreach (var kv in options.ExtraClaims)
        {
            claims.Add(new Claim(kv.Key, kv.Value ?? ""));
        }
    }

    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Secret));
    var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    var now = DateTime.UtcNow;

    var token = new JwtSecurityToken(
        issuer: settings.Issuer,
        audience: settings.Audience,
        claims: claims,
        notBefore: now,
        expires: now.Add(lifetime),
        signingCredentials: creds);

    return new JwtSecurityTokenHandler().WriteToken(token);
}
```

> 说明：claim 类型直接用短名（`jti/uid/unique_name/role`）。`JwtSecurityTokenHandler` 出站映射只转换框架长 URI claim，短名原样输出——与 PermissionManager 现网 token 一致，由 A5 测试锁定。

### A4. 新增测试 `tests/CoreFrameWebAPI.Tests/JwtTokenFactoryTests.cs`

用固定 `JwtSigningSettings`（Secret ≥ 32 字符）签发，用 `JwtSecurityTokenHandler` + `TokenValidationParameters` 验签并断言：

1. payload 含 `uid=7`、`unique_name=alice`、`jti` 为指定值；`role` 为数组且含 `admin/common` 两个同名 claim。
2. 未传 `Jti` 时两次签发的 jti 不同，且为 32 位 N 格式。
3. `Lifetime=TimeSpan.FromMinutes(30)` 时 `exp - nbf` 约 1800 秒（±30s 容差）。
4. `Roles` 为空时不存在 `role` claim。
5. 签名校验通过（Issuer/Audience/Lifetime/IssuerSigningKey 全开）。
6. `ExtraClaims` 中自定义键值存在。

> 测试项目已引用 AspNetCore（传递含 JWT 包）；**不初始化 AppSetting**，全部走显式 settings 重载。

### A5. 框架侧验证（不本地 pack）

```powershell
cd C:\Achong\M\Project\GitHub\CoreFrame\CoreFrameWebAPI
# 版本号 1.1.0 -> 1.2.0（Directory.Build.props 第 13 行），与即将发布的 tag 保持一致
dotnet test CoreFrameWebAPI.sln -c Debug   # 全绿，含新增 JWT 测试
```

> 不在本机 `dotnet pack`：1.2.0 由 GitHub Actions 在云端打包并发布 nuget.org（见第 9.2 节）。
> 框架改动完成后停下，交由用户提交、推 tag / 手动 Run workflow；nuget.org 可还原 1.2.0 后再进入阶段 B。

---

## 3. 阶段 B：PermissionManager 接入框架签发

> **前置门禁**：用户确认 GitHub Actions 发布成功，且 nuget.org 上 1.2.0 已通过验证可还原（`dotnet package search CoreFrameWebAPI.AspNetCore --exact-match` 或直接 restore 验证）。未发布成功前不开始本阶段。

### B1. 升级版本（从 nuget.org 还原）

`Directory.Packages.props`：

```xml
<CoreFrameWebAPIVersion>1.2.0</CoreFrameWebAPIVersion>
```

`nuget.config` 同时保留 nuget.org 与 coreframe-local 源；1.2.0 只存在于 nuget.org（本地 artifacts 不 pack 1.2.0），NuGet 会自动从 nuget.org 拉取。若还原到旧缓存，执行 `dotnet nuget locals all --clear` 后重试。

### B2. `WebApi/Security/TokenService.cs` 改为薄委托（接口与注册不动）

完整替换实现体（保留 `ITokenService`、命名空间、`Issue` 签名）：

```csharp
using CoreFrameWebAPI.AspNetCore;

namespace PermissionManagerWebAPI.WebApi.Security;

public interface ITokenService
{
    /// <summary>签发 JWT，有效期取 Audience:Expiration（分钟，缺省 120）。</summary>
    string Issue(long userId, string username, IEnumerable<string> roleCodes);
}

/// <summary>
/// 签发逻辑已下沉 CoreFrame JwtHelper.IssueToken；本类仅保留业务侧接口与 claim 约定。
/// claim：jti=唯一标识（登出黑名单）、uid、unique_name、role=角色 code。
/// </summary>
public class TokenService : ITokenService
{
    public string Issue(long userId, string username, IEnumerable<string> roleCodes)
        => JwtHelper.IssueToken(new JwtIssueOptions
        {
            Uid = userId.ToString(),
            UserName = username,
            Roles = roleCodes
            // Lifetime 不传：框架按 Audience:Expiration（分钟）解析，缺省 120
        });
}
```

> `AuthController`、`Program.cs`、`TokenBlacklistMiddleware` 均不改：jti/uid/role claim 名与过期时长保持一致。

### B3. 构建

```powershell
cd C:\Achong\M\Project\GitHub\PermissionManager
dotnet restore PermissionManagerWebAPI.sln   # 确认还原到 1.2.0（本地 artifacts 源）
dotnet build PermissionManagerWebAPI.sln     # 0 错误
```

若还原到旧版本：检查 `nuget.config` 的 coreframe-local 路径；必要时清缓存 `Remove-Item "$env:USERPROFILE\.nuget\packages\coreframewebapi.*" -Recurse -Force` 后重新 restore（仅在包内容被同版本覆盖时才需要；1.2.0 是新版本通常无需）。

---

## 4. 阶段 C：控制器基类去重

### C1. 新增 `WebApi/Controllers/PermissionControllerBases.cs`

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PermissionManagerWebAPI.Application.Common;
using PermissionManagerWebAPI.Application.Permissions;

namespace PermissionManagerWebAPI.WebApi.Controllers;

/// <summary>需要登录的控制器基类：提供当前用户 id。</summary>
[ApiController]
public abstract class CurrentUserControllerBase : ControllerBase
{
    /// <summary>当前登录用户 id（JWT uid claim）。</summary>
    protected long CurrentUserId => long.Parse(User.FindFirst("uid")!.Value);
}

/// <summary>管理类控制器基类：类级要求登录，并提供按 perms 的显式鉴权。</summary>
[Authorize]
public abstract class PermissionControllerBase : CurrentUserControllerBase
{
    private readonly IPermissionChecker _permissionChecker;

    protected PermissionControllerBase(IPermissionChecker permissionChecker)
    {
        _permissionChecker = permissionChecker;
    }

    /// <summary>当前用户无该权限时返回 403 结果；放行返回 null。超管 *:*:* 全放行。</summary>
    protected async Task<ApiResult> DenyIfNoPermAsync(string perm)
    {
        var perms = await _permissionChecker.GetPermsAsync(CurrentUserId);
        return perms.Contains("*:*:*") || perms.Contains(perm)
            ? null
            : ApiResult.Forbidden();
    }
}
```

### C2. 三个管理控制器同构改造（User/Role/Menu）

以 `SystemUserController.cs` 为例，改造后骨架（**所有 action 方法体一字不动**）：

```csharp
using Microsoft.AspNetCore.Mvc;
using PermissionManagerWebAPI.Application.SystemManage;

namespace PermissionManagerWebAPI.WebApi.Controllers;

[Route("api/system/user")]
public class SystemUserController : PermissionControllerBase
{
    private readonly IUserAppService _service;

    public SystemUserController(IUserAppService service, IPermissionChecker permChecker)
        : base(permChecker)
    {
        _service = service;
    }

    // List/Create/Update/Delete 原样保留；
    // 方法内 CurrentUserId、DenyIfNoPermAsync 现在解析为基类 protected 成员，无需改动。
}
```

每个文件的具体删除项：

| 文件 | 删除的特性/成员 | 保留 |
|---|---|---|
| `SystemUserController.cs` | 类上 `[ApiController]`、`[Authorize]`；私有 `CurrentUserId`；私有 `DenyIfNoPermAsync`；字段 `_permChecker`；构造函数改为 `: base(permChecker)` 且只留 service 字段 | `[Route("api/system/user")]`、全部 action、`using` 中仍被 action 使用的命名空间 |
| `SystemRoleController.cs` | 同上；路由 `api/system/role`；service=`IRoleAppService` | 同上 |
| `SystemMenuController.cs` | 同上；路由 `api/system/menu`；service=`IMenuAppService` | 同上 |

> 改造后若残留未使用 using（如 `Microsoft.AspNetCore.Authorization`、`Application.Common`、`Application.Permissions`），删除即可；不允许删 action 内仍引用的 using。

### C3. `AuthController.cs` 改造（只收 CurrentUserId）

- 类声明改为 `public class AuthController : CurrentUserControllerBase`。
- **删除**私有 `CurrentUserId` 属性。
- 删除类上 `[ApiController]`（基类已标注）；**保留** `[Route("api/auth")]`，类上**不要**加 `[Authorize]`（login 为匿名）。
- `userinfo/menus/logout` 三个 action 上的 `[Authorize]` 全部保留；构造函数与字段不动（它不注入 PermissionChecker）。

### C4. 构建

```powershell
dotnet build PermissionManagerWebAPI.sln   # 0 错误、0 新增警告
```

---

## 5. 阶段 D：运行与全量验收

### D1. 重启服务

```powershell
# 停掉占用 19103 的旧进程（按实际 PID）
$c = Get-NetTCPConnection -LocalPort 19103 -State Listen -ErrorAction SilentlyContinue
if ($c) { Stop-Process -Id $c.OwningProcess -Force }

cd C:\Achong\M\Project\GitHub\PermissionManager
dotnet run --project src/PermissionManagerWebAPI.WebApi
```

### D2. 先跑 token claim 抽查（新签发链路）

```powershell
$body = [Text.Encoding]::UTF8.GetBytes('{"username":"admin","password":"123456"}')
$r = Invoke-RestMethod -Method Post -Uri http://localhost:19103/api/auth/login -ContentType 'application/json; charset=utf-8' -Body $body
$payload = $r.data.token.Split('.')[1]
switch ($payload.Length % 4) { 2 { $payload += '==' } 3 { $payload += '=' } }
[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($payload))
# 断言 JSON 中：jti 为 32 位 hex、uid="1"、unique_name="admin"、role=["admin"]、exp-nbf=7200
```

### D3. 全量回归

```powershell
& "$env:TEMP\pm_regression.ps1"
# 期望：PASS=45 FAIL=0，末尾种子计数 2/2/14/2/16
```

重点覆盖本次改动面：登录签发、userinfo/menus（claim 与角色）、无/坏/登出 token 的 401（jti 黑名单）、三个模块的 403 与细粒度放行（基类 Deny 逻辑）。

### D4. 框架测试与包

- `dotnet test CoreFrameWebAPI.sln` 全绿（含新增 6 个 JWT 断言）。
- artifacts 中 1.2.0 三个 nupkg 存在；1.1.0 文件未被修改（LastWriteTime 不变）。

---

## 6. 审阅清单（Self Review / 交人工 Review）

**框架仓库 diff 应只包含：**
- [ ] `Directory.Build.props` 版本 1.2.0。
- [ ] 新增 `JwtIssueOptions.cs`、`JwtSigningSettings.cs`。
- [ ] `JwtHelper.cs` 仅追加 `IssueToken` 两个重载；旧 `IssueJwt/SerializeJwt/TokenModelJwt` 零改动。
- [ ] 新增 `JwtTokenFactoryTests.cs`；无其他文件改动。

**PermissionManager 仓库 diff 应只包含：**
- [ ] `Directory.Packages.props` 版本号。
- [ ] `TokenService.cs` 实现替换（接口/命名空间/方法签名不变）。
- [ ] 新增 `PermissionControllerBases.cs`。
- [ ] 4 个控制器：继承基类、删重复成员/重复特性；**路由、action、特性（action 级 Authorize/Http 谓词）、方法体不变**。
- [ ] 无 VueUI、sql、appsettings、Program.cs、中间件、DTO、服务层改动。

**行为核对：**
- [ ] 45 项回归全过；测试数据归位（2/2/14/2/16）。
- [ ] 新 token 与旧 token 的 claim 名/有效期一致；登出黑名单仍生效。
- [ ] `AuthController` 的 login 仍可匿名访问（类上未被误加 `[Authorize]`）。
- [ ] 三个管理控制器仍要求登录（基类 `[Authorize]` 生效），未出现匿名可访问。

**兼容性：**
- [ ] 1.2.0 不破坏旧 `IssueJwt` 调用方与 Sample/DddSample（框架解决方案编译+测试通过）。
- [ ] 不强制其他服务升级；1.1.0 包保留。

---

## 7. 回滚

- **业务侧**：还原 `Directory.Packages.props`（1.1.0）、`TokenService.cs`、4 个控制器与删除基类文件即可；无数据库/配置变更。
- **框架侧**：1.2.0 为纯新增 API，保留不影响任何现有引用；如需撤回，还原 `Directory.Build.props` 版本与 Security 新增文件，并删除 artifacts 中 1.2.0 nupkg。
- 回滚后重启服务，重跑 `pm_regression.ps1` 确认 45 项。

## 8. 执行顺序与预计工作量

**第一段（本次，助手执行）**：A 框架 API + 单元测试 + 版本号，`dotnet test` 全绿后停止，交付改动文件清单与发布命令。
**等待用户**：提交/推送并触发 GitHub Actions，确认 nuget.org 1.2.0 发布成功。
**第二段（发布成功后，助手执行）**：B 升级接入（10 分钟）→ C 基类重构（20 分钟）→ D 重启+45 项回归+审阅（15 分钟）。
每阶段编译/测试不过不进入下一阶段；遇到本计划未覆盖的编译或测试失败，停止并报告，不通过改业务行为来"凑绿"。

---

## 9. 包发布与多机同步说明（是否要操作 GitHub / 等多久）

**结论：本机联调不需要 GitHub，也没有发布审核等待。** 当前引用的是本地文件夹 NuGet 源（`nuget.config` 的 `coreframe-local` → CoreFrame 的 `artifacts` 目录）：

1. `dotnet pack` 把 1.2.0 的三个 `.nupkg` 直接输出到本地 `artifacts/`；
2. PermissionManager `dotnet restore` 立即能读到新版本（1.2.0 是新版本号，无缓存），首次解压仅几秒。

GitHub（`origin = github.com/q17639521409-web/CoreFrame.git`）负责**源码同步**与 **nuget.org 正式发布**（仓库**已配置** `.github/workflows/publish.yml`，见 9.2；本节早期「没有 Actions 工作流」的描述已过时）。本地开发还原仍可走 `artifacts/` 文件夹源；`artifacts/` 和 `*.nupkg` 均被 `.gitignore` 忽略，nupkg 不随 git 走。

### 9.1 另一台机器（JIETE2）要用 1.2.0，三选一

- 把三个 `*.1.2.0.nupkg` 拷到那台机器的 artifacts（或任意文件夹，并改该机 `nuget.config` 本地源路径——两台仓库前缀不同：本机 `C:\Achong\M\Project\...`，旧机 `C:\Achong\Project-Main\...`）；
- 或源码同步后在该机自行执行第 2 节的 `dotnet pack`；
- 或发布到 nuget.org（见下）。

### 9.2 正式发布到 nuget.org：走 GitHub Actions（不是本地推包）

框架仓库根为 `C:\Achong\M\Project\GitHub\CoreFrame`（`.git` 与 `.github/workflows/publish.yml` 在这一层，不在 `CoreFrameWebAPI/` 子目录）。workflow 已配置：

- 触发：推送 `v*` tag（tag 名即版本，`v1.2.0` → 包版本 1.2.0，云端用 `-p:Version` 覆盖），或 GitHub Actions 页面手动 `Run workflow`（用 `Directory.Build.props` 的 `<Version>`）。
- 鉴权：nuget.org **Trusted Publishing**（`NuGet/login@v1` 用 GitHub OIDC 换临时 key，owner=`Achong`），**不需要本地 API Key，也不要用 `dotnet nuget push` 手动推**。
- 作业：Ubuntu + .NET 9，依次 pack Abstractions/Core/AspNetCore 并遍历推送；三包同版本，AspNetCore 对另两个是精确版本依赖。

标准发版命令（**公开发布动作，需用户确认后由本人执行或明确授权再执行**）：

```powershell
cd C:\Achong\M\Project\GitHub\CoreFrame
# 1. 确认 CoreFrameWebAPI/Directory.Build.props 的 <Version> 为 1.2.0（tag 触发时会被 tag 覆盖，保持一致即可）
# 2. 只提交本次框架改动，不要 git add -A（当前工作区有无关的 skills/ 改动）
git add CoreFrameWebAPI/Directory.Build.props `
        CoreFrameWebAPI/src/CoreFrameWebAPI.AspNetCore/Security/JwtHelper.cs `
        CoreFrameWebAPI/src/CoreFrameWebAPI.AspNetCore/Security/JwtIssueOptions.cs `
        CoreFrameWebAPI/src/CoreFrameWebAPI.AspNetCore/Security/JwtSigningSettings.cs `
        CoreFrameWebAPI/tests/CoreFrameWebAPI.Tests/JwtTokenFactoryTests.cs
git commit -m "feat(jwt): add configurable IssueToken overloads, release 1.2.0"
git push origin main
# 3. 推 tag 触发 publish workflow
git tag v1.2.0
git push origin v1.2.0
```

注意：

- **同一版本号 nuget.org 不允许重复推送**（409 Conflict）；若 1.2.0 已发布过，只能递增 1.2.1。当前远程无任何 tag，发布前可在 nuget.org 确认 1.2.0 不存在。
- 推送后在 GitHub 仓库 **Actions** 页看 `publish` 运行结果；nuget.org 出现 `Validating` 属正常，通过后几分钟到十几分钟可还原，搜索索引可能更慢。
- 不发 GitHub Release 也能触发；tag 本身就是触发源。
- **PermissionManager 本机开发与 45 项回归不依赖此发布**：用 A 阶段本地 pack 的 artifacts 包即可。GitHub 发布只影响其他机器/项目通过 nuget.org 还原。

### 9.3 开发期覆盖同版本号的缓存坑

- 1.2.0 只 pack 一次：无等待、无缓存问题。
- 若 1.2.0 改了代码反复 pack 覆盖，业务机可能仍还原到全局缓存里的旧包。处理：

```powershell
dotnet nuget locals all --clear
# 或精确删除：Remove-Item "$env:USERPROFILE\.nuget\packages\coreframewebapi.*\1.2.0" -Recurse -Force
```

更省心的做法是每次改动递增 patch（1.2.1、1.2.2），并同步改 PermissionManager 的 `CoreFrameWebAPIVersion`。

---

## 10. 实施与验收记录（2026-12-16）

### 10.1 框架段（CoreFrame，已由用户推送）

- `Directory.Build.props` 版本 → **1.2.0**；新增 `JwtIssueOptions.cs`、`JwtSigningSettings.cs`；`JwtHelper.cs` 仅追加 `IssueToken` 两个重载，旧 `IssueJwt/SerializeJwt/TokenModelJwt` 未动。
- 新增 `JwtTokenFactoryTests.cs` 8 个断言；`dotnet test` **23/23 通过**；Release 双目标构建 **0 警告 0 错误**。
- 用户提交并推送至 `main`（commit `bc67731`），手动触发 publish workflow（run `49742197432`，Pack/NuGet-login/Push 各步均显示 success）。

### 10.2 云端发布异常（待用户侧确认，不阻塞本机）

- 推送约 20 分钟后，nuget.org 的 flat container、registration、1.2.0 nupkg HEAD 对三个包均仍只有 `1.0.0` / 返回 404；匿名拉取 Actions 日志返回 403。
- 可能是 nuget.org 后台验证未过或推送后被撤回（通常会给包所有者发邮件）。需登录 GitHub 查看该 run 的 **Push 步骤实际输出**，或 nuget.org 账号 **Manage packages** 状态 / 注册邮箱通知。
- 若云端最终需要重发：**同一版本一旦被 nuget 接受即不可重复 push（409）**，届时递增 `1.2.1`，同步 `Directory.Build.props` 与 PM 的 `CoreFrameWebAPIVersion`。

### 10.3 本机兜底打包与 PM 接入（经用户同意）

- 在 `CoreFrameWebAPI/` 对三个 csproj 执行 `dotnet pack -c Release`，生成 `artifacts/CoreFrameWebAPI.{Abstractions,Core,AspNetCore}.1.2.0.nupkg`（1.1.0 未改动）。
- PM `Directory.Packages.props` → `1.2.0`；清 `http-cache` 后 `dotnet build PermissionManagerWebAPI.sln` **0 警告 0 错误**。
- `TokenService` 改为薄委托 `JwtHelper.IssueToken(new JwtIssueOptions{...})`，`ITokenService`/DI/AuthController/黑名单中间件不变。
- 新增 `Controllers/PermissionControllerBases.cs`（`CurrentUserControllerBase`、`PermissionControllerBase`）；User/Role/Menu 三个控制器继承 `PermissionControllerBase`，Auth 继承 `CurrentUserControllerBase`；路由、HTTP 谓词、action 方法体、perm 字符串均未变。PM diff：6 个已跟踪文件改动、净删约 66 行，新增基类文件。

### 10.4 验收结果

- Token 抽查（admin 登录）：`jti` 为 32 位独立 hex、`uid=1`、`unique_name=admin`、`role=admin`、`exp-nbf=7200`（120 分钟）。
- 全量回归 `pm_regression.ps1`：**PASS=45 FAIL=0**，末尾种子计数复原 `2/2/14/2/16`；覆盖登出 jti 黑名单 401、普通用户 403、细粒度 add 放行/delete 403、级联删除与内置数据保护。
- PM 测试：**2/2 通过**。期间修复一处 SQLite 迁移遗留：`SqliteDatabaseTests` 的脚本目录仍指向 `sql/` 根，而脚本已归档到 `sql/sqlite/`；现 `SqlDir=sql\sqlite`，`DbPath` 仍指向 `sql/permissionmanager.db`。
- 服务以新构建运行于 `http://localhost:19103`（后台 `dotnet run --no-build`）。
- PM 改动**尚未 git commit**，按边界由用户审阅后自行提交；CoreFrame 工作区另有 3 个无关 `skills/` 改动，提交时注意只 add 框架文件（用户本次推送已自行处理）。
