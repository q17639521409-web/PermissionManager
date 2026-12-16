-- ============================================================
-- PermissionManager 登录权限表结构（SQLite）
-- 库文件：sql/permissionmanager.db（由 tests 的 SqliteDatabaseTests.Initialize 创建）
-- 契约来源：VueUI UserVO / RoleVO / MenuVO
-- 权限模型：用户 → 角色 → 菜单(含按钮) → perms
-- 可重复执行（IF NOT EXISTS）
-- ============================================================

PRAGMA foreign_keys = ON;

-- ------------------------------------------------------------
-- 1. 用户表（对应 UserVO：id/username/nickname/phone/email/status/createdAt）
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS sys_user (
    id            INTEGER PRIMARY KEY AUTOINCREMENT,
    username      VARCHAR(64)  NOT NULL,
    password_hash VARCHAR(128) NOT NULL,
    nickname      VARCHAR(64)  NOT NULL DEFAULT '',
    phone         VARCHAR(32)  NOT NULL DEFAULT '',
    email         VARCHAR(128) NOT NULL DEFAULT '',
    status        SMALLINT     NOT NULL DEFAULT 1,
    crt_datetime  TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP,
    mod_datetime  TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT uk_sys_user_username UNIQUE (username),
    CONSTRAINT ck_sys_user_status CHECK (status IN (0, 1))
);

-- ------------------------------------------------------------
-- 2. 角色表（对应 RoleVO：id/name/code/remark；menuIds 走 sys_role_menu）
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS sys_role (
    id           INTEGER PRIMARY KEY AUTOINCREMENT,
    name         VARCHAR(64)  NOT NULL,
    code         VARCHAR(64)  NOT NULL,
    remark       VARCHAR(255) NOT NULL DEFAULT '',
    crt_datetime TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP,
    mod_datetime TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT uk_sys_role_code UNIQUE (code)
);

-- ------------------------------------------------------------
-- 3. 菜单表（字段与 MenuVO 一一对应；button 节点贡献 perms）
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS sys_menu (
    id           INTEGER PRIMARY KEY AUTOINCREMENT,
    parent_id    BIGINT       NOT NULL DEFAULT 0,
    name         VARCHAR(64)  NOT NULL,
    title        VARCHAR(64)  NOT NULL,
    path         VARCHAR(128) NOT NULL DEFAULT '',
    component    VARCHAR(128) NOT NULL DEFAULT '',
    icon         VARCHAR(64)  NOT NULL DEFAULT '',
    sort         INT          NOT NULL DEFAULT 0,
    hidden       BOOLEAN      NOT NULL DEFAULT 0,
    type         VARCHAR(16)  NOT NULL,
    perms        VARCHAR(128) NOT NULL DEFAULT '',
    crt_datetime TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP,
    mod_datetime TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT uk_sys_menu_name UNIQUE (name),
    CONSTRAINT ck_sys_menu_type CHECK (type IN ('dir', 'menu', 'button'))
);

CREATE INDEX IF NOT EXISTS ix_sys_menu_parent_id ON sys_menu (parent_id);

-- ------------------------------------------------------------
-- 4. 用户-角色关联（UserVO.roleIds）
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS sys_user_role (
    user_id BIGINT NOT NULL,
    role_id BIGINT NOT NULL,
    CONSTRAINT pk_sys_user_role PRIMARY KEY (user_id, role_id),
    CONSTRAINT fk_sys_user_role_user FOREIGN KEY (user_id) REFERENCES sys_user (id) ON DELETE CASCADE,
    CONSTRAINT fk_sys_user_role_role FOREIGN KEY (role_id) REFERENCES sys_role (id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_sys_user_role_role_id ON sys_user_role (role_id);

-- ------------------------------------------------------------
-- 5. 角色-菜单关联（RoleVO.menuIds，角色-菜单关联即权限模型）
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS sys_role_menu (
    role_id BIGINT NOT NULL,
    menu_id BIGINT NOT NULL,
    CONSTRAINT pk_sys_role_menu PRIMARY KEY (role_id, menu_id),
    CONSTRAINT fk_sys_role_menu_role FOREIGN KEY (role_id) REFERENCES sys_role (id) ON DELETE CASCADE,
    CONSTRAINT fk_sys_role_menu_menu FOREIGN KEY (menu_id) REFERENCES sys_menu (id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_sys_role_menu_menu_id ON sys_role_menu (menu_id);
