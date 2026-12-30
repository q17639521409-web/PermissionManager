# 计划：ResultModel 强类型化改造（PermissionManager）

> 状态：**已实施完成**（验收记录见文末）
> 分支：main　｜　前置：响应外壳已统一为 CoreFrame ResultModel（提交 e49f2be）
> 原则：**只改 C# 类型签名，不改 JSON 线上格式**——前端 VueUI 零改动、零感知。

## 1. 背景与目标

上一轮已把所有接口的响应外壳统一为 `ResultModel`（resultCode/resultMsg/data）。但目前
Service 与 Controller 的签名都是非泛型 `ResultModel`，`Data` 是 `object`：

- 编译器不检查 Data 里装的是什么，装错类型要到运行时才发现；
- Swagger 无法推断 data 的结构，接口文档里 data 是空的 object；
- 调用方看签名不知道返回什么数据。

框架 `ResultModel.cs` 本身提供了强类型版本 `ResultModel<T>`（序列化 JSON 与非泛型完全一致），
本计划把 PermissionManager 的读接口切换为强类型签名，写接口（data 恒为 null）保持非泛型。

## 2. 范围界定（明确不做的事）

| 项 | 决定 | 原因 |
|---|---|---|
| CoreFrame 框架源码 | **不改**，不升版本、不发 NuGet | 现有 5 个返回类型够用；纯 POCO 无工厂是框架定位，业务侧自建薄工厂即可 |
| `ReturnPageModel<T>` 替换分页体 | **不用** | 它序列化是 `{list,count,pageIndex,...}`，与 VueUI 契约 `{list,total}` 不兼容；继续用 `PagedResult<T>` |
| VueUI 前端 | **零改动** | JSON 外形不变 |
| sanTask | **不在本次范围** | 已用框架 ResultModel；其工具接口众多，强类型化是独立工作量，需要时另立计划 |
| 写接口（Create/Update/Delete） | 保持非泛型 `ResultModel` | data 恒为 null，强类型无收益 |

## 3. 改动清单（10 个文件，全部在 PermissionManager）

### A. ResultHelper 增加泛型工厂（Application/Common/ResultHelper.cs）

```csharp
public static ResultModel<T> Ok<T>(T data, string message = "操作成功")
    => new() { ResultCode = SuccessCode, ResultMsg = message, Data = data };

public static ResultModel<T> Fail<T>(string message)
    => new() { ResultCode = FailCode, ResultMsg = message };
```

- 现有非泛型 `Ok/Fail/Forbidden/Unauthorized` 全部保留（写接口、401、无权限继续用）。
- 重载规则说明：`Ok(info)` 传具体类型时编译器自动选泛型版；`Ok(null, "xx")` 无法推断 T，
  自动落回非泛型版——现有写接口调用点**一行不用改**。

### B. 登录返回体补 DTO（新增 Application/Auth/LoginResult.cs）

`{ token }` 目前是匿名类型，没法放进泛型签名，补一个 `LoginResult { string Token }`。

### C. 三个 AppService 读接口改强类型（接口 + 实现同步改）

| 文件 | 改动 |
|---|---|
| SystemManage/MenuAppService.cs | `GetTree()` → `Task<ResultModel<List<MenuDto>>>`；catch 里 `Fail<List<MenuDto>>(ex.Message)` |
| SystemManage/UserAppService.cs | `GetList(...)` → `Task<ResultModel<PagedResult<UserDto>>>`；同上 |
| SystemManage/RoleAppService.cs | `GetList(...)` → `Task<ResultModel<PagedResult<RoleDto>>>`；同上 |

AuthAppService 不动（它返回领域 DTO，外壳由控制器包）。

### D. 控制器签名改 `ActionResult<ResultModel<T>>`（Swagger 自动推断 data 结构）

| 文件 | 改动 |
|---|---|
| Controllers/AuthController.cs | Login → `ActionResult<ResultModel<LoginResult>>`（失败分支用 `Fail<LoginResult>`）；UserInfo → `ActionResult<ResultModel<UserInfoDto>>`；Menus → `ActionResult<ResultModel<List<MenuDto>>>`；Logout → `ActionResult<ResultModel>` |
| Controllers/SystemMenuController.cs | List → `ActionResult<ResultModel<List<MenuDto>>>` |
| Controllers/SystemUserController.cs | List → `ActionResult<ResultModel<PagedResult<UserDto>>>` |
| Controllers/SystemRoleController.cs | List → `ActionResult<ResultModel<PagedResult<RoleDto>>>` |

- 写 action 与 `DenyIfNoPermAsync`（返回非泛型 ResultModel）不动；`Ok(denied)` 在
  `ActionResult<T>` 签名下依然合法。
- userinfo 的 401 分支继续 `Unauthorized(ResultHelper.Unauthorized())`，不变。
- 不需要手写 `[ProducesResponseType(typeof(ReturnResultModel<T>))]`——`ActionResult<ResultModel<T>>`
  已让 Swashbuckle 自动生成强类型 schema；`ReturnResultModel<T>` 留给无法改签名的场景。

### E. 集成测试补 2 个用例（tests/ResponseEnvelopeTests.cs）

现有 3 个用例（登录成功/密码错误/无 token 401）不动，新增：

1. `Login_Then_UserInfo_And_Menus_ReturnTypedData`：admin 登录拿 token → userinfo 断言
   data.id/username/roles → menus 断言 data 为数组且非空。
2. `UserList_ReturnsPagedShape`：带 token 调用户分页列表 → 断言 data.list 为数组、
   data.total 为数字（守住 `{list,total}` 分页契约不被破坏）。

## 4. 实施顺序

A → B → C → D → E，一步一编译；完成后按用户规则先跑相关子集
（`dotnet test --filter ResponseEnvelopeTests`），最终验收再跑全量。

## 5. 验收标准

- [x] `dotnet build` 0 警告 0 错误。
- [x] ResponseEnvelopeTests 5/5 通过（旧 3 + 新 2）；最终全量测试 7/7 通过。
- [x] 重启 PM(19103) 后真实 HTTP 回归：login/userinfo/menus/用户列表的 JSON 字段与改造前
      完全一致（resultCode/resultMsg/data；data.token；data.list+data.total）。
- [x] Development 环境拉取 `/swagger/v1/swagger.json`，确认读接口 200 响应 schema 中
      data 已是具体类型（不再是空 object）。
- [x] VueUI 仓库无任何改动（`git status` 干净）；浏览器页面验收由用户完成。
- [x] 完成后简明中文 git 提交；本计划勾选验收项后一并提交。

## 6. 风险与回滚

- 风险极低：不改路由、不改 JSON、不动数据库；唯一行为面是 Swagger 文档变详细。
- 重载歧义风险已分析（见 A 节）；若编译出现歧义调用点，改为显式 `Ok<T>(...)` 即可。
- 回滚：单提交 revert 即回到 e49f2be 状态。

## 7. 验收记录（2026-12-30）

实际改动：`ResultHelper` 加 `Ok<T>`/`Fail<T>`；新增 `Auth/LoginResult.cs`；`MenuAppService.GetTree` →
`Task<ResultModel<List<MenuDto>>>`、`UserAppService.GetList` → `Task<ResultModel<PagedResult<UserDto>>>`、
`RoleAppService.GetList` → `Task<ResultModel<PagedResult<RoleDto>>>`；`AuthController` Login/UserInfo/Menus/Logout
与三个 System 控制器 List 签名改 `ActionResult<ResultModel<T>>`。

验证结果：
- build 0 警告 0 错误；ResponseEnvelopeTests 5/5；全量测试 7/7。
- 19103 真实 HTTP：login 返回 `{resultCode:"100000",resultMsg:"登录成功",data:{token},methodName:null}`；
  userinfo → `data:{id,username,nickname,roles:["admin"]}`；menus → `data` 3 项；user/list → `data:{list,total:2}`；
  错密码 → `10001 用户名或密码错误`；无 token → HTTP 401 + `resultCode:"401"`。字段与改造前一致。
- swagger.json 200 响应 schema 已指向具体泛型：`ResultModel<LoginResult>`、`ResultModel<UserInfoDto>`、
  `ResultModel<List<MenuDto>>`、`ResultModel<PagedResult<UserDto>>`、`ResultModel<PagedResult<RoleDto>>`。
- VueUI 仓库 `git status` 干净（零改动）。