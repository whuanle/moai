-- 子系统接入改造：登录回调地址列表（callback_urls）→ 单一基地址（base_url）
-- 回跳地址 = base_url + 协议固定路径 /sso/callback，由服务端拼接；子系统服务能力（MCP）调用同源。
-- 存量子系统行从 callback_urls 首项提取 origin 回填（截去 path/query/fragment；含 userinfo 的行不回填，交由人工修正）。

ALTER TABLE access_app ADD COLUMN IF NOT EXISTS base_url varchar(255) NOT NULL DEFAULT '';

COMMENT ON COLUMN access_app.base_url IS '子系统基地址（origin，仅子系统行）：委托 SSO 回调固定为 基地址+/sso/callback，服务能力(MCP)调用同源；空=未配置（存量回退 callback_urls 首项）';
COMMENT ON COLUMN access_app.callback_urls IS '[已废弃] 委托 SSO 登录回调地址列表（JSON 字符串数组，历史多入口模型，空数组=未开放登录接入）';

-- 存量回填：app_type=1（子系统）且系统级，取 callback_urls 首项的 scheme://host[:port]
UPDATE access_app
SET base_url = substring((callback_urls::json ->> 0) FROM '^https?://[^/?#]+')
WHERE level = 1
  AND app_type = 1
  AND is_deleted = 0
  AND base_url = ''
  AND callback_urls IS NOT NULL
  AND callback_urls <> '[]'
  AND (callback_urls::json ->> 0) ~ '^https?://[^/?#]+'
  AND position('@' IN substring((callback_urls::json ->> 0) FROM '^https?://[^/?#]+')) = 0;
