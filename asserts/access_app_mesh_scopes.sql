-- 服务间统一 token 体系（mesh token）：access_app 增加 mesh_scopes 列
-- scope 目录见 SubsystemScopes（ai:invoke / sso:delegate / models:read / users:read / teams:read / org:read
-- / messages:send / notifications:send / events:subscribe / capability:publish / self:manage）。
-- 空数组 = 未配置 = 全量放行（存量行兼容），机器 token 的 scopes claim 按本列签发，各服务面按目录拦截。
-- 注意：遗留的整型 scopes 列（已下线的外部网关位标记）保持原样不动。
-- 用法（存量库）：docker exec -i moai-postgres psql -U postgres -d moai < asserts/access_app_mesh_scopes.sql

ALTER TABLE access_app ADD COLUMN IF NOT EXISTS mesh_scopes varchar(500) NOT NULL DEFAULT '[]';

COMMENT ON COLUMN access_app.mesh_scopes IS '服务间调用范围（JSON 字符串数组，scope 目录见 SubsystemScopes）；空数组=未配置=全量放行（存量行兼容）';
