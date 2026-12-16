# sql 目录说明

当前数据库为 **SQLite**，库文件：`sql/permissionmanager.db`（已被 `.gitignore` 的 `*.db` 忽略，不进 git）。

## 目录结构

```
sql/
├── 001_create_tables.sql      # SQLite 建表脚本（幂等）
├── 002_seed_data.sql          # SQLite 种子数据（幂等，admin/user 均为 123456）
├── permissionmanager.db       # 运行库文件（首次初始化后生成）
└── postgresql/                # 原 PostgreSQL 版脚本（回滚用）
    ├── 001_create_tables.sql
    └── 002_seed_data.sql
```

## 初始化 / 重置

本机没有 sqlite3 CLI，通过测试项目里的初始化器执行（需在仓库根目录）：

```powershell
# 1. 建表 + 种子（可重复执行，已存在的数据不会重复插入）
dotnet test tests/PermissionManagerWebAPI.Tests --filter "FullyQualifiedName~SqliteDatabaseTests.Initialize"

# 2. 校验种子计数（用户2 / 角色2 / 菜单14 / 用户角色2 / 角色菜单16）
dotnet test tests/PermissionManagerWebAPI.Tests --filter "FullyQualifiedName~SqliteDatabaseTests.VerifySeed"
```

**完全重置**：删除 `sql/permissionmanager.db` 后重新执行上面两条命令。

> 注意：必须先初始化再启动服务。服务在库文件不存在时首次查询会自动建出空文件，导致 “no such table”。
