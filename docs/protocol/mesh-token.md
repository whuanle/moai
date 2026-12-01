# 协议 1：服务间统一 token（mesh token）

> 版本 v1（2026-12-01）。实现：MoAI `src/subsystem/`；子系统侧参考实现 `clients/MoAI.Subsystem.Client/Mesh/`。

## 1. 模型

- **MoAI 是唯一签发方（token authority）**，MoAI 与所有子系统都是验证方。
- 一个 mesh token **全网通用**：可请求 MoAI 机器面（`/api/subsys/**`）**和任意子系统的开放面**（`/api/open/**`），不需要按目标分别取 token。
- 子系统验签 = **MoAI RSA 公钥**验签 + 本地校验，**不回连 MoAI 查库**。

## 2. 凭据获取

### 2.1 key 换 token（唯一凭据入口）

```
POST {MoAI}/api/subsys/token        （匿名）
{ "appId": "moai-bi", "secret": "<密钥>" }
→ 200 { "accessToken": "<JWT>", "refreshToken": "<JWT>", "expiresIn": 7200, "tokenType": "Bearer" }
```

- **裸 key（appid 直连）已下线**：`Authorization: Bearer moai-sa-...` 直接打任何 `/api/subsys/**` 端点一律 `401 raw_key_rejected`。key 只用于换取 token。
- 失败限流：同 (IP, appid) 60s 窗口 10 次失败后 429。

### 2.2 refresh 轮换

```
POST {MoAI}/api/subsys/token/refresh   （匿名）
{ "refreshToken": "<JWT>" }            → 新 access/refresh 对（旧 refresh 作废）
```

- refresh token **仅 MoAI 的该端点接受**，子系统开放面不认 refresh。

## 3. token 形态（JWT，RS256）

| 项 | 值 |
|---|---|
| header `typ` | `access_token`（机器）/ `machine_refresh` / `subsystem_user_access` / `subsystem_user_refresh` |
| aud | `{MoAI 地址}|subsystem` |
| iss | `{MoAI 地址}` |
| claims | `sub`=接入 id(Guid)、`appkey`=appid、`scopes`=JSON 字符串数组文本（可选） |

- access 时效 RELEASE 2h / DEBUG 7d；refresh 7d。
- `scopes`（继承 `access_app.mesh_scopes` 列）：空数组/缺失 = **未配置 = 全量放行**（存量兼容）；非空则按 scope 目录拦截。

## 4. scope 目录（`SubsystemScopes`）

`ai:invoke`（模型网关）、`sso:delegate`、`models:read`、`users:read`、`teams:read`、`org:read`、`messages:send`、`notifications:send`、`events:subscribe`、`capability:invoke`（子系统开放面）、`app-tokens:issue`、`self:manage`。

- MoAI 机器面按「路由前缀→scope」静态映射拦截；各子系统开放面至少校验 `capability:invoke`。
- 用户委托 token（`subsystem_user_access`）用于子系统**以真实用户身份**调 MoAI 用户面 API（SSO 换取，链路见 docs/subsystem/sdd.md 决策 8）；模型网关的审计归属用 `X-Moai-On-Behalf-Of` 头（见协议 2），不走委托 token。

## 5. 公钥分发（子系统验签用）

```
GET {MoAI}/api/subsys/mesh/public-key     （匿名，已进 /openapi/subsys.json）
→ { "keyId": "<模数SHA256前16hex>", "algorithm": "RS256",
    "publicKeyPem": "-----BEGIN RSA PUBLIC KEY-----...", "issuer": "...", "audience": "...|subsystem" }
```

**子系统获取规则（惰性）**：首次收到 mesh token 请求且内存无公钥时，实时拉取一次 → 存内存 → 验签；验签失败**重拉一次再验**（兜底 MoAI 换钥，keyId 变化即生效）。不做启动预取、不落盘。

验签校验项：RS256 签名、`exp`（clock skew 0）、`typ=access_token`、（可选）iss/aud——公钥端点已下发口径。

## 6. 吊销语义

- **短时效即吊销**：子系统侧不回查 MoAI；token 最长 2h。
- **强制下线**：MoAI 停用/删除接入时经事件通道推送 `subsys.access_app.status_changed` / `deleted`（`/hub/subsys` 机器 token 鉴权），子系统应本地拉黑该 appid（拒其 token）。未订阅事件的子系统在该 token 自然过期前仍可被接受——**接入方须实现事件订阅**。

## 7. MoAI 自身身份

MoAI 出站调用子系统（能力探测/MCP）使用**平台自签 token**：appid=`moai-platform`（固定常量，不存在接入行），scopes 空=全量。子系统开放面的 caller 白名单可据此识别/限制平台。

## 8. 错误形态

```
401 { "error": { "message": "...", "type": "authentication_error",
                 "code": "invalid_token" | "raw_key_rejected" } }
403 { "error": { ..., "code": "subsys_app_disabled" | "insufficient_scope" } }
```
