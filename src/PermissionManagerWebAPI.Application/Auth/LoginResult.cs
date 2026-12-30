namespace PermissionManagerWebAPI.Application.Auth;

/// <summary>
/// 登录成功返回体（放进 ResultModel&lt;LoginResult&gt;.Data），对应前端 data.token。
/// </summary>
public class LoginResult
{
    public string Token { get; set; }
}