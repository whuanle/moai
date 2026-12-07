# 协议 2：子系统模型网关（OpenAI Responses 兼容）

> 版本 v5（2026-12-03，新增 `X-Moai-Thinking: disabled` 快速模式头，见 §2）。
> 版本 v6（2026-12-03）：Responses/AG-UI 支持系统资源模式（省略团队头），与系统全量模型目录一致；团队模式继续校验团队范围及模型授权。
> 版本 v4（2026-12-02，**新增 AG-UI 模型面（推荐）**：`POST /api/subsys/ai/v1/agui`——MAF 官方 AGUI 托管承接协议（工具循环/previous_response_id/错误语义全由微软库实现，替代手写 Responses 翻译）；调用方 = MAF `AGUIChatClient`（AGUI.Client 包）或任意 AG-UI 客户端。v3 及以前的手写 Responses 面（`/api/subsys/ai/v1/responses`）**标遗留**：仍可用（存量调用方），但协议缺口不再修补，新接入一律走 AG-UI 面。实现：`src/ai/MoAI.AI.Core/SubsysGateway/{SubsystemAguiDispatcher,SubsystemAguiSessionStore,SubsystemAguiEndpointMapper}`；调用方参考：moai_bi `src/aiagent/MoAI.AiAgent.Core/Services/AiGatewayAgentClient.cs`。

## 1. 定位

**MoAI 只提供模型，不提供 agent/会话编排。** 子系统自建自己的 agent（提示词、工具、记忆、历史），通过本网关调用 MoAI 已接入的任意模型渠道。网关**无会话、无消息落库**——每次请求自包含全量上下文，历史由子系统自管（浏览器/子系统存储均可）。

## 2. 端点

```
POST {MoAI}/api/subsys/ai/v1/agui              （v4 推荐，AG-UI 协议）
POST {MoAI}/api/subsys/ai/v1/responses         （遗留，下述 Responses 协议）
Authorization: Bearer <mesh token>        （需 scope：ai:invoke）
X-Moai-Team-Id: <teamId>                  （可选：携带正整数=团队模式，须在接入团队范围内；省略=系统模式）
X-Moai-On-Behalf-Of: <userId>             （可选：审计归属到真实 MoAI 用户；缺省归属子系统）
X-Moai-Conversation-Id: <id>              （可选 v3：临时会话 id，≤64 位字母/数字/_/-；
                                           携带后 input 语义 = 本轮增量，网关在 Redis 热态合并历史——
                                           多轮对话无需每轮回传全量，零落库、TTL 2h 滑动）
X-Moai-Conversation-Reset: 1              （可选 v3：清空该会话热态历史后以本次 input 重建；
                                           用于清空对话/回滚/游标丢失自愈）
X-Moai-Thinking: disabled                 （可选 v5：关闭模型思考（快速模式，responses 面生效）——网关对
                                           上游请求体注入思考关闭参数族：GLM 5.3 用 thinking.type=enabled + reasoning_effort=low；
                                           其它模型沿用 thinking.type=disabled / enable_thinking=false / reasoning_effort=none；
                                           不识别这些字段的渠道按兼容约定忽略。缺省 = 渠道默认）
Content-Type: application/json
```

- **会话模式（v3）**：`X-Moai-Conversation-Id` 携带时，网关把本次 input 追加进热态历史（键 `subsysgw:conv:{接入id}:{会话id}`），
  合并后全量发上游；模型输出（assistant 文本/function_call）追加回热态。历史条目上限 200（超出丢最旧）。
  不携带 = 无状态全量模式（v1/v2 行为不变）。两种模式可共存（按请求头决定）。
- 未携带会话头时的热态不受影响；会话热态损坏自动按空会话重建。
- **资源模式（v6）**：省略团队头时，以已认证系统级接入的权限调用目录中启用的模型（模型及渠道均须启用，不要求模型公开或授权给某团队）；用量归属接入，team_id=0。携带团队头时保留团队范围与模型可见性检查。显式空值、0、负数、多个值或非整数均拒绝，不能回退系统模式。两模式共用接入限流、停用/删除校验与用户审计。

## 3. 请求体（OpenAI Responses API 子集）

```json
{
  "model": "<MoAI 模型 id，Guid；目录来自 GET /api/subsys/system/models/list>",
  "input": "字符串" 或 [ { "type": "message", "role": "user|assistant|system|developer", "content": "文本或 [{type:'input_text'|'output_text', text}]" },
                          { "type": "function_call", "call_id": "...", "name": "...", "arguments": "{...}" },
                          { "type": "function_call_output", "call_id": "...", "output": "结果串" } ],
  "instructions": "系统提示词（可选，映射为 system 消息）",
  "tools": [ { "type": "function", "name": "...", "description": "...", "parameters": {json schema} } ],
  "stream": true,
  "temperature": 0.7, "top_p": 0.9, "max_output_tokens": 1024
}
```

- `input` 每次携带**全量历史**（多轮 = 客户端回传完整消息数组）。
- `tools`（v2 增，可选）：**只声明不执行**——网关把函数声明透给模型；模型发起 function_call 后网关原样回传（见 §4），调用方自行执行、把结果作为 input 的 `function_call_output` 项随下一轮全量 input 续问。工具执行/审批/循环编排全部由子系统负责。
- 消息数组中 `function_call`（历史调用）与 `function_call_output`（执行结果）项会映射进模型上下文；其余非 `message` 项（reasoning 等）被忽略。
- **不支持**：tool_choice / previous_response_id / store / 服务端工具编排（网关无会话）。

## 4. 响应

### 4.1 非流式（`stream:false`）

OpenAI Responses 对象：`{ id, object:"response", created_at, status:"completed", model, output:[{ type:"message", role:"assistant", content:[{ type:"output_text", text }] } | { type:"function_call", id:"fc_...", call_id, name, arguments:"json 串" }], usage:{ input_tokens, input_tokens_details:{cached_tokens}, output_tokens, total_tokens } }`

模型发起函数调用时，output 数组在 message 项之后追加 function_call 项（每调用一项）。

### 4.2 流式（`stream:true`，SSE）

`event:` + `data:` 双行事件，类型序列：

```
response.created → response.in_progress
→ response.output_item.added → response.content_part.added
→ response.output_text.delta*          （delta 字段为增量文本）
→ [ function_call 项：response.output_item.added(type=function_call)
    → response.function_call_arguments.delta* → response.function_call_arguments.done
    → response.output_item.done ]
→ response.output_text.done → response.content_part.done → response.output_item.done
→ response.completed                   （data.response.usage 含 token 用量；output 含全部项）
```

OpenAI 官方 SDK（.NET/TS/Python）的 Responses 客户端可直接消费（function_call 会归一为 SDK 的函数调用对象）。

流完整性口径（2026-12-02）：上游渠道流**未携带 finish 即中断**（渠道 SDK 对 EOF 静默完成）时，网关不再包装 `response.completed`，改走失败收口——先发 `error` 事件（`code=provider_unavailable`），再发 `response.failed`（`data.response.status="failed"`），并以 LogError 记录根因（「模型网关调用失败」+「失败请求消息」取证）。调用方勿依赖「枚举正常结束 = 模型正常答完」：Responses 客户端对 `response.failed` 不抛异常，需自行校验完成标志（如 .NET 侧校验 `ChatResponseUpdate.FinishReason`）。

## 5. 错误（OpenAI 风格，非 2xx）

```json
{ "error": { "message": "...", "type": "invalid_request_error|permission_error|not_found_error|rate_limit_error|provider_error", "code": "missing_team_id|invalid_model|team_not_authorized|model_not_found|rate_limit_exceeded|provider_unavailable|invalid_token" } }
```

| 场景 | HTTP | code |
|---|---|---|
| 显式非法团队头 | 400 | `missing_team_id` |
| team 不在接入范围 | 403 | `team_not_authorized` |
| 模型 id 非法/不存在或对团队不可用 | 400 / 404 | `invalid_model` / `model_not_found` |
| 超 120 次/分钟/接入（60s 固定窗口） | 429 | `rate_limit_exceeded` |
| 渠道调用失败 | 502 | `provider_unavailable` |

## 6. 审计与计费口径（子系统无须处理，供对账）

- 用量按 `use_type=Subsystem`、`use_resource_id=接入 id`、`team_id=X-Moai-Team-Id（系统模式为 0）`、`user_id=X-Moai-On-Behalf-Of（缺省 0）` 进 MoAI 既有模型用量管道（`ai_model_token_audit` / `resource_usage_*`）。
- 子系统每次调用刷新接入的 `last_used_time`（60s 节流）。

## 7. 子系统侧建议实现

- 机器 token 缓存轮换（到期前 ≥2min 刷新）+ 401 时强制刷新重试一次。
- 流式读不设 HttpClient 整体超时；用 CancellationToken 控制单轮总时长。
- 历史自管：多轮把完整 messages 数组回传（建议上限 40 条/单条 16k 字符）。
