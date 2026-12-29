-- ============================================================
-- PermissionManager 初始化种子数据（PostgreSQL，默认 public schema）
-- 对照 VueUI mock：admin/123456 全权限（*:*:*），user/123456 只读无按钮
-- 菜单树与 src/mock/menu.ts 的 MENU_TREE 完全一致（id 也保持一致）
-- 密码哈希：SHA-256('123456') 小写hex；登录实现须用同算法校验
--   （后续若升级 BCrypt 等加盐算法，需同步重置密码）
-- 执行：psql -h localhost -U postgres -d permissionmanager_db -f 002_seed_data.sql
-- 可重复执行（ON CONFLICT DO NOTHING）
-- ============================================================

BEGIN;

-- ------------------------------------------------------------
-- 角色
-- ------------------------------------------------------------
INSERT INTO sys_role (id, name, code, remark) VALUES
    (1, '超级管理员', 'admin',  '全部权限'),
    (2, '普通用户',   'common', '只读，无按钮权限')
ON CONFLICT DO NOTHING;

-- ------------------------------------------------------------
-- 用户（密码均为 123456 的 SHA-256）
-- ------------------------------------------------------------
INSERT INTO sys_user (id, username, password_hash, nickname, phone, email, status) VALUES
    (1, 'admin', '8d969eef6ecad3c29a3a629280e686cf0c3f5d5a86aff3ca12020c923adc6c92', '超级管理员', '13800000001', 'admin@example.com', 1),
    (2, 'user',  '8d969eef6ecad3c29a3a629280e686cf0c3f5d5a86aff3ca12020c923adc6c92', '普通用户',   '13800000002', 'user@example.com',  1)
ON CONFLICT DO NOTHING;

-- ------------------------------------------------------------
-- 菜单树（与 VueUI MENU_TREE 一致）
-- dir：component=ParentView；menu：component 指向 views 下真实文件
-- button：path/component/icon 空串、hidden=true，仅贡献 perms
-- ------------------------------------------------------------
INSERT INTO sys_menu (id, parent_id, name, title, path, component, icon, sort, hidden, type, perms) VALUES
    (1,   0,  'System',           '系统管理', '/system',      'ParentView',         'Setting',    1, FALSE, 'dir',    ''),
    (10,  1,  'SystemUser',       '用户管理', '/system/user', 'system/user/index',  'User',       1, FALSE, 'menu',   ''),
    (101, 10, 'SystemUserAdd',    '新增用户', '',             '',                   '',           1, TRUE,  'button', 'system:user:add'),
    (102, 10, 'SystemUserEdit',   '编辑用户', '',             '',                   '',           2, TRUE,  'button', 'system:user:edit'),
    (103, 10, 'SystemUserDelete', '删除用户', '',             '',                   '',           3, TRUE,  'button', 'system:user:delete'),
    (11,  1,  'SystemRole',       '角色管理', '/system/role', 'system/role/index',  'UserFilled', 2, FALSE, 'menu',   ''),
    (111, 11, 'SystemRoleAdd',    '新增角色', '',             '',                   '',           1, TRUE,  'button', 'system:role:add'),
    (112, 11, 'SystemRoleEdit',   '编辑角色', '',             '',                   '',           2, TRUE,  'button', 'system:role:edit'),
    (113, 11, 'SystemRoleDelete', '删除角色', '',             '',                   '',           3, TRUE,  'button', 'system:role:delete'),
    (12,  1,  'SystemMenu',       '菜单管理', '/system/menu', 'system/menu/index',  'Menu',       3, FALSE, 'menu',   ''),
    (121, 12, 'SystemMenuAdd',    '新增菜单', '',             '',                   '',           1, TRUE,  'button', 'system:menu:add'),
    (122, 12, 'SystemMenuEdit',   '编辑菜单', '',             '',                   '',           2, TRUE,  'button', 'system:menu:edit'),
    (123, 12, 'SystemMenuDelete', '删除菜单', '',             '',                   '',           3, TRUE,  'button', 'system:menu:delete'),
    -- SanTask 工具：目录 + 10 个菜单（无 button；对应 VueUI src/views/santask/*）
    (2,   0,  'SanTask',             'SanTask 工具', '/santask',              'ParentView',                  'Tools',      2,  FALSE, 'dir',  ''),
    (20,  2,  'SanTaskJobs',         '任务中心',     '/santask/jobs',         'santask/jobs/index',          'List',       1,  FALSE, 'menu', ''),
    (21,  2,  'SanTaskLogPull',      '日志拉取',     '/santask/log-pull',     'santask/log-pull/index',      'Download',   2,  FALSE, 'menu', ''),
    (22,  2,  'SanTaskLogSearch',    '日志搜索',     '/santask/log-search',   'santask/log-search/index',    'Search',     3,  FALSE, 'menu', ''),
    (23,  2,  'SanTaskLogPipeline',  '一键流水线',   '/santask/log-pipeline', 'santask/log-pipeline/index',  'Operation',  4,  FALSE, 'menu', ''),
    (24,  2,  'SanTaskOracleProbe',  'Oracle 探测',  '/santask/oracle-probe', 'santask/oracle-probe/index',  'Aim',        5,  FALSE, 'menu', ''),
    (25,  2,  'SanTaskUrlCheck',     'URL 检测',     '/santask/url-check',    'santask/url-check/index',     'Link',       6,  FALSE, 'menu', ''),
    (26,  2,  'SanTaskLogSplit',     '日志提取 SQL', '/santask/log-split',    'santask/log-split/index',     'Document',   7,  FALSE, 'menu', ''),
    (27,  2,  'SanTaskSqliteImport', 'SQLite 导入',  '/santask/sqlite-import','santask/sqlite-import/index', 'Tickets',    8,  FALSE, 'menu', ''),
    (28,  2,  'SanTaskForward',      'HTTP 转发',    '/santask/forward',      'santask/forward/index',       'Promotion',  9,  FALSE, 'menu', ''),
    (29,  2,  'SanTaskTextTool',     '文本解码',     '/santask/text-tool',    'santask/text-tool/index',     'MagicStick', 10, FALSE, 'menu', ''),
    -- 超管通配按钮：契约推荐做法，仅授予 admin 角色，前端 v-hasPerm 全放行
    (999, 0,  'SuperAdminWildcard', '超管通配', '', '', '', 99, TRUE, 'button', '*:*:*')
ON CONFLICT DO NOTHING;

-- ------------------------------------------------------------
-- 用户-角色
-- ------------------------------------------------------------
INSERT INTO sys_user_role (user_id, role_id) VALUES
    (1, 1),
    (2, 2)
ON CONFLICT DO NOTHING;

-- ------------------------------------------------------------
-- 角色-菜单（授权）
-- admin：全量菜单 + 通配按钮
-- common：仅 系统管理目录 + 用户管理页面（无任何按钮 → v-hasPerm 全隐藏）
--   注：mock 里普通用户直接返回 SystemUser 单节点；落库后为保证
--   parentId=0 组树正确，普通用户同时授予父目录 System(1)
-- ------------------------------------------------------------
INSERT INTO sys_role_menu (role_id, menu_id) VALUES
    (1, 1), (1, 10), (1, 101), (1, 102), (1, 103),
    (1, 11), (1, 111), (1, 112), (1, 113),
    (1, 12), (1, 121), (1, 122), (1, 123),
    (1, 2), (1, 20), (1, 21), (1, 22), (1, 23), (1, 24),
    (1, 25), (1, 26), (1, 27), (1, 28), (1, 29),
    (1, 999),
    (2, 1), (2, 10)
ON CONFLICT DO NOTHING;

-- ------------------------------------------------------------
-- 重置自增序列（种子用了显式 id，避免后续 INSERT 撞主键）
-- ------------------------------------------------------------
SELECT setval(pg_get_serial_sequence('sys_user', 'id'), (SELECT MAX(id) FROM sys_user));
SELECT setval(pg_get_serial_sequence('sys_role', 'id'), (SELECT MAX(id) FROM sys_role));
SELECT setval(pg_get_serial_sequence('sys_menu', 'id'), (SELECT MAX(id) FROM sys_menu));

COMMIT;