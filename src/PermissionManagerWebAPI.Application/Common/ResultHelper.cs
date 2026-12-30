using CoreFrameWebAPI.Abstractions;

namespace PermissionManagerWebAPI.Application.Common;

/// <summary>
/// 统一响应工厂：所有接口返回 CoreFrame 标准外壳 ResultModel（resultCode/resultMsg/data/methodName）。
/// resultCode 约定：100000=成功，10001=业务失败，401=登录失效（伴随 HTTP 401 状态码）。
/// </summary>
public static class ResultHelper
{
    public const string SuccessCode = "100000";
    public const string FailCode = "10001";
    public const string UnauthorizedCode = "401";

    public static ResultModel Ok(object data = null, string message = "操作成功")
        => new() { ResultCode = SuccessCode, ResultMsg = message, Data = data };

    /// <summary>强类型成功（读接口用，Swagger 可推断 Data 结构；JSON 与非泛型版完全一致）。</summary>
    public static ResultModel<T> Ok<T>(T data, string message = "操作成功")
        => new() { ResultCode = SuccessCode, ResultMsg = message, Data = data };

    public static ResultModel Fail(string message)
        => new() { ResultCode = FailCode, ResultMsg = message, Data = null };

    /// <summary>强类型失败（读接口 catch 分支用）。</summary>
    public static ResultModel<T> Fail<T>(string message)
        => new() { ResultCode = FailCode, ResultMsg = message, Data = default };

    public static ResultModel Forbidden(string message = "没有操作权限")
        => new() { ResultCode = FailCode, ResultMsg = message, Data = null };

    public static ResultModel Unauthorized(string message = "登录已过期，请重新登录")
        => new() { ResultCode = UnauthorizedCode, ResultMsg = message, Data = null };
}