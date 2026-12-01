-- 应用绑定「子系统能力」工具（app_agent_config.subsystem_tools）schema，
-- 新库由 EnsureCreated 依据实体/配置直接建成
-- 用法（存量库）：docker exec -i moai-postgres psql -U postgres -d moai < asserts/app_agent_config_subsystem_tools.sql

ALTER TABLE app_agent_config ADD COLUMN IF NOT EXISTS subsystem_tools text NOT NULL DEFAULT '[]';

COMMENT ON COLUMN app_agent_config.subsystem_tools IS '绑定的子系统能力工具列表，JSON 数组文本，元素为对象 {subsystemId, capabilityId, tool}（subsystemId=access_app.id，capability/tool 须在该子系统开放面能力清单内），空为''[]''';
