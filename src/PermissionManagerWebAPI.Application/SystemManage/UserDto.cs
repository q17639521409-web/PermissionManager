namespace PermissionManagerWebAPI.Application.SystemManage;

/// <summary>
/// 用户传输对象，字段对应 VueUI 的 UserVO。
/// 输出时 Password 一律为 null；Status / RoleIds 为 null 表示"未传，不更新"。
/// </summary>
public class UserDto
{
    public long Id { get; set; }
    public string Username { get; set; }
    public string Nickname { get; set; }
    public string Phone { get; set; }
    public string Email { get; set; }
    public short? Status { get; set; }
    public List<long> RoleIds { get; set; }
    public string CreatedAt { get; set; }

    /// <summary>仅入参使用；新增缺省为 123456。</summary>
    public string Password { get; set; }
}