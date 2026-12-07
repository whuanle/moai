# 协议 4：应用对话（AG-UI）与客户端工具

> 版本 v1（2026-12-02，AG-UI 对话面整理 + 客户端工具接线定版）。实现：MoAI `src/ai/MoAI.AI.Core/`（MapAGUIServer 派发链路，基于 Microsoft.Agents.AI.Hosting.AGUI.AspNetCore 承载）；前端参考 `ui/src/api/agentChat.ts`（站内）与 `ui/src/embed/widget.ts`（悬浮组件）。行为决策与演进记录在 [docs/app/sdd.md](../app/sdd.md)（D28/D39/D50/D51/D53/D56/D57/D60），冲突时以本文档为准并回改模块文档。

## 1. 端点与鉴权

应用对话统一走 AG-UI 协议（POST + SSE 事件流），同一 Agent 派发管线两类入口：

| 入口 | 端点 | 鉴权 |
|---|---|---|
| 站内对话（团队应用工作台） | `POST /api/agent/{appId}/chat` | 站内用户 JWT（RequireAuthorization） |
| 内部应用访问点 / 外部应用 | `POST /api/teamres/agent/{appId}/chat` | 访问用户 token 或外部匿名 token（管道中间件校验）；moai-ac- 团队资源 key 亦可直连 |

配套端点：会话 `POST /api/app/{id}/session`（站内）、`POST /api/teamres/agent/{appId}/session`（外部面，另有 `/session/list`）；历史消息 `GET /api/teamres/session/{sessionId}/messages`。

地址下发（业务方不硬编码）：`GET /api/teamres/app/{appId}/access-point`（匿名）返回 `endpoints.chat/sessions/messages` 与 `authMode=open|token`——外部应用 `open`（自行 `POST /api/teamres/token {appId}` 换匿名 token）；内部应用 `token`（业务后端持系统级接入凭据调 `POST /api/subsys/system/app-tokens` 颁发访问用户 token，前端经 widget `tokenProvider` 注入），见 [docs/app/sdd.md](../app/sdd.md) D57。

## 2. 请求契约（RunAgentInput + 请求头）

POST body 为 AG-UI `RunAgentInput`：

| 字段 | 契约 |
|---|---|
| `threadId` | **会话 id**（== `app_agent_session.id`），必须先建会话 |
| `runId` | 每轮唯一 |
| `messages` | **只发增量**（服务端权威管理历史）：新回合发 `[最新 user 消息]`；客户端工具续轮只发 `[工具结果消息]`——全量回传会重复落历史 |
| `tools` | 客户端工具定义数组 `[{ name, description(必填), parameters?(JSON Schema) }]`，见 §4 |
| `state/context/forwardedProps` | 协议保留位，MoAI 未使用，传空即可 |

请求头（全部可选，逐轮携带）：

| 头 | 值 | 语义 |
|---|---|---|
| `X-Moai-Tool-Approval` | `auto`（缺省）/ `approval` | 服务端工具人工审批模式（§6） |
| `X-Moai-Ui-Tools` | `1` | 注册 `ui_` 前缀前端展示工具（§5） |
| `X-Moai-Workflow-Draft` | `1` | 流程应用按最新草稿执行（仅工作台调试） |
| `X-Moai-Model-Id` | uuid | 指定对话模型（须在应用可选列表内且团队可用，非法静默回退默认） |
| `X-Moai-Team-Agent-Id` | uuid | 指定团队智能体（须在应用绑定列表内，非法回退默认） |

## 3. 事件目录（SSE `data:` 行 JSON）

| 事件 | MoAI 语义 |
|---|---|
| `RUN_STARTED / RUN_FINISHED / RUN_ERROR` | 轮次生命周期；错误经 `RUN_ERROR.message` 下发 |
| `TEXT_MESSAGE_START/CONTENT/END` | 正文增量，按 `messageId` 分段累积（一轮可多段：文本→工具→文本） |
| `TOOL_CALL_START/ARGS/END` | 工具调用下发：START 带 `toolCallName`，ARGS 增量累积，END 定稿；服务端工具与客户端工具同形下发 |
| `TOOL_CALL_RESULT` | 服务端工具执行结果补发（前端可选消费） |
| `REASONING_*` | 思考流（widget 消费；站内对话页当前未订阅） |
| `CUSTOM` | `name=moai.workflow`：流程执行过程（docs/app-workflow D43）；`name=moai.subagent`：子智能体派发过程（D53）——负载契约见 docs/app/sdd.md |
| `STATE_* / MESSAGES_SNAPSHOT / STEP_* / RAW` | 协议保留，MoAI 当前未产生未消费 |

## 4. 客户端工具（前端注册 tool，2026-12-02 接线）

方向与闭环：**前端在 `RunAgentInput.tools` 声明 → 服务端透传给模型（只声明不执行）→ 模型发起调用经 `TOOL_CALL_*` 事件下发 → 该轮 run 正常结束 → 前端在本地执行 → 结果消息增量回传 → 模型续轮作答。**

消息回传规则（续轮 `messages` 只放工具结果增量）：

```json
{ "id": "<uuid>", "role": "tool", "toolCallId": "<TOOL_CALL 事件的 toolCallId>", "content": "<执行结果 JSON 字符串>" }
```

- 执行器抛错或未注册时 `content` 序列化 `{"error":"..."}`，对话不中断；
- 循环直到无待执行的已注册工具调用；建议续轮上限 5 轮（防止模型循环调用）；
- **可继续门控**：客户端工具调用轮的 run 也以 `RUN_FINISHED` 正常收尾——前端循环以「收到 `RUN_FINISHED` 且有待执行调用」为续跑条件；run 出错（`RUN_ERROR`）或用户中止（`abortRun` 后无收尾事件）时**不执行已收集的调用、不续轮**（站内不触发完成回调，widget 保留已生成内容按完成收敛）；
- 服务端工具（`call_tool` 元工具、`ui_*`、`subagent_*`、插件/沙箱/知识库工具）不在前端注册表内，不触发续轮；
- 客户端工具**不经过服务端执行器与审批闸门**（§6 只管服务端工具），宿主页自担执行安全。

前端两处实现（契约一致）：

```js
// 外部应用悬浮组件（宿主页示例）：docs/protocol 本节为契约真源
MoaiWidget.mount('#host', {
  appId: '...', server: 'https://moai.example.com',
  tools: [{ name: 'get_order', description: '读取订单金额', parameters: { type: 'object', properties: { orderId: { type: 'string' } } } }],
  onToolCall: async ({ name, args }) => orderApi.get(args.orderId), // 按工具名分发；抛错自动序列化为 { error }
})
```

站内 React 侧：`runAppChat(agent, text, handlers, { clientTools })`，`AgentClientTool = { name, description, parameters?, execute(args) }`（execute 剥离不上传），API 参考 `ui/docs/api-layer/sdd.md`；两者均内置 5 轮续轮上限与增量回传规则。

## 5. `ui_` 前端展示工具（服务端注册、前端渲染，反方向）

携带 `X-Moai-Ui-Tools: 1` 时后端注册三只**桩执行**工具；模型调用后经 `TOOL_CALL_*` 以真实工具名（不经 `call_tool` 渐进披露）下发，前端折叠为消息卡片并在侧边栏打开。嵌入组件/外部渠道不携带该头即不注册。

| 工具名 | 参数要点 | 前端行为 |
|---|---|---|
| `ui_show_document` | `title` + `content`(markdown) | 侧边栏文档面板 |
| `ui_show_code` | `title` + `language` + `code` | 侧边栏代码面板 |
| `ui_show_chart` | `title` + `chart`(GPT-Vis `type`+`data`) | 侧边栏图表 |

桩结果恒为 `{"success":true,"data":{"rendered":true,"surface":"client"}}`。契约同步对：`src/ai/MoAI.AI.Shared/FrontendToolContract.cs` ↔ `ui/src/pages/teams/apps/chat/uiTools.ts`。

## 6. 服务端工具人工审批（REST 旁路，非 AG-UI interrupt）

`X-Moai-Tool-Approval: approval` 时服务端工具执行前挂起（SSE 保持打开，Redis 记录 + 300s 超时后按拒绝收敛）；前端由 `TOOL_CALL_END` 解析内层 `toolName/argumentsJson` 渲染审批卡（`awaiting` 态）。决策回传 REST：

```
POST /api/app/session/{sessionId}/tool-approval   { "toolName": "...", "approved": true|false }
→ { "status": "approved" | "rejected" | "missing" }   （missing=无匹配待审批记录，已自动放行或已被处理）
```

AGUI 原生 interrupt/resume 未启用（下阶段评估）。

## 7. 与其它协议的边界

- **ACP / A2A**：`POST /api/teamres/app/{appId}/acp`、`/a2a`（+ `agent.json`）——同一 Agent 管线上的机器协议，非 AG-UI，见 docs/app/sdd.md 增量设计与 docs/protocol/README。
- **子系统模型网关**：`POST /api/subsys/ai/v1/responses`——MoAI 只供模型不供 agent，见 [model-gateway.md](./model-gateway.md)。
- **外部渠道**（飞书/钉钉/企微机器人）：走同一派发器的非 AG-UI 通道，见 docs/app/sdd.md。

## 8. 已知限制

- **多轮工具会话的历史回放保真度**：连续多轮客户端工具场景下，先前轮次的工具结果经会话历史回放到后续模型请求时**内容为空串**（本轮增量结果不受影响；AGUI 包会话序列化缺口，MoAI 侧无代码参与）。单轮闭环与「本轮调用→本轮续轮」路径完全正常；诊断项见 `local-dev/agui-client-tool-e2e.mjs` INFO 行。
- AGUI 原生 interrupt/resume、`STATE_SNAPSHOT/STATE_DELTA`、`MESSAGES_SNAPSHOT`、`STEP_*` 未启用；站内对话页未订阅 `REASONING_*`（widget 已订阅）。
- widget 不渲染 `ui_` 侧边栏（有意边界）；widget 的工具续轮循环为自包含实现（不引 `agentChat.ts`，避免把站内 store/Env 依赖打进 embed 产物）。

## 接入 checklist（业务方最小接入）

1. `GET /api/teamres/app/{appId}/access-point` 取 `endpoints` 与 `authMode`；
2. 鉴权：外部 `POST /api/teamres/token {appId}` 换匿名 token；内部由业务后端颁访问用户 token 并经组件 `tokenProvider` 注入；
3. `POST endpoints.sessions` 建会话（返回值即 `threadId`）；
4. 按 §2 组请求体 `POST endpoints.chat`，逐行解析 `data:` 事件（§3）；
5. （可选）§4 注册客户端工具；§6 审批回调对接。
