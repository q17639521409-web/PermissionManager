using Microsoft.Data.Sqlite;
using Xunit;

namespace PermissionManagerWebAPI.Tests;

/// <summary>
/// SQLite 建库/种子初始化与校验。脚本幂等，可重复执行。
/// 建库：dotnet test --filter "FullyQualifiedName~SqliteDatabaseTests.Initialize"
/// 校验：dotnet test --filter "FullyQualifiedName~SqliteDatabaseTests.VerifySeed"
/// 库文件：仓库根 sql/permissionmanager.db
/// </summary>
public class SqliteDatabaseTests
{
    // SQLite 建库脚本与 PostgreSQL 脚本分目录存放；库文件固定在 sql 根目录。
    private const string SqlDir = @"C:\Achong\M\Project\GitHub\PermissionManager\sql\sqlite";

    private static string DbPath => Path.Combine(
        Directory.GetParent(SqlDir)!.FullName, "permissionmanager.db");

    private static string ConnectionString => $"Data Source={DbPath}";

    [Fact]
    public void Initialize()
    {
        using var conn = new SqliteConnection(ConnectionString);
        conn.Open(); // 文件不存在时自动创建

        foreach (var file in new[] { "001_create_tables.sql", "002_seed_data.sql" })
        {
            var sql = File.ReadAllText(Path.Combine(SqlDir, file), System.Text.Encoding.UTF8);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql; // Microsoft.Data.Sqlite 支持一次执行多条语句
            cmd.ExecuteNonQuery();
        }
    }

    [Fact]
    public void VerifySeed()
    {
        using var conn = new SqliteConnection(ConnectionString);
        conn.Open();

        long Count(string sql)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            return (long)cmd.ExecuteScalar()!;
        }

        Assert.Equal(5, Count("select count(*) from sqlite_master where type='table' and name like 'sys_%'"));
        Assert.Equal(2, Count("select count(*) from sys_user"));
        Assert.Equal(2, Count("select count(*) from sys_role"));
        Assert.Equal(25, Count("select count(*) from sys_menu")); // 14 基础 + 11 SanTask（目录 + 10 菜单）
        Assert.Equal(2, Count("select count(*) from sys_user_role"));
        Assert.Equal(27, Count("select count(*) from sys_role_menu")); // 16 基础 + 11 admin 授予 SanTask
        Assert.Equal(1, Count("pragma foreign_keys")); // 外键开关必须为 ON
    }
}
