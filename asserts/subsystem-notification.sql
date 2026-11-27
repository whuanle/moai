-- System integrations use explicitly granted channels; no credentials leave notification center.
CREATE TABLE IF NOT EXISTS notification_integration_grant (
 id uuid PRIMARY KEY,
 integration_id uuid NOT NULL,
 channel_id bigint NOT NULL,
 create_user_id bigint NOT NULL DEFAULT 0,
 create_time timestamptz NOT NULL DEFAULT current_timestamp,
 update_user_id bigint NOT NULL DEFAULT 0,
 update_time timestamptz NOT NULL DEFAULT current_timestamp,
 is_deleted bigint NOT NULL DEFAULT 0
);
CREATE UNIQUE INDEX IF NOT EXISTS notification_integration_grant_active_uq ON notification_integration_grant(integration_id,channel_id,is_deleted);
COMMENT ON TABLE notification_integration_grant IS '系统级接入通知渠道显式授权';
CREATE TABLE IF NOT EXISTS notification_integration_request (
 id uuid PRIMARY KEY,
 integration_id uuid NOT NULL,
 idempotency_key varchar(160) NOT NULL,
 request_hash varchar(64) NOT NULL,
 payload jsonb NOT NULL,
 create_user_id bigint NOT NULL DEFAULT 0,
 create_time timestamptz NOT NULL DEFAULT current_timestamp,
 update_user_id bigint NOT NULL DEFAULT 0,
 update_time timestamptz NOT NULL DEFAULT current_timestamp,
 is_deleted bigint NOT NULL DEFAULT 0
);
CREATE UNIQUE INDEX IF NOT EXISTS notification_integration_request_key_uq ON notification_integration_request(integration_id,idempotency_key);
COMMENT ON TABLE notification_integration_request IS '子系统通知幂等提交回执，保留键防止重复提交';
CREATE TABLE IF NOT EXISTS notification_integration_delivery (
 id uuid PRIMARY KEY,
 request_id uuid NOT NULL,
 channel_id bigint NOT NULL,
 state varchar(24) NOT NULL DEFAULT 'pending',
 attempts integer NOT NULL DEFAULT 0,
 next_attempt timestamptz NOT NULL DEFAULT current_timestamp,
 lease_until timestamptz,
 lease_token uuid NOT NULL,
 result varchar(512) NOT NULL DEFAULT '',
 notification_log_id bigint NOT NULL DEFAULT 0,
 create_user_id bigint NOT NULL DEFAULT 0,
 create_time timestamptz NOT NULL DEFAULT current_timestamp,
 update_user_id bigint NOT NULL DEFAULT 0,
 update_time timestamptz NOT NULL DEFAULT current_timestamp,
 is_deleted bigint NOT NULL DEFAULT 0
);
CREATE UNIQUE INDEX IF NOT EXISTS notification_integration_delivery_item_uq ON notification_integration_delivery(request_id,channel_id);
CREATE INDEX IF NOT EXISTS notification_integration_delivery_pending_idx ON notification_integration_delivery(state,next_attempt);
COMMENT ON TABLE notification_integration_delivery IS '子系统通知可靠投递，租约及有限重试';
