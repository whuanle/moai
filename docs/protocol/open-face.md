# 协议 3：子系统开放面（/api/open/**）

> 版本 v1（2026-12-01）。MoAI 侧实现：探测代理 `src/subsystem/MoAI.Subsystem.Core/Services/SubsystemCapabilityProbe.cs`、MCP 调用 `src/ai/MoAI.AI.Core/Tools/SubsystemMcpCallService.cs`；子系统侧参考实现：`clients/MoAI.Subsystem.Client/Mesh/`（验签组件）、moai_bi `src/telemetry/MoAI.Telemetry.Api/Agent/OpenFaceEndpoints.cs`（首个落地子系统）、moai `local-dev/subsys-capability-e2e.mjs`（stub 样例）。

## 1. 定位

子系统在**基地址同源**暴露统一开放面 `/api/open/**`，向 MoAI 生态（MoAI 平台与其它子系统）声明并供调用自己的能力（MCP 工具）。**子系统不做实时注册**——MoAI 按需探测（在线 5min / 离线 30s 缓存）。

## 2. 端点契约

### 2.1 能力发现

```
GET {基地址}/api/open/capabilities
Authorization: Bearer <mesh token>
→ 200:
{
  "subsystem": { "name": "智能报表", "description": "..." },
  "capabilities": [
    { "id": "telemetry", "name": "遥测查询", "description": "...",
      "tools": [
        { "name": "search_logs", "title": "日志检索", "description": "...",
          "inputSchema": "<JSON Schema 文本字符串，缺省=无参>" }
      ] }
  ]
}
```

- **`inputSchema` 是 JSON Schema 文本字符串**（序列化后的 JSON，不是嵌套对象）——协议定版口径。
- `tools[].name` 在子系统内唯一；MoAI 运行时按 `{子系统名}_{工具名}` 加命名空间，不要求子系统全局唯一。
- 调用方可选按 caller 白名单收紧：token `appkey` claim == 允许的 appid（MoAI 平台自签 token 的 appkey 为 `moai-platform`）。

### 2.2 能力 MCP 端点

```
POST {基地址}/api/open/mcp          （MCP Streamable HTTP，无状态）
Authorization: Bearer <mesh token>
X-Moai-Team-Id: <teamId>            （MoAI 平台侧携带：能力调用归属的团队，供子系统按团队出数/做准入）
```

- `tools` 与能力清单一致（同源声明）。
- 推荐实现方式：.NET 用 `ModelContextProtocol.AspNetCore`（`app.MapMcp("/api/open/mcp")`，工具用 `[McpServerTool]` 声明，能力清单反射生成同源不漂移——见 moai_bi `OpenFaceEndpoints`）。

### 2.3 鉴权（子系统开放面中间件职责）

1. Bearer mesh token → **MoAI 公钥验签**（公钥获取规则见协议 1 §5：惰性拉取、内存缓存、验签失败重拉一次）。
2. 校验 `typ=access_token`、`exp`；scope 含 `capability:invoke`（token `scopes` 空=全量放行）。
3. （可选）caller appid 白名单。
4. MCP 路径按 `X-Moai-Team-Id` 做**团队准入**（子系统自己的授权模型，如 BI 用运维平台授权表）。

拒绝形态与协议 1 §8 一致：401 `invalid_token` / 403 `insufficient_scope` / 403 团队口径自定义 / 400 `missing_team_id`。

## 3. MoAI 平台侧行为（子系统无须实现，供理解）

- **能力探测**：平台自签 token（caller=`moai-platform`）调 `GET /api/open/capabilities`；在线结果缓存 5 分钟、离线 30 秒。
- **团队面代理**：`GET /api/team/{teamId}/subsystem/capabilities[/{subsystemId}]`（团队成员），团队可见口径 = 接入启用 + TeamScope=全员 ∪ 该团队在授权列表。
- **运行时调用**：应用绑定子系统工具（`app_agent_config.subsystem_tools`）后，agent 经 `call_tool` 触发 → MoAI 以自签 token 连开放面 MCP（连接头带 `X-Moai-Team-Id`=应用所属团队）→ 工具默认进入人工审批闸（Kind=`subsystem`）。
- **子系统离线**：装配时静默跳过该子系统的工具；团队面显示离线与错误信息。

## 4. 子系统实现清单

1. 验签中间件（守 `/api/open/**`，注册在自身用户认证之前）：参考 `MeshTokenValidator` + `OpenFaceAuthMiddleware`（`clients/MoAI.Subsystem.Client/Mesh/`，DI：`AddMeshTokenValidator(o => o.Server = ...)`、`app.UseMeshOpenFace(server)`）。
2. `/api/open/capabilities`（静态清单或反射生成）+ `/api/open/mcp`（工具实现）。
3. 团队上下文：读 `X-Moai-Team-Id` 决定数据范围与准入（勿信任缺省，缺失即 400）。
4. 错误统一 `{ error: { message, type, code } }` 形态。
