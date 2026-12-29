-- ============================================================
-- 003：新增 SanTask 工具菜单（与 VueUI src/mock/menu.ts 的 MENU_TREE 一致）
-- 适用：已执行过 001 / 002 的数据库增量升级
-- 执行：psql -h localhost -U postgres -d permissionmanager_db -f 003_add_santask_menu.sql
-- 可重复执行（ON CONFLICT DO NOTHING）
-- ============================================================

BEGIN;

-- ------------------------------------------------------------
-- SanTask 目录 + 10 个工具菜单（无 button 权限节点）
-- component 对应 VueUI src/views/santask/<name>/index.vue
-- ------------------------------------------------------------
INSERT INTO sys_menu (id, parent_id, name, title, path, component, icon, sort, hidden, type, perms) VALUES
    (2,  0,  'SanTask',             'SanTask 工具', '/santask',              'ParentView',                  'Tools',      2,  FALSE, 'dir',  ''),
    (20, 2,  'SanTaskJobs',         '任务中心',     '/santask/jobs',         'santask/jobs/index',          'List',       1,  FALSE, 'menu', ''),
    (21, 2,  'SanTaskLogPull',      '日志拉取',     '/santask/log-pull',     'santask/log-pull/index',      'Download',   2,  FALSE, 'menu', ''),
    (22, 2,  'SanTaskLogSearch',    '日志搜索',     '/santask/log-search',   'santask/log-search/index',    'Search',     3,  FALSE, 'menu', ''),
    (23, 2,  'SanTaskLogPipeline',  '一键流水线',   '/santask/log-pipeline', 'santask/log-pipeline/index',  'Operation',  4,  FALSE, 'menu', ''),
    (24, 2,  'SanTaskOracleProbe',  'Oracle 探测',  '/santask/oracle-probe', 'santask/oracle-probe/index',  'Aim',        5,  FALSE, 'menu', ''),
    (25, 2,  'SanTaskUrlCheck',     'URL 检测',     '/santask/url-check',    'santask/url-check/index',     'Link',       6,  FALSE, 'menu', ''),
    (26, 2,  'SanTaskLogSplit',     '日志提取 SQL', '/santask/log-split',    'santask/log-split/index',     'Document',   7,  FALSE, 'menu', ''),
    (27, 2,  'SanTaskSqliteImport', 'SQLite 导入',  '/santask/sqlite-import','santask/sqlite-import/index', 'Tickets',    8,  FALSE, 'menu', ''),
    (28, 2,  'SanTaskForward',      'HTTP 转发',    '/santask/forward',      'santask/forward/index',       'Promotion',  9,  FALSE, 'menu', ''),
    (29, 2,  'SanTaskTextTool',     '文本解码',     '/santask/text-tool',    'santask/text-tool/index',     'MagicStick', 10, FALSE, 'menu', '')
ON CONFLICT DO NOTHING;

-- ------------------------------------------------------------
-- 角色-菜单：admin(role_id=1) 授予全部 SanTask 节点；common(role_id=2) 不授予
-- ------------------------------------------------------------
INSERT INTO sys_role_menu (role_id, menu_id) VALUES
    (1, 2), (1, 20), (1, 21), (1, 22), (1, 23), (1, 24),
    (1, 25), (1, 26), (1, 27), (1, 28), (1, 29)
ON CONFLICT DO NOTHING;

COMMIT;