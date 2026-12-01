# 协议 2：子系统模型网关（OpenAI Responses 兼容）

> 版本 v1（2026-12-01）。实现：MoAI `src/ai/MoAI.AI.Core/SubsysGateway/`；调用方参考：moai_bi `src/aiagent/MoAI.AiAgent.Core/Services/MoAiAiClient.cs`（StreamEphemeralAsync）。

## 1. 定位

**MoAI 只提供模型，不提供 agent/会话编排。** 子系统自建自己的 agent（提示词、工具、记忆、历史），通过本网关调用 MoAI 已接入的任意模型渠道。网关**无会话、无消息落库**——每次请求自包含全量上下文，历史由子系统自管（浏览器/子系统存储均可）。

## 2. 端点

```
POST {MoAI}/api/subsys/ai/v1/responses
Authorization: Bearer <mesh token>        （需 scope：ai:invoke）
X-Moai-Team-Id: <teamId>                  （必填：模型授权/配额团队，须在该接入团队范围内）
X-Moai-On-Behalf-Of: <userId>             （可选：审计归属到真实 MoAI 用户；缺省归属子系统）
Content-Type: application/json
```

## 3. 请求体（OpenAI Responses API 子集）

```json
{
  "model": "<MoAI 模型 id，Guid；目录来自 GET /api/subsys/system/models/list>",
  "input": "字符串" 或 [ { "type": "message", "role": "user|assistant|system|developer", "content": "文本或 [{type:'input_text'|'output_text', text}]" } ],
  "instructions": "系统提示词（可选，映射为 system 消息）",
  "stream": true,
  "temperature": 0.7, "top_p": 0.9, "max_output_tokens": 1024
}
```

- `input` 每次携带**全量历史**（多轮 = 客户端回传完整消息数组）。
- **不支持**：tools / tool_choice / previous_response_id / store / reasoning（网关无会话与工具编排）。消息数组中非 `message` 项被忽略。

## 4. 响应

### 4.1 非流式（`stream:false`）

OpenAI Responses 对象：`{ id, object:"response", created_at, status:"completed", model, output:[{ type:"message", role:"assistant", content:[{ type:"output_text", text }] }], usage:{ input_tokens, input_tokens_details:{cached_tokens}, output_tokens, total_tokens } }`

### 4.2 流式（`stream:true`，SSE）

`event:` + `data:` 双行事件，类型序列：

```
response.created → response.in_progress
→ response.output_item.added → response.content_part.added
→ response.output_text.delta*          （delta 字段为增量文本）
→ response.output_text.done → response.content_part.done → response.output_item.done
→ response.completed                   （data.response.usage 含 token 用量）
```

OpenAI 官方 SDK（.NET/TS/Python）的 Responses 客户端可直接消费。

## 5. 错误（OpenAI 风格，非 2xx）

```json
{ "error": { "message": "...", "type": "invalid_request_error|permission_error|not_found_error|rate_limit_error|provider_error", "code": "missing_team_id|invalid_model|team_not_authorized|model_not_found|rate_limit_exceeded|provider_unavailable|invalid_token" } }
```

| 场景 | HTTP | code |
|---|---|---|
| 缺/坏团队头 | 400 | `missing_team_id` |
| team 不在接入范围 | 403 | `team_not_authorized` |
| 模型 id 非法/不存在或对团队不可用 | 400 / 404 | `invalid_model` / `model_not_found` |
| 超 120 次/分钟/接入（60s 固定窗口） | 429 | `rate_limit_exceeded` |
| 渠道调用失败 | 502 | `provider_unavailable` |

## 6. 审计与计费口径（子系统无须处理，供对账）

- 用量按 `use_type=Subsystem`、`use_resource_id=接入 id`、`team_id=X-Moai-Team-Id`、`user_id=X-Moai-On-Behalf-Of（缺省 0）` 进 MoAI 既有模型用量管道（`ai_model_token_audit` / `resource_usage_*`）。
- 子系统每次调用刷新接入的 `last_used_time`（60s 节流）。

## 7. 子系统侧建议实现

- 机器 token 缓存轮换（到期前 ≥2min 刷新）+ 401 时强制刷新重试一次。
- 流式读不设 HttpClient 整体超时；用 CancellationToken 控制单轮总时长。
- 历史自管：多轮把完整 messages 数组回传（建议上限 40 条/单条 16k 字符）。
