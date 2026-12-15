namespace PermissionManagerWebAPI.Application.Auth;

/// <summary>登录入参。密码明文传输，依赖 HTTPS；后端按 SHA-256 比对。</summary>
public class LoginRequest
{
    public string Username { get; set; }
    public string Password { get; set; }
}