# 系统级接入（子系统+应用接入合并模型，SUB）设计规格（SDD）

> 关联：[SDD](./sdd.md) ｜ [BDD](./bdd.md)（@SUB-Sxx / @SAA-Sxx） ｜ [TDD](./tdd.md) ｜ [SOP](./sop.md)（存量库升级与对接指引） ｜ [事件推送设计](./access-events.md) ｜ 上游：[../auth/sdd.md](../auth/sdd.md)（内部 JWT）、[../gateway/external-api-scope-system.md](../gateway/external-api-scope-system.md)（团队外部接口凭证体系） ｜ 证据：[local-dev/subsystem-e2e.mjs](../../local-dev/subsystem-e2e.mjs)、[local-dev/system-access-app-e2e.mjs](../../local-dev/system-access-app-e2e.mjs)
> 规范：[../DOC-STANDARD.md](../DOC-STANDARD.md)。行为场景见 BDD，本文不重复。
> 模型资源二模式（2026-12-03）：Responses/AG-UI 网关省略团队头时按系统机器面全量启用模型目录解析（用量 teamId=0）；提供团队头时保留接入团队范围与模型可见性检查。显式非法团队头拒绝，不能回退系统模式，协议见 [model-gateway](../protocol/model-gateway.md)。

## 目标

让**独立部署的外部系统**以 `appid + 密钥` 接入 MoAI，**子系统与应用接入同表、同列表、同接口**：

- **子系统**：MoAI 生态内的独立部署服务（如智能报表），appid 由 root 自填；登记一个**子系统地址（基地址）**供委托 SSO 回调拼接与服务能力（MCP）调用，可配置**团队/组织授权**（SSO 门禁），具备**心跳在线监测**（多实例存活探针）。
- **应用接入**：交给外部系统（ERP/OA 等）的凭证，appid 自动生成（`moai-sa-` 前缀）；无回调与授权配置，**可全量访问 `/api/subsys` 协作面资源**（组织/用户/团队治理，资源范围分档已下线）。

**不含**：AI 能力面（模型/插件/知识库复用）、临时 MCP 注入、OSS 代理授权（见「后续规划」）。

## 角色与门禁

| 角色 | 判定 | 能力 |
|---|---|---|
| root | `UserStateInfo.IsRoot` | 接入增删改查、重置密钥、团队/组织授权 |
| 普通用户 | 其余 | 管理面 403，页面重定向 /apps |
| 接入（机器） | 机器面 JWT（mesh token，audience=`Server\|subsystem`） | token/心跳/info/资源协作面/模型网关（按 mesh_scopes 拦截） |
| 团队成员 | `ITeamService.GetMyRoleAsync != null` | 查询本团队可用子系统 |

管理面门禁在 Controller 层 `EnsureRootAsync`；团队归属门禁在 Handler（[@SUB-S1](./bdd.md#sub-s1)、[@SUB-S20](./bdd.md#sub-s20)）。

## 数据模型（应用接入统一表 access_app，Level+AppType 分域分型）

- `access_app`：Id(Guid v7)/Name/Description/TeamId（系统级固定 0）/**Level**（team=0 团队级 moai-ac- / system=1 系统级）/**AppType**（系统级分型：0=不适用 1=subsystem 子系统 2=app 应用接入）/Key（appid 明文等值命中）/KeyPrefix（展示前缀）/Secret（系统级：`v2:` 前缀 AES 密文=可回显，无前缀=存量 PBKDF2 哈希；团队级：PBKDF2 哈希）/**SecretMask**（密钥展示掩码，仅系统级可逆行）+SecretSalt（存量哈希行用）/Status（停用即时拒绝）/**TeamScope**（仅子系统行，SSO 门禁）/**BaseUrl**（仅子系统行，子系统基地址 origin：委托 SSO 回调固定为 基地址+`/sso/callback` 由服务端拼接，服务能力（MCP）调用同源；空=未开放登录（创建可暂缓填写，UI 必填引导；存量行回退解析 CallbackUrls 首项））/**CallbackUrls**（**已废弃**：历史多回调白名单 JSON 数组，子系统行不再写入，仅作存量基地址兜底数据源）/Scopes（**已退役**：2026-11-04 团队级去范围化后整列 DROP（[asserts/team-resource-key.sql](../../asserts/team-resource-key.sql)），实体字段已删）/**MeshScopes**（`mesh_scopes` 列，2026-12-01 服务间 mesh token 新增：JSON 字符串数组，scope 目录见 `SubsystemScopes`，随机器 token scopes claim 下发；**空数组=未配置=全量放行**（存量行兼容）；见「关键决策 14」，[asserts/access_app_mesh_scopes.sql](../../asserts/access_app_mesh_scopes.sql)）/**AvatarPath**（接入头像 objectKey，空串=未设置；列表回显、前端拼 `/static` 地址展示）。
- `subsystem_team_auth`：SubsystemId（=接入 id）+TeamId，指定团队授权清单，更新整体覆盖。
- 组织授权复用统一组织授权表 `org_grant`（见 [../org/sdd.md](../org/sdd.md)），资源类型 `OrgGrantResourceType.Subsystem`（主键 Guid=接入 id），经 `IOrgGrantService` 读写。
- 存量库升级：[asserts/access_app_merge_subsystem.sql](../../asserts/access_app_merge_subsystem.sql)（补 app_type/team_scope/callback_url 列 + name 加宽 50 + subsystem 行迁入（id 原样迁移，团队/组织授权引用不断）+ 系统级 scopes 归 0 + 删 subsystem 表，幂等）、[asserts/access_app_base_url.sql](../../asserts/access_app_base_url.sql)（2026-11-30 基地址改造：补 base_url 列 + 存量子系统行从 callback_urls 首项提取 origin 回填，幂等），见 [SOP](./sop.md)。

## 组件

```
src/subsystem/
├── MoAI.Subsystem.Shared/  Commands/{Create,Update,Delete,Reset,Reveal}SubsysAppCommand（合并 CRUD+密钥回显，按 AppType 分支；子系统行登记基地址 baseUrl）
│                           SubsystemTokenCommand（appId+secret，两类通用）、SubsystemTokenRefreshCommand、SubsystemHeartbeatCommand（instanceId 必填）
│                           Queries/{QuerySubsysApps,QuerySubsysAppInfo,QuerySubsystemAuthorizedTeams,QuerySubsystemOrgGrants,QueryTeamAvailableSubsystems,QueryTeamSubsystemCapabilities,QueryTeamSubsystemCapability,QuerySubsystemSsoAccess,QueryMySubsystems,QueryMeshPublicKey}Command
│                           Models/SubsystemCapabilityModels（开放面能力协议：Catalog/Capability/Tool）、Services/{SubsystemScopes（mesh scope 目录/解析/判定）,SubsystemScopeGuard（录入归一）,ISubsystemSelfTokenProvider+SubsystemSelfIdentity,ISubsystemCapabilityProvider（能力清单接口，AI 模块经此消费）}
│                           Commands/SetSubsystemOrgGrantsCommand、Models/SubsysCallerContext（统一调用方上下文）、Services/{SubsystemAuthDefaults,ISubsystemTokenProvider,SubsystemSecretGenerator,SystemAccessAppKeyGenerator,ISubsystemSecretCipher（AES 可逆存储/掩码/校验）,SubsystemSecretEnvelope（回显信封 AES-GCM）,SubsystemBaseUrl（基地址协议：严格解析/固定回调路径拼接/存量兜底/同源比较）,SubsystemCallbacks（已废弃列表列解析，存量兜底用）}
├── MoAI.Subsystem.Core/    Handlers（SubsysAppCommandsHandler 合并 CRUD、Query 系列改查 access_app、SSO/团队授权/组织授权改指向、事件目录/补发过滤）、
│                           Services/{SubsystemTokenProvider（单一机器 token，机器 token 带 scopes claim）,SubsystemSelfTokenProvider（平台自签 mesh token，appid=moai-platform 不落库）,SubsystemCapabilityProbe（能力探测代理：自签 token 调 {BaseUrl}/api/open/capabilities，在线 5min/离线 30s 缓存）,SubsystemOnlineService（心跳 v2 ZSET）,SubsystemSsoCodeStore,AccessEventStore（分代索引+过滤/nextCursor）}
└── MoAI.Subsystem.Api/     SubsystemController（/subsystem 管理面合并，root；含 {id}/reveal-secret 密钥信封回显、/subsystem/available 用户面门户列表）
                            SubsystemOpenController（/subsys/{token,token/refresh,mesh/public-key,heartbeat,info,events,events/catalog,sso/*} 统一协作面，独立文档 /openapi/subsys.json）
                            SubsysAccessMiddleware（守护 /api/subsys/**：仅机器 token（裸 appid 直连已下线），实时回库校验 + mesh scope 路由拦截）
                            SystemFaceGuard（资源面身份守卫，无 scope 分档）
                            SystemUserController/SystemOrgController/SystemTeamController（/subsys/system/* 资源接口，任一接入全量可用）
                            SystemModelController（/subsys/system/models：平台可用 AI 模型目录，模型与渠道均启用）
                             SystemAppAccessController（/subsys/system/app-tokens：系统级 moai-sa- 接入可按第三方登录绑定换发内部应用访问用户 token）
                            SubsystemSsoController（/subsystem/sso/check 匿名预检 + /subsystem/sso/code 用户面）、TeamSubsystemController（/team/{teamId}/subsystem/{list,capabilities,{subsystemId}/capabilities} 团队面：可用子系统 + 能力概览/清单代理）
ui/src/                      api/subsystem.ts、pages/admin/AdminAccessApps.tsx（/admin/integrations 单列表，root）、pages/subsystems/SubsystemPortal.tsx（/subsystems 用户面门户）
tests/MoAI.Subsystem.Tests/  Handler 单测（sqlite 内存库，63 例）
ui/src/pages/sso/SsoAuthorize.tsx（/sso/authorize 公开跳转页；未登录跳登录页携带 redirect——密码登录读 URL 参数回跳，第三方 OAuth 登录经 utils/oauth.ts sessionStorage 暂存/消费回跳目标（2026-11-23 修复飞书登录后不回跳子系统））
```

## 统一鉴权（SubsysAccessMiddleware，/api/subsys/**）

- 匿名放行仅 `POST /api/subsys/token`、`POST /api/subsys/token/refresh`、`GET /api/subsys/mesh/public-key`。
- **凭据唯一形态 = 机器 token（mesh token）**（`appId+secret` 经统一 `POST /api/subsys/token` 换取，typ=access_token/machine_refresh）；**裸 `moai-sa-` appid 直连轨已下线**（2026-12-01，命中前缀直接 401 `raw_key_rejected` 并提示换取 token；在网子系统均已完成 token 化）。
- 每请求回库实时解析（停用 403/删除或 appid 不匹配 401），解析结果写统一 `SubsysCallerContext`（Id/Key/AppType/Status/BaseUrl）。
- **路由级 scope 拦截**（2026-12-01）：中间件按「路由前缀→所需 scope」静态映射（`/api/subsys/ai/*`→`ai:invoke`、`system/models`→`models:read`、`users/teams/org`→`*:read`、`messages/notification`→`*:send`、`app-tokens`→`app-tokens:issue`、`sso/*`→`sso:delegate`、`events`→`events:subscribe`、`heartbeat/info/grants`→`self:manage`）比对 `mesh_scopes`（空配置=全量放行，存量兼容）；缺失 403 `insufficient_scope`；未命中映射的新端点不要求 scope（新增协作面端点应补充映射）。
- 资源面身份守卫 `SystemFaceGuard` 不变；子系统专属端点（teams/org-grants/SSO 签发）按 AppType 过滤，应用接入行 404。

## 存活探针：多实例心跳 v2

- **协议**：接入方每个实例启动时生成 `instanceId`（进程内稳定），每 ≤20s `POST /api/subsys/heartbeat {instanceId, version?}`（instanceId 必填 1..64）；判定窗口 60s。
- **响应**：心跳成功回显 `serverTime / onlineInstances / windowSeconds=60 / recommendedIntervalSeconds=20`——接入方可直接确认本次心跳已计入并据此调整间隔，无需再调 `info`；口径与自省 `onlineInstances` 一致。
- **存储**：Redis ZSET `subsys:hb:{appId:N}`，member=instanceId、score=心跳时刻。心跳用 Lua 原子脚本：`TIME`（**Redis 单时钟源**，多 MoAI 实例间时钟差不敏感）→ `ZADD` + `PEXPIRE 120s`（2 倍窗口兜底 TTL）；判定读脚本：`TIME` → `ZREMRANGEBYSCORE` 清窗外实例 → `ZCARD`，>0 即在线、值即**在线实例数**（列表/自省回显 `online`+`onlineInstances`）。
- **多实例语义**：服务级在线=任一实例存活；实例崩溃 60s 后自动掉出集合；MoAI 侧多实例部署时心跳可落到任一实例（状态全在共享 Redis，无粘滞）；停用/删除 `DEL` 整键立即下线；旧 string 键 `subsys:online:*`（v1）瞬态不迁移。
- **部署建议**：接入方自身 K8s liveness 用本地 /healthz（查自身依赖），与 MoAI 侧「在线」互相独立；心跳间隔 ≤ 窗口 1/3（容忍 2 次丢失）。

## 关键决策

1. **密钥安全（AES 可逆存储 + 信封回显，飞书式随时查看）**：48 位随机密钥以 AES 密文落库（`v2:` 前缀，key 取 SystemOptions.AES，复用变量模块同款 IAESProvider）；列表仅回显掩码（`secret_mask` 列，前 4+`****`+后 4），查看走 `POST /api/subsystem/{id}/reveal-secret`（root，**RSA+AES 信封**：前端随机 AES-256 key 经 RSA 公钥加密上送，服务端以该 key 的 AES-GCM 密文返回原文，端到端加密传输、信封 key 不留存）。存量 PBKDF2 哈希行（无前缀）不可回显（reveal 400 提示重置），验证仍走哈希；重置/新建即转 v2 可回显格式。验证常量时间比对，密文与掩码绝不落日志。
2. **机器面 token**：与内部 JWT 同 RSA 钥、独立 audience `Server|subsystem` + header typ 双重隔离；DEBUG 7d/RELEASE 2h；refresh（machine_refresh 7d）轮换免重发密钥，无状态不落库，吊销=刷新时回库重验。
3. **实时吊销**：中间件每请求回库校验（停用 403/删除 401）；停用同时清除在线集合。
4. **合并模型（原分立决策作废）**：子系统与应用接入同表 `access_app`（Level=system，AppType 分型）、同管理面 `/api/subsystem/*`、同 token 换取 `/api/subsys/token`、同协作面 `/api/subsys/**`；差异仅：子系统=自填 appid+回调+团队/组织授权+在线监测，应用接入=自动 appid+全量资源无配置。**资源范围分档（SystemApiKeyScopes）已删除**——任一系统级接入全量访问协作面资源。
5. **appid 语义**：子系统 root 自选（`^[a-zA-Z][a-zA-Z0-9_-]{1,39}$`，禁 `moai-` 保留前缀）创建后不可改；**应用接入为结构化自校验 appid**（公网防扫描）：`moai-sa-` + Base64Url(实体 Guid 16B + HMAC-SHA256 截断 4B) = 35 字符，HMAC key 由 SystemOptions.AES 派生（`ISubsystemAppIdCodec`，更换 AES 会使全部结构化 appid 失效）——中间件本地校验真伪并反解主键按 Id 点查，伪造/打错/扫描请求不打库（蓄意构造合法 appid 需 2^32 次本地尝试/条）；**存量随机格式（40 字符）按长度分派**继续走 Key 等值查询，两格式并存长期兼容；软删除释放可复用；列表中应用接入仅回显 keyPrefix（appid=直连凭证不回显原文）。
6. **授权范围=团队维度∪组织维度**（仅子系统，SSO 门禁）：`allTeams`/`specifiedTeams`（空清单=仅组织授权）+ org_grant 方向 self/up/down，任一命中即放通；root 列表回显 authorizedTeams/authorizedOrgs（名称缺失回退 #id）。
7. **三面路由隔离**：协作面 `/api/subsys/*` 独立 openapi（/openapi/subsys.json 全环境暴露）；管理面与用户面走内部 v1 JWT。
8. **委托 SSO**：MoAI 当简化 IdP——登录用户 `POST /api/subsystem/sso/code` 换一次性委托码（Redis 60s 原子消费）；机器面 `POST /api/subsys/sso/exchange` 兑换用户委托 token（access 2h/refresh 7d，typ=subsystem_user_*）；签发、兑换、刷新与用户请求均复查团队∪组织准入，access/refresh 绑定同一可撤销委托会话。**仅子系统行可参与**（应用接入行 appType 过滤 404，且无基地址）。**基地址 + 固定回调路径（2026-11-30 改造，原「多回调地址白名单」决策作废）**：子系统接入只登记一个基地址（origin），回跳地址恒为服务端拼接的「基地址 + `/sso/callback`」（`SubsystemBaseUrl`，路径为 MoAI 协议、子系统必须实现该路由）；引导跳转 `/sso/authorize?client=<appid>&state=<可选>`，**`redirect_uri` 参数全链路废弃**（跳转 URL 与请求体中出现一律忽略不报错）。基地址入库与使用全程经 `Uri` 强解析重组：拒绝非 http(s)、userinfo（`@` 陷阱）、非根路径、query、fragment 等套层成分，输出规范 origin（host 小写、默认端口归一）；存量未迁移行回退解析 callback_urls 首项 origin。测试/生产多环境 = 分别创建接入（一条接入一个基地址）。
9. **前端单列表**：`/admin/integrations` 一个列表承载两类接入（类型列区分），新建时类型 Radio（编辑锁定）；应用接入新建即用，子系统展开回调与授权配置。
10. **接入头像**（子系统与应用接入通用，[@SUB-S67](./bdd.md#sub-s67)~[@SUB-S70](./bdd.md#sub-s70)）：照插件/应用头像同款模式——前端 `AvatarUpload` 选图即压缩直传存储（pre_upload_image→PUT→complate_url），弹窗内暂存 objectKey，**随 Create/Update 命令一并登记**（无独立 avatar 端点，取消弹窗即放弃）；Handler 经 `SubsysAvatarGuard` 校验 objectKey 已完成上传登记（伪造/未完成 404）；Update 语义 null=不修改（停用切换等调用不受影响）、非空=校验后替换。列表名称列 36px 头像展示，`SubsysAppItem.avatarPath` 回显。存量库补列：[asserts/access_app_avatar.sql](../../asserts/access_app_avatar.sql) + 启动幂等 DDL。
11. **访问用户 token 颁发（2026-11-13，[../app/sdd.md](../app/sdd.md) 决策 D57）**：新增 `POST /api/subsys/system/app-tokens`（`SystemAppAccessController`，`SystemFaceGuard` 门禁，任一系统级接入可用）——入参 `{appId, oauthProviderId, oauthSub, oauthUnionId?, nickName?}`，按 `user_oauth_connection`（同渠道 sub 或 unionId 任一命中）换算站内用户：未绑定时本次请求自动建户并绑定（响应 `userCreated=true`，已绑定返回 `userCreated=false`）、多匹配 409、用户禁用 403、目标非内部应用 400、未发布/访问点关闭 403。签发 `typ=normal` 外部 JWT（sub=站内用户 id、claim appid 绑定单应用、`tokenType=accessuser`），响应回显 `userId/userName/nickName/appId`；刷新按库重验用户未禁用 + 应用发布 + 访问点开启。**注意 404 是业务拒绝不是资源不存在泄露**（不绑定即拒绝，符合「没有用户必须先建用户」的产品语义）。用户 upsert 同步扩展 `oauthProviderId/oauthSub/oauthUnionId` 与响应 `oauthBound`，绑定冲突在写用户前校验。
12. **进入前预检（2026-11-15）**：`POST /api/subsystem/sso/check`（`[AllowAnonymous]`，`QuerySubsystemSsoAccessCommand`）——在跳转登录页与回跳子系统之前判定可用性，前端据 `reason` 决定直接展示错误 / 先登录 / 继续签发，**不可用与未授权一律不发起回跳**。预检顺序：子系统存在且启用（不存在/停用/未配置基地址统一 `unavailable`，匿名可调用时不泄露具体状态）→ 指定团队范围至少存在一项团队或组织授权（`no_grants`）→ 匿名返回 `login_required` → 登录用户按团队∪组织授权判定（`ok` / `not_authorized`）。用户授权判定与委托码签发共用 `SubsystemSsoAccessRules`，避免两处口径漂移；`sso/code` 仍做最终校验（预检不削权）。（2026-11-30：随基地址改造移除 `redirect_uri` 精确匹配环节与 `callback_mismatch` 原因码。）
13. **事件通道自描述与目录（2026-11-15）**：事件契约的「路径/信封版本/补发窗口」由服务端响应回显（token/info 的 `events` 块），事件名与载荷字段由 `/api/subsys/events/catalog` 机器可读下发；二者同源于 `SubsystemEventContract` + `SubsystemEventCatalog`，避免客户端与文档各写一份。REST 补发支持按事件名/前缀过滤并提供 `nextCursor`，过滤在取 limit 前完成；服务端订阅过滤仍列为后续项，当前客户端可用本地过滤 + 去重降低回调噪音。
13. **用户面门户（2026-11-15）**：`GET /api/subsystem/available`（登录用户，`QueryMySubsystemsCommand`）下发**当前用户可进入的子系统**——启用中 + 已配置基地址（未配置=未开放登录、无法进入）+ `SubsystemSsoAccessRules` 判定放通（团队范围∪组织授权，与预检/签发同源）。前端侧边栏「子系统」菜单按列表**非空才出现**（无权限用户看不到入口），`/subsystems` 页面以卡片展示头像/名称/描述，点击进入直接复用 `/sso/authorize?client=<appid>`（预检→签发委托码→回跳），不新开一套登录通道。管理面 `/subsystem/list`（root）与用户面 `/subsystem/available`（登录用户）分离，用户面不返回密钥/基地址/授权配置等管理字段。

14. **服务间 mesh token 体系（2026-12-01）**：MoAI 是唯一签发方（token authority），机器 token 升级为「全网通用」——同一个 token 可请求 MoAI 机器面（/api/subsys/**）与**任意子系统开放面（/api/open/**）**，格式不变（RSA、aud=`Server|subsystem`、typ=access_token、claims appkey/scopes）。子系统验证=公钥验签，**不回连 MoAI 查库**：公钥经 `GET /api/subsys/mesh/public-key`（匿名，进 /openapi/subsys.json，SDK 同步生成强类型方法）**按需惰性获取**——首次验签时拉取一次存内存，验签失败重拉一次再验（兜底换钥，keyId=模数 SHA256 前 16 hex）；响应同时下发 iss/aud 供验签参数配置。短时效即吊销（2h/DEBUG 7d），强制下线走既有事件推送（subsys.access_app.status_changed/deleted，子系统本地拉黑 appid）；refresh token 仅 MoAI 的 /token/refresh 接受，开放面不认。MoAI 出站调用子系统=**自签 token**（`SubsysSelfTokenProvider`，常量身份 appid=`moai-platform`、scopes 空=全量，内存缓存到期前 10min 换发；不存在接入行，开放面 caller 白名单可据此识别平台）。scope 目录 `SubsystemScopes`：ai:invoke / sso:delegate / models:read / users:read / teams:read / org:read / messages:send / notifications:send / events:subscribe / capability:invoke / app-tokens:issue / self:manage；录入经 `SubsystemScopeGuard` 归一（目录外丢弃）。
15. **子系统模型网关（2026-12-01，OpenAI Responses 兼容）**：MoAI 只提供模型调用面、不提供 agent/会话编排——子系统自建 agent，经 `POST /api/subsys/ai/v1/responses` 直调模型（协议翻译到内部 IChatClient，任意已接入渠道可用；支持 stream SSE 与非流式 JSON；2026-12-02 v2 起透传 tools 函数声明（只声明不执行，模型发起 function_call 原样回传，工具循环编排由子系统自建；previous_response_id/store 仍不在能力内，协议见 docs/protocol/model-gateway.md v2））。请求头：`X-Moai-Team-Id`（必填，模型授权/配额团队，须在接入团队范围内）、`X-Moai-On-Behalf-Of`（可选 MoAI userId，审计归属真实用户，缺省归属子系统）。审计：`AiModelUseType.Subsystem=5`，use_resource_id=access_app.id，走既有 Redis→Hangfire→ai_model_token_audit/resource_usage 管道；**无会话、无消息落库**（每次请求自包含全量上下文，历史由子系统页面自管）。限流：每接入 60s 固定窗口 120 次（Redis，429 rate_limit_exceeded）；LastUsedTime 节流刷新（60s）。实现：`src/ai/MoAI.AI.Core/SubsysGateway/`（端点 mapper + Responses 协议翻译 + SubsystemModelUsageChatClient），鉴权/scope 由 SubsysAccessMiddleware 承担。
16. **子系统能力开放面协议（2026-12-01）**：子系统在基地址同源暴露统一开放面 `/api/open/**`（供 MoAI 与其它子系统调用）：`GET /api/open/capabilities` 返回 `{subsystem:{name,description}, capabilities:[{id,name,description,tools:[{name,title,description,inputSchema}]}]}`（**`inputSchema` 为 JSON Schema 文本字符串**——序列化后的 Schema JSON 而非嵌套对象，缺省=无参；stub/联调见 [local-dev/subsys-capability-e2e.mjs](../../local-dev/subsys-capability-e2e.mjs)）；`POST /api/open/mcp` 为 Streamable HTTP 无状态 MCP endpoint（工具=能力清单 tools）。鉴权=mesh token + `capability:invoke` scope（可选 caller appid 白名单）。**子系统不实时注册能力**：MoAI 经探测代理（自签 token，在线 5min/离线 30s 缓存）按需拉取；团队面 `GET /api/team/{teamId}/subsystem/capabilities`（概览）与 `/{subsystemId}/capabilities`（清单）代理子系统，团队可用口径与 QueryTeamAvailableSubsystemsCommand 一致（启用 + TeamScope∪团队授权）。团队应用绑定：`app_agent_config.subsystem_tools` JSON 列（`[{subsystemId,capabilityId,tool}]`，保存校验子系统须该团队可用），运行时 `SubsystemAppToolProvider`（Order=15）装配 Kind=`subsystem` 工具（进入 RequireApprovalKinds 审批闸），调用经 `SubsystemMcpCallService` 走开放面 MCP（自签 token 连接头），工具名 `{子系统名}_{工具}` 防跨子系统冲突；子系统离线时静默跳过其工具。**共享服务端组件**（`clients/MoAI.Subsystem.Client/Mesh/`，子系统侧复用）：`MeshTokenValidator`（惰性公钥缓存验签）+ `OpenFaceAuthMiddleware`（路径前缀/scope/白名单拦截）+ `MeshCallerContext`。

### 11.1 访问用户 token 的调用方边界（2026-11-13）

`POST /api/subsys/system/app-tokens` 不是团队级接入能力：`access_app.level=system` 的两种接入类型（`AppType=app` 系统级应用接入、`AppType=subsystem` 系统级第三方系统）均可自动创建 MoAI 用户、绑定第三方身份并颁发内部应用访问用户 token，接口和权限一致，仅业务用途不同。团队级 `moai-ac-` 接入在 `/api/subsys/**` 层即被拒绝。

### 8.1 基地址协议与防套层（2026-11-30）

子系统基地址是**子系统对 MoAI 的唯一对外入口声明**，两个消费方：① 委托 SSO 回跳（基地址 + `/sso/callback`，MoAI 前端再把 code/state 以查询参数追加）；② 后续子系统服务能力调用（MCP，本期不做，地址复用）。防「回调地址里多套一层」的规则全部落在 `SubsystemBaseUrl`（Shared 层）：

- **录入强校验**：`Uri.TryCreate` 绝对解析 + 重组，拒绝非 http(s)、userinfo（`https://evil.com@trusted.com`）、非根路径、query（`?next=`）、fragment（`#`）；输出规范 origin（host 小写、默认端口归一），绝不信任原始字符串。
- **回跳恒拼接**：`BuildCallbackUrl(origin)` = origin + 常量 `/sso/callback`；`redirect_uri` 参数全链路废弃（忽略不报错），不存在「子系统自带回调地址」的入口。
- **同源钉扎**：Hub Origin 校验（机器通知与用户委托两处认证 Handler）与存量兜底统一走 `IsSameOrigin`/`GetEffective`（后者：base_url 优先，空则解析 callback_urls 首项 origin，再空=未开放登录）。
- **SsoCallbackUrl 回显**：列表/自省响应由服务端拼好完整回调地址，前端不自行拼接。

## 事件推送（已实现，2026-11-15）

系统级接入需要感知用户/组织/团队/自身授权变化。设计采用独立机器端 SignalR Hub `/hub/subsys`（机器 token 鉴权、按 appId 分组、Redis backplane 多实例），业务 Handler 经 `IAccessEventPublisher` 发事件，MQ 异步推送，Redis 分代事件索引（Hash+ZSet，同实体只留最新）负责短时断线补发，全量对账兜底；**事件可带主体/关联 ID 与轻量上下文（单个 ID 数组 ≤50），但不推实体快照、大列表与业务正文；超出上限退化为计数 + `truncated`，接收方回查 MoAI 取详情**。

接口面配套（2026-11-15 补齐）：

- **通道自描述**：`POST /api/subsys/token` 与 `GET /api/subsys/info` 回显 `events: { hubPath, restPath, catalogPath, schemaVersion, retentionDays, maxReplay }`，客户端不硬编码路径/版本。
- **事件目录**：`GET /api/subsys/events/catalog` 返回机器可读的事件名/受众（all/target/control）/data 字段名，事件名 append-only 且目录唯一性由单测守护。
- **补发过滤与游标**：`GET /api/subsys/events` 支持 `event`（精确）/`eventPrefix`（前缀），过滤先于 limit 截断；响应回显 `nextCursor`，命中超限或扫描截断时均可继续翻页；`event+eventPrefix` 同传或 limit 越界 400。

事件目录、载荷规则、回查映射、鉴权与触发点见 [access-events.md](./access-events.md)。

## 消息协作面

- `SystemMessageController` + `SendSubsysMessageCommand` + `SubsysMessageAudienceResolver`：全员/人员/多团队/组织 self/up/down 包含并集减排除并集，批量查询去重，只投递启用用户；来源固定 `subsystem:{接入id}`，不写临时组织授权。组织方向共用 `OrgRoleScopeMatcher`。
- 发送允许全部系统级接入、受众可达全平台；128KiB 请求、每侧人员≤1000/团队≤100/组织≤100，30次/分钟/接入；单次落库事务，MQ每500人分批，非幂等POST不自动重试。
- 浏览器以通用 SSO 用户 access 直连普通用户 API 与 `/hub/subsys-notifications`，`SubsystemUser` 独立方案严格校验签名/类型/受众、原始版本、当前准入及会话撤销；转换标准用户上下文，业务权限仍由原服务控制，不接受机器或 refresh。通知无专属 token，Hub 自动订阅本人，逐投递重验准入/版本/会话，Origin 与注册基地址同源（scheme+host+port）才放行；普通站内 Hub 不接收委托。
- `IUserEventSink` 从原消息消费旁路分发仅 `message.new` 信号，不含正文；跨实例经现有backplane定向到订阅连接。未读数支持批量回查，仅返回获准用户，不提供消息内容；消息仍只存原表，无新schema。

## 后续规划（本期不做）

- OSS 预签名代理与配额；用户委托已接入普通用户 API，仍受各业务资源授权控制。子系统服务能力（MCP）调用已落地（2026-12-01，决策 16，复用基地址）；模型网关自动审批白名单（subsystem 工具进 executionSettings.toolApproval）与网关配额管理列为后续项。

## 已知问题

- token 换取端点无独立限流（靠 PBKDF2 校验成本 + 网关层兜底）。
- 心跳 ZSET 读脚本为读时惰性清理，极端高频读下多一次 ZREMRANGEBYSCORE（量级可忽略，无后台任务）。
- 事件补发索引按 UTC 天分代、同实体同类事件只保留最新一条、旧代 2 天过期，不是持久审计；跨天/游标失效/Redis 重启/补发超限时接收方收到 `resync_required`，需全量对账（见 [access-events.md](./access-events.md)）。
- 密钥重置只影响后续 token 换取，已签发的 access token 在自然过期前仍可用；停用/删除仍即时拒绝。
- 开放面子系统验签仅靠签名/时效（不回连 MoAI）：停用/删除依赖事件推送及时拉黑，未订阅事件的子系统在 token 自然过期前仍可调用开放面。
- moai-platform 自签 token 的 scopes 恒为全量（不存在接入行），依赖子系统开放面自身的白名单/范围控制收权。

快速模式按模型能力转换；GLM 5.3 保留必需思考并降低推理强度，避免渠道立即拒绝。契约见 [模型网关](../protocol/model-gateway.md#2-端点)。
