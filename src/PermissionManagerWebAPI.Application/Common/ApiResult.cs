namespace PermissionManagerWebAPI.Application.Common;

/// <summary>
/// 统一响应外壳，严格对齐 VueUI 契约：{ code, message, data }。
/// 成功码必须是数字 200，不使用框架的 ResultModel（其成功码是字符串 "100000"）。
/// </summary>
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