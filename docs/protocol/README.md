# 子系统 ↔ MoAI 协议与规定（协议真源）

> 本目录是 **MoAI 与子系统之间全部服务间协议的唯一真源**：子系统开发者按这里实现，不依赖源码阅读。
> 实现与行为细节（内部装配、演进记录）在 `docs/subsystem/`，两边冲突时**以本目录为准**并回改模块文档。

## 协议清单

| 协议 | 文档 | 一句话 | 状态 |
|---|---|---|---|
| 服务间统一 token（mesh token） | [mesh-token.md](./mesh-token.md) | key 只用于换 token；token 由 MoAI RSA 签发、全网通用（MoAI 机器面 + 任意子系统开放面）；子系统拿公钥验签，能验不能造 | v1 已定版 |
| 模型网关 | [model-gateway.md](./model-gateway.md) | MoAI 只提供模型不提供 agent——子系统自建 agent，经 OpenAI Responses 兼容端点调模型，无会话不落库 | v1 已定版 |
| 子系统开放面 | [open-face.md](./open-face.md) | 子系统在基地址同源暴露 `/api/open/**`（能力发现 + MCP），供 MoAI 与其它子系统调用 | v1 已定版 |
| 应用对话（AG-UI） | [agui.md](./agui.md) | 站内前端 / 内部应用访问点 / 外部应用悬浮组件三方共用的应用对话 SSE 协议：端点鉴权矩阵、请求头、事件目录、客户端工具（前端注册 tool）闭环与 `ui_` 展示工具契约 | v1 已定版（2026-12-02） |

## 子系统接入清单（checklist）

1. 向 MoAI root 登记子系统：**appid（自填）+ 基地址（origin）**，按需勾选 **mesh_scopes**（空=全量）与团队/组织授权。
2. 实现 `/sso/callback`（委托登录回跳，路径为 MoAI 协议固定值，地址=基地址+该路径）。
3. 实现 mesh token 客户端：`POST {MoAI}/api/subsys/token`（appid+secret → access/refresh）→ 缓存轮换；**密钥不再进任何请求头**。
4. （开放能力时）实现开放面 `/api/open/capabilities` 与 `/api/open/mcp`，验签用 `GET {MoAI}/api/subsys/mesh/public-key` 拉取的公钥（惰性获取、内存缓存、验签失败重拉一次）。
5. （要调模型时）实现模型网关客户端：`POST {MoAI}/api/subsys/ai/v1/responses`，带 `X-Moai-Team-Id`（+可选 `X-Moai-On-Behalf-Of`）。
6. 订阅事件通道 `/hub/subsys`（机器 token 鉴权）感知接入被停用/删除并本地拉黑凭据。

## 变更约定

- 协议字段**只增不删不改名**；不兼容变更升版本号并在本 README 记录。
- 事件目录是机器可读契约：`GET /api/subsys/events/catalog`（事件名 append-only）。
- 每份协议文档头部标注版本与最近更新日期；实现侧（MoAI 模块 / 子系统 SDK）变更须同步回写本文档。
