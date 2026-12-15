namespace PermissionManagerWebAPI.Application.Common;

/// <summary>
/// 密码哈希：SHA-256 小写 hex，与 sql/002_seed_data.sql 的种子数据保持一致。
/// 禁止更换算法，否则已存在的账号无法登录。
/// </summary>
public static class PasswordHasher
{
    public static string Sha256Hex(string input)
        => Convert.ToHexString(
               System.Security.Cryptography.SHA256.HashData(
                   System.Text.Encoding.UTF8.GetBytes(input ?? "")))
           .ToLowerInvariant();
}