# 应用管理模块设计规格（SDD）

> 关联：[SDD](./sdd.md) ｜ [BDD](./bdd.md) ｜ [TDD](./tdd.md) ｜ [SOP](./sop.md) ｜ 上游：[../team/sdd.md](../team/sdd.md) ｜ 证据：[local-dev/app-e2e.mjs](../../local-dev/app-e2e.mjs)

- 日期：2026-09-10（2026-09-11 增补：创建/编辑支持头像与外部开关；2026-09-11 增补：应用改卡片展示 + 应用管理页可配置插件/知识库/提示词；2026-09-11 增补：管理页改**单页左右分栏**并支持**对话模型**选择；2026-09-13 增补：**内部/外部应用区分**（`is_external` / `is_auth` / `is_public`）+ 「外部应用」团队分区 + 平台公开应用广场；2026-09-14 增补：**应用工作台**（左侧菜单：配置/日志/监控，外部应用 + 访问点占位）+ **Redis 调试会话**（左配置、右调试，未发布可调试、不落库不计用量）；2026-09-14 增补：**外部 token 体系**（`external_user` 表 + 应用/用户/匿名三类 token + `/api/teamres` 拦截器，见 §2.2/§4/D30~D33）；2026-09-16 增补：**会话专家提示词**（`app_agent_session.prompt_id` + 绑定接口 + 对话页右侧专家侧边栏，见 §2.1/§5.4 与 @AP-S44/@AP-S45）；2026-09-17 增补：**对话开场白**（`app_agent_config.opening_statement/-enabled` + 应用详情下发 + 聊天页/调试面板新会话展示，见 §2.1/§5.4 与 @AP-S46/@AP-S47）；2026-09-19 增补：**应用默认技能**（`app_agent_config.skills` 改默认语义，用户技能勾选仅限默认范围，见 [../skill/sdd.md](../skill/sdd.md) §9）与**工作台「信息」分区**（Agent 应用左侧菜单新增，基础信息自配置分区拆出，见 §5.4 与 @AP-S49）；2026-09-20 增补：**发布配置快照双轨**（`published_config`/`status` 快照列，发布即快照、保存只落草稿，正式会话/详情/落库压缩按快照执行，见 §2.1 与决策 D42、@AP-S54）；2026-09-20 增补：**对话附件**（输入卡上传文档/图片 → Maomi.ToMarkdown 提取注入消息文本，见 §4 与 §5.4、@AP-S55/@AP-S56）；2026-09-20 增补：**快捷输入**（`app_agent_config.quick_inputs` 管理员自定义 ≤10 条，应用详情随开场白下发，聊天页欢迎态点击即发送；输入框默认三行、移除欢迎态副标题，见 §2.1/§5.4、决策 D43 与 @AP-S57/@AP-S58）；2026-09-20 增补：**重新发布入口**（已发布且有草稿变更时，工作台头部主按钮 + 配置区警告条 action，复用发布接口把草稿推入快照，见 §5.4 与 @AP-S59）；2026-09-20 增补：**专家选择并入应用设置**（右上角独立专家入口移除，设置面板加宽至 380px、分区重排为 专家→技能→工具审批，会话内切换专家改经设置保存生效，见 §5.4 与 @AP-S44）；2026-09-20 增补：**图片附件多模态注入**（图片不再只以链接文本附带，后端 `ChatAttachmentImageChatClient` 装饰器在发往模型前把图片标记块转为 image/* DataContent 字节内联，图片块格式改带 objectKey 属性 + 裸下载地址，见 §4 与 §5.4、@AP-S64）；2026-09-26 增补：**应用接入 key 知识库功能范围**（`access_app.scopes` default 6=读写，签发 token 范围取接入勾选、可配空=纯对话接入，asserts/access_app_scopes.sql，见 [../gateway/sdd.md](../gateway/sdd.md) 与 [@AP-S73](./bdd.md#ap-s73)）；2026-09-26 增补：**团队接入 key 换外部 token**（`/external/token` 新增 `apiKey` 凭证（moai- 前缀，与接入 key 互斥），token 携带 keyid/scope 声明，知识库范围取 key 勾选并随刷新重验，见 [../gateway/sdd.md](../gateway/sdd.md) 与 [@AP-S72](./bdd.md#ap-s72)）；2026-09-26 增补：**key 直连外部接入**（`/api/teamres` 认证中间件接受 Bearer/x-api-key 直接携带 `moai-ac-`/`moai-` key，团队资源免换 token 按 key 范围放行；需授权应用会话面仅限外部用户 token；应用接入 key 直连会话以「直连会话身份」承载归属，见 D47 与 [@EA-S15](./bdd.md#ea-s15)~[@EA-S17](./bdd.md#ea-s17)）；2026-09-27 增补：**团队接入 key（moai-）下线**——`/external/token` 移除 `apiKey` 凭证与 `keyid` claim，key 直连仅接受 `moai-ac-`，`team_api_key` 表删除（asserts/team_api_key_drop.sql），见 [@AP-S72](./bdd.md#ap-s72)、[@EA-S19](./bdd.md#ea-s19) 与 [../gateway/sdd.md](../gateway/sdd.md)）；2026-10-05 增补：**会话标题自动提炼**（首轮对话落库时由应用绑定的对话模型从用户提问提炼 ≤20 字标题，失败回退原文截断，见 §4 与 [@AP-S76](./bdd.md#ap-s76)）；2026-10-08 增补：**多会话并行**（对话页消息/流式态/流程执行过程按会话 id 分桶，切走不打断、切回恢复实时现场；自主导航回声窗口防 URL 恢复副作用误判，见 §5.4 与 [@AP-S88](./bdd.md#ap-s88)）；2026-10-27 增补：**发布/撤回发布交互收敛与联动下架**（工作台头部只保留发布/重新发布单按钮，撤回发布移入「上架管理」分区；`UnpublishAppCommandHandler` 撤回发布时清 `is_public` 并撤下待审上架申请——发布=团队内可用最新版，上架=全平台可用，见 §5.4、[@AP-S59](./bdd.md#ap-s59)/[@AP-S92](./bdd.md#ap-s92)/[@AP-S96](./bdd.md#ap-s96)）；2026-10-27 增补：**安全设置并入配置收缩卡片**（Agent 应用移除独立「安全」菜单，「内容脱敏」为「配置」第六张收缩卡片、默认收起仅 Admin+ 可见，随页面「保存设置」与主配置一次提交；流程应用「配置」二级菜单保留安全页，见 §5.4 与 [@AP-S80](./bdd.md#ap-s80)）；2026-10-27 增补：**「日志」Tab 容器化**（日志默认 / 安全事件 / 使用分析三 Tab 懒加载，原「监控」分区并入使用分析 Tab、菜单移除，旧 `/monitor` 深链落到使用分析；用量接口活动统计修复 EF `GroupBy(1)+Distinct().Count()` 翻译出的 PostgreSQL 42601 非法 SQL，见 §5.4 与 [@AP-S43](./bdd.md#ap-s43)/[@AP-S80](./bdd.md#ap-s80)））
- 2026-11-13 增补：**外部应用授权退役 + 内部应用访问点身份穿透**——`is_auth` 字段接收后完全忽略（外部应用一律匿名开放）；内部应用也可配置访问点，访问点须持访问用户 token（站内真实用户）访问，公开配置下发 AG-UI API 地址；系统协作面新增 `POST /api/subsys/system/app-tokens`，按第三方登录绑定把第三方 id 换算为站内用户 id 并颁发绑定单应用的访问用户 token；用户同步接口支持携带 oauth 绑定；第三方连接器新增 `is_visible` 隐藏开关（见决策 D57）。
- 状态：数据库 + 后端 API + 前端团队内页面（应用卡片列表 + 应用管理页 + 外部应用分区 + 应用广场）已实现；**发布**（`publish_status`/`publish_time`）与会话 CRUD 已实现；Agent 应用的**会话运行**（对话/上下文/知识库 RAG）见 [../ai/sdd.md](../ai/sdd.md)；**外部 token 体系与外部会话/对话端点（/api/teamres/agent/*）**已实现（D39，见 [外部应用/接入设计](../superpowers/specs/2026-09-13-external-app-and-access-design.md) 与 [访问点设计](../superpowers/specs/2026-09-14-access-point-design.md)）
- 领域：`src/app`（Shared/Core/Api），前端 `ui/src/pages/teams/apps`（团队页「应用」分区 + 应用管理页）
- Schema 真源：库表现状 + `src/database/MoAI.Database.Postgres/Data/App*.cs`（脚手架逆向生成）；原 `asserts/app.sql` / 库表 `app_agent_*` 已随仓库 DDL 清理移除

## 1. 目标

应用是**团队下的产物**，入口也只存在于**团队之内**：进入「团队」→ 某个团队 → 「应用」分区，**团队管理员（Owner/Admin）**在此创建应用并指定应用类型，随后管理/配置应用；**普通成员（Member）进入团队只能使用**——可见分区仅 信息 / 应用 / 知识库，看不到成员、网关、插件、变量、设置这些管理分区，也进不到应用配置。本期交付：应用管理与基础信息（名称、描述、头像、「允许外部使用」）、**应用卡片列表**，以及 **Agent 应用管理页**（左栏基础信息，右栏对话模型、系统提示词、允许使用的插件与知识库）；Agent 应用的会话运行与流程应用的差异化配置留待后续。

> 侧边栏**不再有**一级「应用」菜单（`nav.app`、`/app` 路由与 `ui/src/pages/apps` 页面均已移除）：跨团队的应用聚合页把「管理」放到了团队之外，与「应用属于团队」相悖。

## 2. 数据模型

- `app`：`id(uuid) / name(20) / description(255) / team_id(int) / is_public / is_disable / classify_id / is_external / is_auth(已退役，恒 false) / app_type / avatar(255) / publish_status / publish_time / ` 审计四件 + `is_deleted(bigint)`。
- **应用类型** `app_type`：`0=Agent 应用`、`1=流程应用`（`MoAI.Database.Enums.AppType`，成员带 `JsonPropertyName("agent"/"workflow")`，接口出参为字符串）。
- **内部/外部应用（D23，2026-11-13 由 D57 收敛）**：`is_external` 唯一区分——`false`=内部应用，`true`=外部应用。
  - 内部应用：团队内使用；`is_public=true` 且已发布时，平台内任意登录用户可在**应用广场**发现与使用；可配置**访问点**（身份穿透入口），须持访问用户 token 访问 `/api/teamres` 接入面。
  - 外部应用：仅外部用户/匿名使用，**内部用户不可见**（`QueryApps` 固定过滤 `is_external=false`）；**一律匿名开放**（`is_auth` 已退役，字段接收后忽略、列恒 false），凭 appId 匿名换外部 token；应用接入 key 仅保留团队资源用途，不再换外部用户 token。
  - 组合约束：外部应用 `is_public` 必须为 false（非法 400）；`is_auth` 不再参与校验。
  - **废弃 `enable_foreign`**：已从实体/配置/命令/DTO/前端移除（库列一并删除）。
- 名称在**团队未删除范围内唯一**（应用层校验，重名 409）；`app` 表无 partial 唯一索引（沿用既有表设计，冲突由 Handler 兜底）。
- **应用收藏** `app_favorite`：`(app_id, user_id)` 唯一（活跃行部分唯一索引 `WHERE is_deleted=0`），应用广场收藏置顶排序的数据源；取消收藏=软删，见「增量设计（2026-11-04：应用收藏）」。
- 审计属性由 `DatabaseContext` 审计钩子自动注入；`is_deleted` 沿用 legacy **bigint**（0=未删除）。
- 与既有 `app_chatapp` / `app_workflow_design` 等 legacy 表无关联，本期不读写它们。

### 2.1 Agent 应用配置与会话（库表 `app_agent_*`）

> 取代 legacy `app_chatapp` / `app_chatapp_chat` / `app_chatapp_chat_history`（三表废弃、不再读写）。
> 实体：`AppAgentConfigEntity` / `AppAgentSessionEntity` / `AppAgentMessageEntity`（`MoAI.Database.Entities`）。

**`app_agent_config`｜Agent 应用配置（与 app 1:1）**

| 列 | 类型 | 说明 |
|---|---|---|
| `id` | uuid PK | 配置ID |
| `team_id` | int | 所属团队，冗余用于团队维度过滤 |
| `app_id` | uuid | 所属应用（→ `app.id`），partial 唯一（`is_deleted = 0`）保证 1:1 |
| `prompt` | varchar(4000) | 系统提示词 |
| `model_id` | **uuid** | **默认对话模型**（→ `ai_model.id`），必须属于 `model_ids` 可选列表（2026-11-04 语义升级，见决策 D48） |
| `model_ids` | text | 开放给用户选择的可选模型ID JSON 数组（元素为 `ai_model.id`，uuid 字符串，含默认模型，≤20 个），空 `[]` 时运行时归一为仅默认模型（2026-11-04 增补，存量库见 `asserts/app_agent_config_model_ids.sql`，决策 D48） |
| `wiki_ids` | text | 绑定知识库ID JSON 数组（元素为 `wiki.id`，int），空 `[]` |
| `plugins` | text | 绑定插件ID JSON 数组（元素为 `plugin.id`，uuid 字符串），空 `[]` |
| `graph_ids` | text | 绑定知识图谱ID JSON 数组（元素为 `knowledge_graph.id`，整数，**仅本团队托管图**），空 `[]`（2026-09-22 增补，SP-A；存量库见 `asserts/app_agent_config_graph_ids.sql`） |
| `workflow_apps` | text | 绑定为工具的流程应用ID JSON 数组（元素为 `app.id`，uuid 字符串，须为本团队已发布流程应用），空 `[]`（2026-09-20 增补，存量库见 `asserts/app_agent_workflow_apps.sql`，决策 D44） |
| `skills` | text | 应用默认使用的技能ID JSON 数组（元素为 `skill.id`，uuid 字符串），用户可在应用设置中取消勾选（语义见 [../skill/sdd.md](../skill/sdd.md) §9） |
| `execution_settings` | text | 对话参数 JSON 对象（temperature/topP/maxTokens…），空 `{}` |
| `opening_statement` | varchar(4000) | 对话开场白内容，空 `''`（2026-09-17 增补，存量库见 `asserts/app_agent_opening_statement.sql`） |
| `opening_statement_enabled` | boolean | 是否启用对话开场白，默认 `false` |
| `quick_inputs` | text | 快捷输入列表 JSON 数组文本（管理员自定义，聊天页欢迎态点击即发送），空 `[]`（2026-09-20 增补，存量库见 `asserts/app_agent_quick_inputs.sql`，决策 D43） |
| `published_config` | text NULL | 发布配置快照 JSON（camelCase 全字段），发布时写入；null=从未发布，存量已发布应用回退实时配置（2026-09-20 增补，存量库见 `asserts/app_agent_published_config.sql`，决策 D42；流程应用人设三件套（prompt/opening_statement/quick_inputs，prompt 经 sys.prompt 供节点引用）有意义，随流程发布一并快照，2026-11-05 更新） |
| `status` | smallint | 配置状态，0=草稿有未发布变更 1=草稿与已发布一致（2026-09-20 增补） |
| 审计四件 + `is_deleted` | | bigint 软删除 |

**`app_agent_session`｜会话列表**

| 列 | 类型 | 说明 |
|---|---|---|
| `id` | uuid PK | 会话ID |
| `team_id` / `app_id` | int / uuid | 归属团队与应用 |
| `title` | varchar(100) | 会话标题，默认「未命名标题」 |
| `prompt_id` | int | 绑定的专家提示词（→ `prompt.id`），**0=未绑定**（2026-09-16 增补，存量库见 `asserts/app_agent_chat.sql`） |
| `last_model_id` | uuid | 最近一轮对话实际使用的模型（→ `ai_model.id`），对话端多模型切换后随轮更新，空=从未对话；用量回显（context-usage）优先取它（2026-11-04 增补，存量库见 `asserts/app_agent_session_last_model.sql`，决策 D48） |
| `user_type` | int | `MoAI.Infra.Models.UserType`：0=识别不到 1=外部用户 2=外部应用 3=内部普通用户 |
| `input_tokens` / `out_tokens` / `total_tokens` | int | 会话 token 累计 |
| `last_message_time` | timestamptz | 最后消息时间，**会话列表按此倒序** |
| `create_user_id` | bigint | 会话归属用户 |
| 审计四件 + `is_deleted` | | bigint 软删除 |

索引：`(app_id)`、`(team_id)`、`(app_id, create_user_id, last_message_time DESC)`。

> **专家提示词（2026-09-16 增补）**：会话可绑定一个提示词作为「专家」。绑定接口 `PUT /app/session/{sessionId}/prompt`（0=清除），创建会话 `POST /app/{appId}/session` 请求体可直接带 `promptId`。可用性规则：本人个人提示词（`team_id=0`）或会话所属团队提示词，其余 404；非归属用户 404；校验失败**不产生会话**。运行期由 `AppAgentDispatcher` 读会话行 `prompt_id` 传入 `AppAgentFactory`，专家内容**追加在应用系统提示词之后**拼成 `ChatOptions.Instructions`（提示词已被删除时静默降级为仅应用提示词）；飞书入口与 Redis 调试会话暂不传专家。场景见 [@AP-S44](./bdd.md#ap-s44)/[@AP-S45](./bdd.md#ap-s45)。

**`app_agent_message`｜会话消息（对话历史）**

| 列 | 类型 | 说明 |
|---|---|---|
| `id` | uuid PK | 消息ID |
| `session_id` | uuid | 所属会话（→ `app_agent_session.id`） |
| `seq` | int | 会话内序号，从 1 递增，**决定顺序**（不依赖时间戳/UUID） |
| `role` | varchar(20) | `system` / `user` / `assistant` / `tool` |
| `content` | text | 正文，空串=无文本（纯工具调用消息） |
| `completions_id` | varchar(50) | 模型一次补全的标识，同次补全多条消息共用 |
| `tool_calls` | text | assistant 请求的插件/函数调用 JSON 数组 |
| `tool_call_id` | varchar(50) | `role=tool` 回填 `tool_calls[].id` |
| `reasoning` | text | 模型推理内容（思维链） |
| 审计四件 + `is_deleted` | | bigint 软删除 |

索引：唯一 `(session_id, seq)`（同时覆盖按会话前缀查询）。

**绑定关系**：`wiki_ids` / `plugins` 在配置表内以 JSON 文本承载（一表搞定，不建关联表）。绑定对象必须是**该团队有权访问**的知识库/插件——校验放在应用层（wiki 按 `team_id`、plugin 按 `plugin.is_public` 或 `plugin_team_authorization` 授权），**不建物理外键**（仓库约定）。

### 2.2 外部用户（库表 `external_user`）与外部 token（D30~D33）

- `external_user`：`id(bigserial)` / `team_id(int)` / `app_id(uuid null, 授权应用)` / `access_app_id(uuid null, 来源接入)` / `external_user_id(varchar128)` / `nickname(varchar100)` / 审计五件套。partial 唯一索引 `(access_app_id, external_user_id) WHERE access_app_id IS NOT NULL AND is_deleted=0`——同一接入下同一外部身份复用同一行（继承会话与消费）；匿名身份（无接入）不受约束。DDL：[asserts/external_app.sql](../../asserts/external_app.sql)。
- **双 audience 隔离（D30）**：外部 token 与内部 JWT 同一 RSA 私钥签发，但 audience 为 `SystemOptions.Server + "|external"`；内部 JwtBearer（aud=Server）天然拒绝外部 token，外部 scheme 也拒绝内部 token——**两类 token 都不能互串**（EA-S1/S3）。
- **四类 token（D31，2026-11-13 收敛）**：①**应用 token**（`typ=externalapp`）：仅凭 key 签发，主体=接入 id，授权范围=接入所在团队外部应用；②**匿名用户 token**（`typ=external`）：仅凭外部应用 id 签发（`is_auth` 已退役，历史需授权应用同样匿名开放），主体=`external_user.id`（`externalId/externalUserId`），claim `appid` 记录来源应用，会话归属外部身份；③**访问用户 token**（`typ=normal`，`tokenType=accessuser`）：系统协作面 `POST /api/subsys/system/app-tokens` 按第三方绑定换算站内用户后签发，sub=真实站内用户 id，claim `appid` 绑定**单个内部应用**，会话落 `UserType.Normal` 与站内账号合并；④**已退役**：key+appId+externalUserId 换外部用户 token（返回 400，身份穿透改走访问用户 token）。access_token 有效 2h（DEBUG 7d）、refresh_token 7d，响应 `{accessToken, refreshToken, expiresIn, tokenType(app/user), externalId?, externalUserId?, userId?, userName?, nickName?}`（long 序列化为字符串）。
- **刷新即重建授权（D32）**：refresh_token 只携带主体（sub/typ/appid），刷新时按库重建 claims——应用 token 删除接入即吊销；匿名 token 与接入解耦；访问用户 token 刷新时校验用户仍存在未禁用、目标内部应用仍发布且访问点开启（否则 401/403），刷新旋转出新 token 对。
- **拦截器（D33，2026-11-13 扩展）**：`ExternalController` 整体 `[AllowAnonymous]`（规避 convention 自动补 `[Authorize]` 与内部用户态中间件对外部 principal 的误判）+ 独立认证方案 `ExternalJwt`（`ExternalJwtBearerAuthenticationHandler`，AppApiModule 注册）；受保护端点标 `[ExternalAuthorize]`（`IAsyncAuthorizationFilter`，`AuthenticateAsync(ExternalJwt)`，解析出的 `ExternalTokenContext` 放 `HttpContext.Items`）。`ExternalAuthenticationMiddleware` 按应用类型分流：**外部应用**校验凭证归属团队 + 已发布未禁用（匿名开放）；**内部应用**仅接受访问用户 token（`SubjectType=Normal` 且 `UserId>0`），token `appid` 必须等于路由 appId，且访问点配置必须启用（关闭返回 403 `access_point_disabled`；非访问用户 token 按 404 不泄露存在性）。Handler 不感知 HTTP，会话归属以 `ExternalAppAccessValidator.EnsureSessionIdentity` 统一解析（Normal→真实用户 id / External→external_user.id）。

## 3. 角色与权限矩阵（Handler 层判定，依赖 team_user 事实）


| 操作 | Owner/Admin | Member | 非成员（内部用户） |
|---|---|---|---|
| 列表（内部应用） / 详情 | ✅ | ✅ | 404（公开应用详情除外，见下） |
| 创建（含指定应用类型、头像、`is_external`/`is_public`；`is_auth` 已退役忽略） | ✅ | 403 | 404 |
| 更新基础信息（名称/描述/公开开关） | ✅ | 403 | 404 |
| 设置头像（独立接口，编辑时即时生效） | ✅ | 403 | 404 |
| 外部应用列表 `/app/external/list` | ✅ | 403 | 404 |
| 平台公开应用列表 `/app/public/list` | ✅ | ✅ | ✅（需登录） |
| 查看已发布公开应用的详情 | ✅ | ✅ | ✅（`myRole=-1`） |
| 对已发布公开应用建会话 / 对话 | ✅ | ✅ | ✅ |
| 查询 Agent 应用配置 | ✅ | ✅ | 404 |
| 保存 Agent 应用配置（插件/知识库/提示词） | ✅ | 403 | 404 |

> 「非成员」列在**内部应用**上的旧规则是详情 404；新增例外：内部应用 `is_public=true` 且已发布、未禁用时，任意登录用户可只读详情、查自己的会话、建会话并对话。外部应用不进内部列表，走 `/api/teamres` 外部链路（匿名开放，访问点身份穿透见 D57）。

关键规则：

- 应用是团队资源，**创建权仅团队管理员**（区别于知识库：知识库同样是 Admin+ 创建）。
- 应用类型创建后**不可修改**（`UpdateAppCommand` 不含 `AppType`）。
- 非成员访问任意应用接口返回 404；Member 执行写操作返回 403。
- **Agent 应用配置读权限**：配置是「使用应用」的一部分，团队**成员可读**（与列表/详情同级）；写（改绑定与提示词）仍需 Admin+。
- **绑定越权返回 400 而非 403**：`wikiIds`/`plugins` 属于请求体内容而非角色问题——角色不合规是 403，内容是「团队无权使用的资源」是 400（`BusinessException` + `StatusCode=400`）。
- **仅 Agent 应用可配置**：流程应用调用保存返回 400（`app_workflow` 方案未定，不预置配置入口）。

## 4. API 契约（Controller 仅转发，鉴权判定在 Handler）

| 方法 | 路由 | 说明 | 出参 |
|---|---|---|---|
| POST | `/api/app` | 创建应用 `{teamId, name, description?, appType, avatar?, isExternal?, isAuth?(退役忽略), isPublic?}` | `SimpleGuid`（应用 id） |
| GET | `/api/app/list?teamId=` | 团队**内部**应用列表（固定 `is_external=false`，含 myRole、`isExternal/isAuth(恒 false)/isPublic`） | `QueryAppsCommandResponse` |
| GET | `/api/app/external/list?teamId=` | 团队**外部**应用列表（`is_external=true`，Admin+） | `QueryAppsCommandResponse` |
| GET | `/api/app/public/list` | 平台公开应用列表（`is_external=false && is_public && 已发布 && 未禁用`，任意登录用户；可视范围过滤 [@AP-S131](./bdd.md#ap-s131)；收藏置顶排序，项含 `isFavorite` 仅本列表填充） | `QueryPublicAppsCommandResponse` |
| POST | `/api/app/{id}/favorite` | 收藏应用（仅限广场可见应用，重复收藏幂等；范围外/未公开 404） | Empty |
| DELETE | `/api/app/{id}/favorite` | 取消收藏应用（幂等；下架/停用后仍可取消遗留收藏） | Empty |
| GET | `/api/app/{id}` | 应用详情（外部应用对内部用户 404；公开应用非成员可读）；Agent 应用随详情下发 `openingStatement`/`openingStatementEnabled`/`quickInputs`（成员可读，聊天页开场白与快捷输入取值点） | `QueryAppCommandResponse` |
| PUT | `/api/app/{id}` | 更新基础信息 `{name, description?, isExternal?, isAuth?(退役忽略), isPublic?}`（应用类型不可改，`isExternal` 以库内为准） | Empty |
| POST | `/api/app/{id}/avatar` | 设置头像 `{objectKey}`（须为已登记上传文件；编辑态使用） | Empty |
| GET | `/api/app/{id}/agent-config` | 查询 Agent 应用配置（未保存过时返回空配置，不 404） | `QueryAppAgentConfigCommandResponse` |
| PUT | `/api/app/{id}/agent-config` | 保存 Agent 应用配置 `{modelId?, prompt, wikiIds[], plugins[], graphIds[], openingStatement?, openingStatementEnabled?, quickInputs?}`（整体替换，未携带的绑定字段视为清空） | Empty |
| GET | `/api/access-app/list?teamId=` | 团队应用接入列表（Admin+，回显完整 key，支持再次查看） | `QueryAccessAppsCommandResponse` |
| POST | `/api/access-app` | 创建应用接入 `{teamId, name, description?, appIds[]}`，key 原文仅返回一次 | `CreateAccessAppCommandResponse` |
| PUT | `/api/access-app/{id}` | 更新接入 `{name, description?, appIds[]}`（key 不可改） | Empty |
| DELETE | `/api/access-app/{id}` | 删除接入（软删除） | Empty |
| POST | `/api/teamres/token` | 换取外部 token：`{accessAppKey}` 应用 token；`{appId, externalUserId?}` 匿名用户 token（外部应用一律开放）；`{accessAppKey, appId, externalUserId}` 已退役返回 400（改走 `/api/subsys/system/app-tokens`） | `ExternalTokenCommandResponse` |
| POST | `/api/teamres/token/refresh` | 刷新外部 token `{refreshToken}`，应用/匿名/访问用户三类分别按库重建授权 | `ExternalTokenCommandResponse` |
| GET | `/api/teamres/app/list` | 凭证归属团队的已发布外部应用列表（需外部 token，`[ExternalAuthorize]`） | `QueryExternalAuthorizedAppsCommandResponse` |
| POST | `/api/teamres/agent/{appId}/session` | 外部用户/访问用户创建会话（需用户 token；外部应用校验团队与可用性，内部应用校验访问点开启且 token 绑定该应用） | `SimpleGuid`（会话 id） |
| GET | `/api/teamres/agent/{appId}/session/list` | 当前用户在某应用下的会话列表（按最后消息时间倒序；外部身份与站内用户各自口径合并） | `QueryExternalAgentSessionsCommandResponse` |
| GET | `/api/teamres/session/{sessionId}/messages` | 会话消息（按 seq 升序；仅归属当前身份且团队一致，访问用户 token 另校验应用绑定，否则 404） | `QueryAppSessionMessagesCommandResponse` |
| POST | `/api/teamres/agent/{appId}/chat` | 接入面对话（AG-UI SSE，与内部 `/api/agent/{appId}/chat` 同一 Agent/会话存储）；认证/应用类型/访问点门禁由 `ExternalAuthenticationMiddleware` 在管道完成 | SSE 流 |
| POST | `/api/subsys/system/app-tokens` | 系统协作面颁发内部应用访问用户 token `{appId, oauthProviderId, oauthSub, oauthUnionId?, nickName?}`；按第三方绑定换算站内用户，未绑定时本次请求自动建户并返回 `userCreated=true`，已绑定返回 `userCreated=false`，多匹配 409、用户禁用 403、目标非内部/未发布/访问点关闭 400/403 | `SystemIssueAppAccessTokenCommandResponse` |
| POST | `/api/app/session/{sessionId}/tool-approval` | 对会话中挂起等待人工审批的工具调用做出决策 `{toolName, approved}`；仅会话归属用户，返回 `{status: approved/rejected/missing}`（missing=无匹配待审批记录） | `DecideAppSessionToolApprovalResponse` |
| GET | `/api/app/{id}/access-point` | 查询访问点配置（内部管理视图；外部应用未保存返回默认启用，内部应用未保存默认关闭；Admin+） | `AppAccessPointConfigResponse` |
| PUT | `/api/app/{id}/access-point` | 保存访问点配置（整体替换；外部/内部应用均可，Admin+；内部应用开启即授权动作） | Empty |
| GET | `/api/teamres/app/{appId}/access-point` | 访问点**公开**配置（匿名；含 appName/avatarUrl/`authMode=open|token`/`endpoints`（AG-UI 对话·会话·消息·token 颁发地址）/enabled） | `ExternalAccessPointResponse` |
| POST | `/api/app/chat-attachment/extract` | 对话附件文本提取 `{objectKey, fileName}`（登录即可；objectKey 必须为 `public/chat/` 前缀防越权读私有文件；Maomi.ToMarkdown 进程内提取，超 12 万字符截断并标记） | `ExtractChatAttachmentResponse`（markdown/contentLength/truncated） |

**对话附件注入模型的两条路径（文档=文本、图片=多模态，2026-09-20 增补）**：文档附件由前端提取后内联在消息文本；图片附件由后端 `ChatAttachmentImageChatClient`（`IChatClient` 装饰器，`AppAgentFactory` 装配在内层 SDK 客户端之上、`UsageCapturingChatClient` 之下）在**请求发往模型前**把用户消息中的图片标记块重写为 `[图片附件：文件名]` 占位 + 追加 image/* `DataContent`（字节内联，OpenAI/Anthropic/Gemini 各协议适配器原生支持）。要点：①会话落库与历史回放仍存标记文本（持久化发生在 agent 层，装饰器只改发往模型的请求），新一轮历史重放走同一转换；②objectKey 解析优先标记块 `objectKey` 属性、历史消息回退从 URL `/static/` 后缀提取，且强制 `public/chat/` 前缀与无 `..`（与 extract 端点同约束，防越权读私有文件）；③svg 不内联（主流视觉接口不接受 image/svg+xml，保持链接文本）、读取失败/超 20MB 降级保留原标记文本不阻断对话；④同一次运行的工具循环轮次间按 objectKey 缓存字节。流程应用（WorkflowAppChatClient）不经过该装饰器。

**会话标题自动提炼（`AppChatFlushService`，2026-10-05 增补）**：首轮对话落库时（`FlushAsync` 会话标题仍为默认「未命名标题」分支）不再取用户提问原文截断，改为**用模型从提问提炼标题**——优先复用该应用绑定（发布快照优先）的对话模型（`IAiModelResolver.ResolveByIdAsync` 解析团队可用性），`IAiChatCompletionService.CompleteTextAsync` 单轮调用（`DisableThinking=true` 防推理型模型空输出、`MaxOutputTokens=100`、限 12 秒）；提示词要求 ≤20 字、只输出标题本身，后处理取首行、剥「标题：」前缀与引号，再按 50 字截断（DB 上限 100）。**回退链**：应用未绑模型/模型不可用/生成失败或输出为空 → 回退提问原文截断（原行为），标题生成永不阻断落库；剔除 `<moai-attachment>` 附件标记块后再提炼（附件提取文本不属于提问语义，剔除后为空则直接回退）。手动改过标题或创建时传标题的会话不触发（标题 ≠ 默认值即跳过）。A2A/ACP/飞书渠道共用 FlushAsync，同样生效。行为见 [@AP-S76](./bdd.md#ap-s76)。

> `modelId` 为 `ai_model.id`（uuid，可空）；传 null/空 Guid 表示不选择模型。`wikiIds` 为 `wiki.id`，`plugins` 为 `plugin.id`，`graphIds` 为 `knowledge_graph.id`（long，仅本团队托管图）。

`QueryAppUserConfigCommandResponse` 字段新增：`toolApprovalMode`（auto/approval，无配置行默认 auto）与 `toolApprovalExemptNames`/`toolApprovalExemptPrefixes`（审批卡豁免工具清单，源自 `MoAI.AI.AppToolApprovalContract`，与 AI 模块闸口同源；检索与技能装载纳入审批范围后豁免清单为空，保留契约字段）及 `toolApprovalAutoApprovedNames`/`toolApprovalAutoApprovedPrefixes`（审批策略六类白名单按发布快照解析出的自动放行工具名与前缀，前端据此免展示审批卡）。保存接口 `PUT /api/app/{id}/userconfig` 请求体新增可选 `toolApprovalMode`（null=不修改，非法值 400）。

`QueryAppAgentConfigCommandResponse` 字段：`appId / teamId / appType / prompt / modelId / wikiIds(long[]) / plugins(uuid[]) / graphIds(long[]) / skills(uuid[]) / executionSettings / openingStatement / openingStatementEnabled / quickInputs(string[]) / status / myRole`。

**保存配置的校验链**（`SaveAppAgentConfigCommandHandler`，顺序固定）：

1. 应用存在（否则 404）→ 团队角色（非成员 404、Member 403）；
2. 应用类型必须是 Agent（否则 400）；
3. `wikiIds`：逐个比对 `wiki.team_id == app.team_id`，越权 400；
4. `plugins`：`plugin.team_id == teamId`（团队自有）**或** `plugin.is_system && team_id == 0 && (is_public || plugin_team_authorization 已授权本团队)`，越权 400；
5. `graphIds`：逐个校验为本团队 **managed** 托管图（他团队/不存在/接入图一律 400，文案「包含不属于该团队或不支持检索的知识图谱，请重新选择.」），去重后落库；
6. `toolApproval` 六类自动放通白名单（插件/流程应用/Agent 应用/技能为 Guid 串数组，知识库/知识图谱为数字数组）：须全部在**生效绑定列表**范围内（插件/知识库/图谱按本次请求解析；流程应用/Agent 应用/技能未携带时按库中现值，外部应用技能固定空），越界或结构不合法 400；
7. `prompt` 最长 4000（`IModelValidator`，超长 400，先于 Handler 执行）。

校验在写入前完成，失败时**不产生任何写入**（E2E AP-17d 验证）。`WikiIds`/`Plugins` 在库内是 JSON 数组文本，读写经 `AppAgentConfigJson` 收口（非法 JSON 解析为空列表而非抛异常）。

**知识图谱绑定与图检索消费（SP-A，2026-09-22）**：`GraphIds` 与 `WikiIds` 同口径——发布时随 `PublishedConfig` 快照固化（`AppAgentConfigSnapshot.Serialize` 透传），运行期由 `AppAgentFactory`（Agent 对话）与 `WorkflowNodeAiInvoker`（流程 aiChat 节点构建上下文）双装配点解析，非空即向对话暴露 `search_knowledge_graph` 工具（见 [../ai/sdd.md](../ai/sdd.md)）。流程应用另有独立 **`kgSearch` 图检索节点**：`config.graphId` 静态选图 + `config.topK`（1-50 默认 5），输入必填 `query`，输出 `{query,count,hits,contents,text}`，保存草稿/发布/调试执行三入口经 `KnowledgeGraphSearchGuard` 校验 graphId 团队归属（400）——行为场景见 [@KGS-S9](../knowledgegraph/bdd.md#kgs-s9)。

- 路由经 `ApiApplicationModelConvention("/api")` 统一加 `/api` 前缀。
- `{id}` 为 Guid；应用 id 在响应中序列化为字符串（Kiota 侧 `byId(id: string)`）。
- 命令的用户上下文经 `IUserIdContext` 由 `AutoAssignUserIdFilter` 自动注入，属性加 `[JsonIgnore]` 不进入接口文档。
- **创建时带头像**：应用 id 要到创建成功才生成，无法先调 `/{id}/avatar`，因此 `avatar` 是创建请求体字段；服务端对它做与头像接口**完全相同**的登记校验（未登记/未完成上传 → 404）。

## 5. 前端设计（团队页「应用」分区）

- **入口唯一**：`/team/:id/apps`，即团队页左侧分区菜单的「应用」（`SectionKey = 'apps'`）。组件 `ui/src/pages/teams/apps/TeamApps.tsx`，与 `TeamWikis` / `TeamPlugins` 同构；`ui/src/api/app.ts` 为唯一封装层。
- 分区菜单顺序：信息 / **应用** / **外部应用** / 成员 / 知识库 / 插件 / 环境变量 / 设置；默认落在「信息」。（原「模型网关」分区随团队模型网关下线移除，2026-10-29）
- **角色可见性（前端渲染层）**：
  - Owner/Admin：全部分区可见。
  - Member：只保留 信息 / 应用 / 知识库；**外部应用、成员、插件、环境变量、设置被隐藏**，直接改 URL 访问也会回落到「信息」。
  - 该收敛只影响渲染，真正的门禁仍在后端 Handler（Member 写操作 403、非成员 404）。
- 分区内容（收窄为**单团队**）：**卡片网格**（`Row`/`Col`，与 `/wiki` 卡片同构）——卡片含 头像 + 名称 + 类型标签，描述（2 行省略），底部一行 创建时间 + 发布状态 + 「公开到平台」状态标签（已公开/未公开，`isPublic`）；**卡片右上角「管理」**（仅 `canManage` 渲染）进入应用管理页。列表顶部左侧为说明文案（管理员为「卡片右上角管理」提示，Member 为只读说明），右侧为「新建应用」。
- **「外部应用」分区**（`TeamExternalApps.tsx`，仅 Owner/Admin 可见）：列表展示 `isExternal=true` 的应用，卡片底部仅展示发布状态（「需授权/免授权」标签随 `is_auth` 退役移除）；支持新建（含头像）、发布/取消发布，并可进入应用管理页配置模型/提示词/插件/知识库。内部用户的应用分区看不到这些应用。
- 新建弹窗（内部应用）：应用类型 + **头像** + 名称 + 描述 + **「公开到平台」开关**（`isPublic`）；**团队由所在分区确定，不再选团队**。外部应用分区的新建弹窗固定 `isExternal=true`，不再提供授权开关（外部应用一律匿名开放）。
- **访问点分区**（`AppAccessSection.tsx`）：外部/内部应用均可用。外部应用=匿名开放入口（嵌入片段 `data-app-id`，组件自动匿名换 token）；内部应用=身份穿透入口，展示 token 颁发端点、AG-UI 直连示例与组件 `tokenProvider` 示例（token 由业务后端颁发，不落前端）。
  - 头像「先直传、后提交」：选图即走 `uploadImageWithKey` 拿 `objectKey` 并在弹窗内预览，点确定时随创建请求一起提交。取消/关闭弹窗会丢弃已选头像，已上传的对象成为孤儿文件（与仓库其他「先传后用」场景一致，暂不做清理）。
- Member 视图：只读卡片，顶部一行说明「只能查看与使用应用；创建与配置需要团队管理员」，不渲染新建按钮与「管理」入口。
- 文案走 `t()`，zh-CN / en-US 同步（`appManage.*`、`team.apps`）。
- 头像经 `resolveStorageUrl` 转可访问地址（同团队/知识库头像）。

### 5.1 应用管理页（`ui/src/pages/teams/apps/AppManage.tsx`）

- **路由**：`/team/:teamId/app/:appId`（**无分区参数**）；页面为**单页左右分栏**（`Page` 面包屑 + `Row`/`Col`），**左侧「应用信息」、右侧「Agent 配置」**，不做左侧菜单/分区切换。
- **左栏 应用信息**（`DSCard` 标题「应用信息」）：头像（选中即上传生效，走 `POST /{id}/avatar`）+ 类型（只读标签）+ 名称 + 描述 + **（内部）「公开到平台」/（外部）「需要授权访问」开关** + 「保存信息」（`PUT /{id}`）。即原编辑弹窗改为页内表单，`TeamApps` 不再有编辑入口。
- **右栏 Agent 配置**（`DSCard` 标题「Agent 配置」）：对话模型 + 提示词 + 允许使用的插件 + 允许使用的知识库 + 「保存配置」（`PUT /{id}/agent-config`）。四个字段**同一份配置状态、同一个保存按钮**，一次提交完整配置。
  - **对话模型 / LLM 摘要压缩模型**：`Select`（单选、可清空），选项来自 **`GET /api/team/{id}/ai/model/available`**（团队可用模型：公开模型 + 已授权本团队的私有模型 + 团队自有渠道模型，同名去重团队自有优先；原团队模型网关 models 查询已迁至 aichannel 模块）——**取值范围天然等于「该团队有权使用」**。前端只取 `modelKind=conversation` 项（[@AP-S122](./bdd.md#ap-s122)），并按来源分组展示：`isTeamChannel=true` 归「团队渠道模型」组在前、其余归「系统渠道模型」组，选项 title 附渠道名供搜索（[@AP-S123](./bdd.md#ap-s123)）；LLM 摘要压缩模型未手动指定时跟随对话模型（空串=跟随，见 §压缩）。对话模型为必填（保存前后端双强校验）。
  - **插件 / 知识库**：`Select mode="multiple"`，选项来自 **`GET /api/team/{id}/plugin/list`**（团队可访问插件 = 团队自有 ∪ 系统公开 ∪ 已授权系统插件，与保存校验/运行时口径一致）与 **`GET /api/wiki/list?teamId=`**（本团队知识库）；插件下拉按来源分组：`isTeamOwned=true` 归「团队插件」组在前、系统插件归「系统插件」组（[@AP-S130](./bdd.md#ap-s130)）；`PluginId` 为空 Guid 的内存静态插件（无 DB 记录）在展示层被过滤，不可绑定。
  - **提示词**：`Input.TextArea`（maxLength 4000 + `showCount`）。
- **流程应用**：右栏**不渲染配置项**，只展示「流程应用的配置能力尚未开放」提示；左栏仍是完整基础信息。
- **Member 访问**：页面渲染为只读（表单 `disabled`、无保存按钮）并顶部提示；后端仍以 403 兜底。

### 5.2 应用广场（`ui/src/pages/apps/AppPlaza.tsx`，路由 `/apps`）

- 侧边栏一级「应用广场」（`nav.apps`），任意登录用户可见；数据来自 `GET /api/app/public/list`（跨团队公开内部应用）。
- 卡片展示 头像/名称/类型/描述 + 所属团队；Agent 应用提供「进入对话」，跳 `/team/:teamId/app/:appId/chat`（非成员凭公开应用可建会话、对话）。
- 收藏星标：卡片右上角 `StarFilled`（橙）/`StarOutlined`（Tooltip 收藏/取消收藏），点击调收藏接口后静默刷新（后端返回收藏置顶新排序，不触发全屏 Spin）；行为见 [@AP-S132](./bdd.md#ap-s132)~[@AP-S134](./bdd.md#ap-s134)。
- 文案 `appPlaza.*`、`nav.apps`，zh-CN / en-US 同步。

### 5.3 应用接入（`ui/src/pages/teams/apps/TeamAccessApps.tsx`，团队页「应用接入」分区）

- 分区菜单顺序：信息 / 内部应用 / 外部应用 / **应用接入** / 成员 / 知识库 / 插件 / 环境变量 / 设置；「应用接入」仅 Owner/Admin 可见。
- 列表：接入名称、**key（明文，回显完整 key；前端默认掩码，点击展开 / 复制）**、授权的外部应用标签、创建时间；支持新建 / 编辑 / 删除（`Popconfirm`）。**无范围勾选**（原 ScopeGroupEditor 范围编辑器与 scopes 列已随 2026-11-04 去范围化移除，见末尾「增量设计（2026-11-04：接入去范围化 + 统一团队资源 key）」）。
- 新建/编辑弹窗：名称（≤20）+ 描述（≤255）+ 授权外部应用多选（选项来自 `GET /app/external/list`，即本团队外部应用）；创建后弹「接入 key」窗口，列表中可再次查看/复制。
- **应用资源 key 在应用功能页（2026-11-04 增补，随「一资源一把 + 开关自动生成」返工调整）**：应用工作台「ACP」「A2A」页各自挂**功能开关**（`PUT /api/app/{id}/feature`，开启时后端自动生成/复用该应用唯一的资源 key——ACP/A2A 共用一把）+ `ResourceKeyCard`（key 由 `GET /api/app/{id}/feature` 取回展示，复制/重置/启停/删除，无手动生成按钮）；「应用接入」分区**无任何资源 key 生成入口**。前端交互见公共组件、[@TR-S32](./bdd.md#tr-s32) 与 [../gateway/external-api-scope-system.md](../gateway/external-api-scope-system.md) §2b。
- 封装层 `ui/src/api/access-app.ts` + `ui/src/api/teamres-key.ts`；文案 `accessApp.*`、`teamresKey.*`、`team.accessApps`，zh-CN / en-US 同步。

### 5.4 应用工作台（`ui/src/pages/teams/apps/AppWorkspace.tsx`，路由 `/team/:teamId/app/:appId/:section?`）

- **左侧菜单**：`config`（配置）/ `info`（信息，2026-09-19 增补，仅 Agent 应用，位于配置之后，成员可见）/ `publication`（上架管理，2026-10-26 增补，内部应用可见含成员）/ `logs`（日志，Tab 容器）；外部应用与内部应用均额外 `access`（访问点：外部=匿名开放入口，内部=身份穿透入口）。**2026-10-27 菜单收敛**：Agent 应用移除独立 `security`（安全）菜单，安全（内容脱敏）并入「配置」分区收缩卡片（`/security` 深链回落 `config`）；移除独立 `monitor`（监控）菜单，「日志」改 Tab 容器（日志默认/安全事件/使用分析），旧 `/monitor` 深链渲染日志分区并落到「使用分析」Tab（Agent 与流程应用一致，`monitor` 仍是合法 section 但菜单不单列）；流程应用头部「配置」Tab 二级菜单保留 `security` 页（`AppSecuritySection` = 成员提示 + `AppSecuritySettingsPanel` 设置面板）。采用与 `WikiDetail`/`TeamManage` 一致的 `Layout` + `Sider` + `Menu`，菜单项带图标（Setting/InfoCircle/Profile/AreaChart/Api）；`section` 非法或缺省回落 `config`。原 `AppManage.tsx` 单页左右分栏已删除，配置内容迁入 `AppConfigSection`。
- **分区可见性（前端渲染层）**：`logs`/`monitor` 仅团队 Owner/Admin 可见；`access` 仅 Owner/Admin 且外部应用可见；Member 只有 `config`/`info`/`publication`（后两者只读，无调试），深链 `/logs` 回落 `config`。
- **配置分区**（`AppConfigSection.tsx`）：左栏（`lg=11`）为 Agent 配置，拆为 Collapse 收缩卡片（前四张默认展开、点卡片头收起，收起不丢表单状态）：基础配置（对话模型/上下文压缩/子代理协作）、提示词（系统提示词/对话开场白/快捷输入）、能力扩展（插件/流程应用/Agent 应用/技能/知识库/知识图谱）、沙箱（执行参数 + 审批模式沙箱自动放行开关，外部应用整卡不渲染）；**必填标记与保存强校验（2026-11-03 二次改版）**：「对话模型」「系统提示词」升级为必填——`SaveAppAgentConfigCommandHandler` 对 Agent 应用强校验非空（流程应用仅存人设三件套、提示词可选不做必填，2026-11-05 更新；模型不存在「默认模型」回退语义），前端 `requiredLabel`（标题前红 *，token `colorError`，与「信息」分区应用名称的 antd 内建标记同款式）+ `handleSaveConfig` 前置拦截（`appManage.modelRequired`/`promptRequired`）；「摘要模型」显示自动绑定对话模型（存储空串=跟随，运行时 `AppCompactionStrategyFactory` 回退 `config.ModelId`），可手动更换、清空恢复跟随，不再展示「留空使用应用对话模型」文案；内容脱敏（默认收起、展开才挂载 `AppSecuritySettingsPanel` 并请求 `GET /security`，仅 Admin+ 渲染）与长期记忆（默认收起，仅内部应用）为后两张卡片。**能力扩展自动放通列表（2026-10-30 改版，2026-11-03 列表化）**：六类资源选择器选中资源后，下方以 `AutoPassList` 生成紧凑列表（去表格描边/隔行底色，行=头像+名称左对齐、细分隔线，行右「自动放通」Checkbox；六类行均带头像，知识库/图谱下拉选项同步补头像并按 `title` 过滤），超过 6 条默认收起、可展开全部，展开后限高内部滚动；表头「全部放通」总开关一键全选/全清该类绑定资源（部分勾选呈半选态，`toggleAutoPassAll` 按当前绑定列表取全量/清空）；Checkbox 写入 `executionSettings.toolApproval` 六类白名单（独立「安全审批」卡片已删除）；保存时白名单收敛为当前绑定资源子集（外部应用技能固定空），卡片顶部提示审批模式语义与知识库/图谱多源全量放通规则，卡片内容顶部留白避免与卡片头粘连。「保存设置」一次提交全部卡片：主配置走 agent-config（草稿/发布快照），内容脱敏经面板 `registerSave` 注册回调随同提交 security 接口（即时生效不经发布快照；校验/提交失败中断整体保存，卡片未展开或加载中未注册则本次仅保存主配置）；左栏内部滚动（`height: calc(100vh - 48px)`）；右栏（`lg=13`）为**调试对话** `AppDebugChat`（仅 Agent 应用且 Admin+；否则提示）。保存配置后**静默刷新**（`load(true)`），不卸载调试面板。基础信息（头像/名称/描述/授权与上架状态）自 2026-09-19 起拆至「信息」分区。右栏卡片 2026-10-13 起不带标题（「调试」+提示+清空在面板内部头部，避免双标题），并定高 `calc(100vh - 48px)` + 卡片 body 弹性列布局：消息区内部滚动、输入框停靠底部（与正式对话页一致）；`AppDebugChat` 根节点 `flex:1/minHeight:0` 填充卡片。
- **信息分区**（`AppInfoSection.tsx`，2026-09-19 增补）：应用基础信息维护（头像上传/类型标签/名称/描述/分类/外部应用访问授权开关；版本号 2026-10-27 起移出本分区，只能在发布/申请上架时设置，见下）。保存信息/头像后 `onReload` 静默刷新；Member 表单只读且无保存入口。内部应用的上架状态区块 2026-10-26 起拆至「上架管理」分区（见下）。
- **上架管理分区**（`AppPublicationSection.tsx`，2026-10-26 增补）：内部应用（含流程应用「配置」二级菜单）单独成页管理公开（is_public）申请，公开审批流仍走 publication 模块（[@PB-S4](../publication/bdd.md#pb-s4)~[@PB-S11](../publication/bdd.md#pb-s11)）。三张卡片：① 概览——当前状态（未申请/审核中/已公开/已驳回）+ 申请上架/重新申请/撤回申请（Admin+，撤回为物理删除记录）；② 版本与草稿——线上发布快照（`publishStatus`/`publishTime`）与当前草稿状态（工作台 `configStatus`：0=有未发布变更）；③ 申请记录——`GET /api/publication/team-list`（成员可读）按 `resourceId` 过滤的历次申请 `DataTable`（状态/申请理由/审批意见即拒绝原因/申请人/申请时间/审批人与审批时间，待审核行可撤回），被驳回时概览以 Alert 展示最近一次拒绝原因。行为见 [@AP-S92](./bdd.md#ap-s92)。**外部应用收敛为「发布」分区**（2026-10-28 增补）：外部 Agent 应用菜单项为「发布」（非「上架管理」），分区由 `detail.isExternal` 派生仅渲染团队发布卡（发布/重新发布带版本号弹窗 + 撤回发布，撤回确认文案针对外部用户），不渲染「上架管理（应用市场）」与「申请记录」卡、不请求团队申请列表；后端 `POST /app/{id}/publish` 本就支持外部 Agent 应用（无审批，直接生效），外部流程应用仍走编排设计器发布。行为见 [@AP-S108](./bdd.md#ap-s108)。
- **应用版本号（2026-10-26 增补，2026-10-27 收敛设置时机）**：`app.version` int 编码 `aaa*10000 + bb*100 + cc`（显示 `aaa.bb.cc`，新建默认 10000=1.0.0），int 编码便于直接比较大小；`app.publish_version` 发布时快照当前版本（撤回发布清空，存量已发布应用为 null 直至重新发布）。**版本号只在团队发布时设置（申请上架自动取最新团队发布版本），且只能递增不能回退**：`POST /app/{id}/publish` 请求体可选携带 `version`（`aaa.bb.cc` 文本，正则 `^\d{1,3}\.\d{1,2}\.\d{1,2}$`；携带=更新当前版本并随发布快照生效，不携带=保持原值、快照取当前版本；body 可省略兼容旧调用），`POST /api/publication/apply` 的 `version` 可空——上架把最新的团队发布上架，缺省自动记录应用当前发布版本，携带时校验格式且不能低于当前版本；发布链路要求携带版本号**严格大于**当前版本（int 编码直接比较，相同或更低一律 400；前端发布弹窗就地拦截 + Handler 再验；不携带版本号的快捷重发保持原值不受影响）；`PUT /app/{id}` 基础信息**不再接受 version**（命令与 Handler 已删除该字段，请求携带被忽略）。互转与校验收敛在 `MoAI.App.Shared/AppVersionHelper`，Handler 防御性再验；应用详情下发 `version`/`publishVersion` int。存量库执行 [asserts/app_version.sql](../../asserts/app_version.sql)。前端 `ui/src/utils/appVersion.ts` 同规则互转（含 `nextAppVersion` 计算下一版本：patch 段 +1、段满进位）：「上架管理」分区团队应用卡发布弹窗自动预填下一版本号（含格式与严格递增拦截）、上架申请弹窗只读展示当前发布版本，「版本与草稿」展示线上/当前版本号并在不一致时提示「版本未发布」（存量数据兼容展示）。行为见 [@AP-S93](./bdd.md#ap-s93)/[@AP-S97](./bdd.md#ap-s97)/[@AP-S98](./bdd.md#ap-s98)。
- **调试会话（Redis 临时会话）**：`POST /api/app/{id}/debug/session`（Admin+）生成 `Guid.CreateVersion7()` 会话 id 并写 Redis 注册表 `appagent:debug:{id}`（TTL 2h 滑动）；对话仍走 `/api/agent/{appId}/chat`，`AppAgentDispatcher` 在无 `app_agent_session` 行时回落注册表（校验 `UserId`），以 `isDebug=true` 装配（跳过 `UsageCapturingChatClient`）；`AppChatFlushService.FlushAsync` 无 session 行即 return → 调试对话**不落库**。前端刷新即弃用会话 id。
- **日志分区**（`AppLogsSection.tsx`，Phase 2 已交付）：`GET /api/app/{id}/logs`（Admin+，分页，支持 标题关键字 / 用户类型 / 最后消息时间范围 过滤；数据源为全用户的正式会话 `app_agent_session`，即压缩后视图）+ `GET /api/app/{id}/logs/{sessionId}/messages`（Admin+，按 `seq` 返回该会话消息）。列表条目 `AppLogItem : AuditsInfo`，内部用户人名由 `IUserInfoFillService.FillAsync` 填充，外部用户按 `userType` + `ownerId` 展示（不填内部人名）。前端 `DataTable` + 详情 `Drawer`（2026-10-27 起抽屉复用对话页 `ChatMessageList` + `app-chat.css` 会话式排版：用户消息靠右、助手 Markdown 与工具调用折叠卡靠左，仅还原 user/assistant 消息，见 [@AP-S99](./bdd.md#ap-s99)）。2026-10-27 起改**Tab 容器**（antd `Tabs`，切换懒加载）：`logs` 日志（默认）/ `events` 安全事件（`AppSecurityEventsCard.tsx`，自「安全」分区移入：时间/作用域/规则/动作/命中）/ `usage` 使用分析（原「监控」分区 `AppMonitorSection` 并入）；`defaultTab` 支持旧 `/monitor` 深链直落使用分析；安全事件与使用分析 Tab 仅 Admin+ 渲染，非管理员只保留日志 Tab。2026-11-04 增补：日志行操作列「查看 + 下载」双按钮，详情抽屉右上角「下载 JSON」——拉取会话消息全量（含 system/tool 行、思维链与工具调用原始字段）生成 `{sessionId}.json` 下载（文件名即会话 id，exportedAt/appId/session 元信息 + messages 数组，见 [@AP-S135](./bdd.md#ap-s135)）；安全事件 Tab 工具栏 = 规则关键字搜索框 + 作用域下拉 + 查询按钮（查询即刷新，无独立刷新按钮，见 [@AP-S136](./bdd.md#ap-s136)）。
- **使用分析（原「监控」分区，`AppMonitorSection.tsx`，Phase 3 已交付；2026-10-27 并入「日志」分区 Tab，菜单移除）**：`GET /api/app/{id}/usage`（Admin+），返回用量汇总（调用次数 / 输入 / 输出 / 合计 token）与按模型分布。数据源为聚合表 `ai_model_token_audit`（`UseType=App` + `use_resource_id == appId` Guid + `team_id`），**最多滞后约 1 分钟**；调试会话不计数。活动统计（会话数/去重用户数/消息数/最近使用时间）：原 `GroupBy(1)+Distinct().Count()` 被 EF 翻译为 `COUNT(DISTINCT *)` 非法 SQL（PostgreSQL 42601，接口 500），2026-10-27 改为会话行取回内存计算（`QueryAppUsageCommandHandlerTests` 回归覆盖）。本期**不含按日趋势**（聚合表无时间分桶）。2026-11-04 大屏化改版（[@AP-S137](./bdd.md#ap-s137)）：顶部品牌渐变汇总横幅（brandGradient，合计 Tokens 大数 + 调用次数 + 输入/输出分列 + 缓存命中率 conic-gradient 白环〔radial mask 挖环心、环心透出渐变底〕+ 最近使用时间）；活动统计五张彩色图标指标卡（chartColors 按位取色）；按模型分布由表格改排行条列表（名次徽标 + 长度条按合计 tokens 归一 + 占比标注 + 调用/输入/输出/缓存明细行）。透明度叠加经 `withAlpha`（token 十六进制派生 rgba）——jsdom 不解析 color-mix。
- **对话页顶栏（`AppChat.tsx`，2026-09-20 调整）**：仅保留 菜单（移动端）/ 返回 / 应用品牌（头像+名称+发布标签）/ 应用设置（用户级配置，专家选择并入其中，**无独立专家按钮**）；**不提供「管理」入口**（应用管理统一从团队「应用」分区卡片右上角进入，对话页聚焦对话本身）。
- **专家选择并入应用设置面板（`AppChat.tsx` + `chat/AppUserSettings.tsx`，2026-09-20 调整，原独立专家侧边栏移除）**：专家列表 = 本人个人提示词（`getMyPrompts`）+ 所在团队提示词（`getTeamPrompts`），含 个人/团队 来源标签。面板加宽至 380px，分区顺序为 专家 → 可用技能 → 工具审批；专家列表限高 300px 内滚。草稿以**当前生效专家**初始化（无会话=用户配置默认，有会话=会话 `promptId`）；保存时：无会话立即应用为当前专家（首轮 `createAppSession` 随会话一并创建），已有会话且专家变化则调 `PUT /app/session/{id}/prompt` 即时切换、再次点同一项保存取消（置 0），同时写入用户级配置作为新会话默认。选中专家仍在输入框上方提示条展示（可点 × 清除）；欢迎态热门专家胶囊点击即选用；切换会话按该会话 `promptId` 回显。
- **对话开场白（`AppConfigSection.tsx` + `AppChat.tsx`/`AppDebugChat.tsx`，2026-09-17 增补）**：配置分区在系统提示词下方提供「对话开场白」开关 + 内容 `TextArea`（≤4000，关闭开关保留内容），随 `PUT /agent-config` 一次提交；应用详情（`GET /app/{id}`，成员可读）下发 `openingStatement`/`openingStatementEnabled`。聊天页在**新会话态**（详情加载完成且未选历史会话）以助手气泡展示开场白：切换历史会话按服务端历史渲染（不含开场白），删除当前会话回到新会话态时重新补展示；调试面板在挂载与「清空」后同样展示。开场白是**前端本地展示消息**（固定 id），不参与模型上下文、不入会话历史。
- **快捷输入（`AppConfigSection.tsx` + `AppChat.tsx`，2026-09-20 增补）**：配置分区在开场白下方提供快捷输入列表编辑（增删改，≤10 条、单条 ≤200 字，保存时过滤空白项）；`PUT /agent-config` 携带 `quickInputs`（null=保持原值，兼容旧前端）。应用详情下发 `quickInputs`，聊天页欢迎态在输入卡下方以胶囊展示（未配置不渲染该区），**点击即直接发送**（`send(text)` 支持覆盖入参，首轮创建会话）；同时输入卡文本域默认三行（`minRows:3/maxRows:10`），移除欢迎态「输入问题开始对话」副标题（`landingSubtitle` 键删除，zh/en 同步）。已发布应用按发布快照下发（同开场白双轨，D42）。行为见 [@AP-S57](./bdd.md#ap-s57)/[@AP-S58](./bdd.md#ap-s58)。
- **发布/撤回发布收敛在「上架管理」分区「团队应用」卡（`AppPublicationSection.tsx` + `AppWorkspace.tsx` + `AppConfigSection.tsx`，2026-09-20 增补、2026-10-27 两次收敛）**：发布快照双轨（D42）的前端闭环——配置状态由配置分区/团队应用卡上报工作台（`configStatus`/`onConfigStatusChange`，工作台为真值、分区回退本地值）。**工作台无面包屑页头**：应用身份（头像/名称/发布状态标签）与「进入对话」「返回应用列表」收敛在左侧菜单栏顶部（2026-11-03，与团队工作台布局对齐；返回列表按内部/外部应用回各自列表）；发布入口统一在「上架管理」分区「团队应用」卡：未发布显示「发布」、已发布常驻显示「重新发布」（幂等重发，不依赖草稿状态）——均弹**发布弹窗**（版本号必填并预填当前版本，确认后携 `version` 调同一 `POST /app/{id}/publish`，发布即把当前草稿写入快照并 `onReload` + 回写配置状态 1）；已发布显示红色「撤回发布」（确认后 `POST /app/{id}/unpublish`，后端联动清 `is_public` 并撤下待审申请，见 [@AP-S96](./bdd.md#ap-s96)）。配置区「已有未发布的配置修改」警告条保留「重新发布」一键重发（不携带版本号，版本保持原值；外部应用列表快捷发布同语义；流程应用走编排设计器发布、不改版本号）。行为见 [@AP-S59](./bdd.md#ap-s59)/[@AP-S92](./bdd.md#ap-s92)/[@AP-S97](./bdd.md#ap-s97)。
- **对话输入卡与附件（`AppChat.tsx` + `chat/attachment.ts`，2026-09-20 增补；图片块格式同日随多模态注入调整；chip 展示同日加缩略图/类型图标）**：输入卡为两行式（文本域 + 底部工具行：左侧回形针附件按钮与审批模式标识、右侧深色方块上箭头发送/停止按钮）；开场白引导行在欢迎态为无边框纯文本。附件链路：`pre_upload_chat_file` 直传（`public/chat/{sha256}.{ext}`，白名单=文档+图片、≤20MB、一次最多 5 个）→ 文档调 `chat-attachment/extract` 提取 → chip 展示状态（上传中/提取中/就绪大小/失败可移除）；**chip 视觉**——就绪图片附件展示 32px 圆角缩略图（`getAttachmentFileIcon` 兜底：上传中/失败无地址回退图片图标），文档附件按扩展名展示类型图标（Word/Excel/PPT/PDF/Markdown/代码/通用文本，`attachment.ts` 的 `getAttachmentFileIcon` 映射），用户气泡 chip 同规则（图片 22px 缩略图 + `attachmentImageSrc` 兼容历史 `[图片附件](url)` 格式）；发送时拼 `buildOutgoingText`（用户输入 + `<moai-attachment name="…">提取内容</moai-attachment>` 标记块；图片块为 `<moai-attachment name="…" objectKey="…">裸下载地址</moai-attachment>`——objectKey 供后端读取字节做多模态注入、裸地址使气泡 chip 可点击打开，见 §4 与 @AP-S64），未就绪附件阻止发送；用户气泡经 `parseAttachmentMessage` 把标记块解析回附件 chip（正则兼容无 objectKey 属性的历史块；文档可展开查看提取文本、图片链接可打开），历史回看与服务端存储一致。
- **对话页满屏扁平布局（`app-chat.css` + `AppLayout.tsx`，2026-10-05 调整）**：对话页整页沉浸——`FULLSCREEN_PATH` 正则纳入 `/chat` 分区（AppLayout 对该路由去全局 24px 内边距），`.moai-chat` 去外框卡片（无边框/圆角/阴影，高度 `100vh`），侧栏改白底仅以竖线与主区分隔。消息区**无卡片容器**：消息以分组渲染，分隔线只出现在新提问上方（`.moai-chat__row + .moai-chat__row--user` 上边框，隔开上一轮回答），提问与其回答之间不加线，用户消息为右对齐纯文本（附件 chip 同步改浅色描边样式）；**一次回答的多个回合分组**（`ChatMessageList.tsx`，同日增补）——用户提问后 AI 连续产出的多条助手消息（服务端历史逐轮落库）合并为一个分组：共用一个头像、组内仅以 `.moai-chat__turn` 间距分隔（无分隔线/无重复头像），复制按钮悬停单条回合块才显示。工具调用行（同日第二轮增补，同日第四轮收紧）：已完成调用在回合头部为**折叠组**（`ToolCallGroup`：单条直出明细行，多条摘要行「已执行 N 次工具」，**默认收缩**、点击展开）；**执行中/待审批/已批准的工具行固定在正文内容底部**始终可见（`ACTIVE_TOOL_STATUSES` 过滤），完成后归入头部折叠组；「调用参数」收紧跟在状态后（不再推至行尾留大片空白）；回合间距 12px、回合内复制按钮改绝对定位悬浮右上角（不再占位造成「已执行工具」上方大片空白）；**历史回放工具行**——后端 `app_agent_message.tool_calls` 本就持久化，`selectSession` 经 `parseHistoryToolCalls`（`chat/historyToolCalls.ts`，兼容数组/JSON 字符串）还原为 `status:'done'` 的工具行，刷新后工具轨迹以折叠组形态重现。输入卡保留圆角描边、去静止阴影。行为见 [@AP-S50](./bdd.md#ap-s50)/[@AP-S53](./bdd.md#ap-s53)。
- **会话路由同步（`AppChat.tsx` + `router/index.tsx`，2026-10-05 增补）**：当前会话 id 写入路由 `/team/:teamId/app/:appId/chat/:sessionId?`（可选段；`AppLayout.FULLSCREEN_PATH` 正则同步兼容带会话段 URL）。点击会话、首轮发送创建会话时 `navigate` 到带会话段地址（新对话/删除当前会话回退无会话地址，删除用 replace）；刷新/深链/前进后退经 URL 会话段副作用恢复会话——副作用**只响应 urlSessionId 变化**（prevUrlSessionRef 记录上一次值），并与渲染期同步的 `activeSessionRef` 比较防止重选当前会话（防护「新对话清空 active 但 URL 尚未更新」的一帧误判把旧会话又选回来）；会话列表晚于消息到达时按会话绑定 promptId 回显专家高亮。行为见 [@AP-S50](./bdd.md#ap-s50)。
- **多会话并行（`AppChat.tsx` + `chat/useWorkflowRunSteps.ts`，2026-10-08 增补）**：消息/流式态/流程执行过程改为**按会话 id 分桶**（`messagesBySession`/`sendingBySession`/`runStates`，agent 经 `agentsRef: Map<sessionId, HttpAgent>` 持有）——发送时锁定会话写入，切走不打断、切回恢复实时现场（流式中的会话 `selectSession` 不回拉服务端历史，防丢本轮内容）；「新对话」只切换视图，输入卡立即可发送新会话；发送/停止仅作用于当前查看的会话；首轮创建会话后**立即**刷新会话列表（不等流结束），进行中会话在侧栏以呼吸点标识（`appChat.sessionStreaming`，zh/en）；删除会话/切换应用时中止对应流并清理分桶。**关键坑**：react-router 导航状态经 `startTransition` 提交，异步延续里（首轮 `createAppSession` 后）`navigate` 的渲染可能**晚于用户下一步操作**（如点「新对话」）——迟到的 `/chat/{id}` 回声被 URL 恢复副作用误判为深链、把视图拉回旧会话（发消息后立刻点新对话即复现）。修复：自主导航统一走 `navigateSession`（登记会话段目标 + 时间戳），URL 恢复副作用对**窗口内（500ms）到达且目标属于本页导航过的**会话段变化视为自身回声忽略，前进/后退/深链照常恢复。流程执行过程状态抽为纯函数（`createWorkflowRunState`/`applyWorkflowEvent`/`finishWorkflowRun`），`useWorkflowRunSteps` hook 基于其重实现供调试面板单会话场景复用。行为见 [@AP-S88](./bdd.md#ap-s88)。
- **流程应用共用对话页的裁剪（`AppChat.tsx`，2026-09-20 增补）**：流程应用发布后同样经 `AppChat` 对话，但按应用详情 `appType=workflow` 裁剪 Agent 专属能力——应用设置面板与入口、专家（当前/热门）、技能勾选、工具审批模式不展示且不发起对应请求（流程对话后端不装配这些能力）；会话/开场白/快捷输入/附件照常。详见 [../app-workflow/sdd.md](../app-workflow/sdd.md) D36（行为 [@WF-S42](../app-workflow/bdd.md#wf-s42)~[@WF-S44](../app-workflow/bdd.md#wf-s44)）。
- **访问点**：已交付（4a/4b/4c）；2026-11-13 起内部应用同样可配置，见决策 D57。

## 6. 关键决策

- **D1 应用类型语义**：`0=Agent 应用`、`1=流程应用`；同步修正 `app.app_type`、`AppEntity`、`AppConfiguration` 的旧注释（原为「普通应用/流程编排」）。
- **D2 创建权归团队管理员**：应用是团队下的产物，与知识库/插件一致按团队角色门禁；Member 只读。
- **D3（修订）本期交付基础信息 + 头像 + 授权/公开开关**：名称/描述/头像与 `is_external`/`is_auth`/`is_public` 开关在**创建与编辑**时都可设置。**仍未开放**：启用/禁用（`is_disable`）、分类绑定（`classify_id`）、删除、列表分页与筛选。
- **D4（修订）Agent 应用的配置/会话表已落地**：`app_agent_config` / `app_agent_session` / `app_agent_message`（库表 `app_agent_*`），取代 legacy `app_chatapp*`。**流程应用**的配置表仍暂缓，待流程引擎方案确定后再设计，避免先建表后返工。
- **D5 头像防伪造**：`objectKey` 必须是 `file` 表中 `is_uploaded = true` 且未删除的记录，否则 404。
- **D6 用户上下文经 IUserIdContext**：Handler 不注入 `IUserContextProvider`（仓库铁律）；上下文属性加 `[JsonIgnore]`，避免 `ContextUserId` 出现在 OpenAPI 查询参数/请求体中。
- **D7 team_id 类型**：表列为 `int`（既有设计），命令层用 `long` 与 `ITeamService.GetMyRoleAsync` 对齐，写入时收敛。
- **D8 表名与语义**：legacy `app_chatapp`（注释「普通应用」）→ `app_agent_config`（「Agent 应用配置」），一张表承载 Agent 应用的应用级配置。
- **D9 `model_id` 用 uuid**：对齐 `AiModelEntity.Id`（Guid）。legacy `app_chatapp.model_id` 为 `integer`，属旧库遗留口径，**本模块不复用**；同理 `app_id` 为 uuid（`app.id`）、`wiki_ids` 元素为 int（`wiki.id`，注意与 legacy 的 bigint 假象区分）。
- **D10 绑定关系用 JSON 文本而非关联表**：`wiki_ids` / `plugins` 直接存 JSON 数组（一表搞定，读写原子）。代价是无法用 SQL 反查「哪些应用绑定了某插件」，需要时按需再拆关联表；绑定对象的**团队可访问性校验放应用层**，不建物理外键。
- **D11 消息顺序用 `seq`**：`app_agent_message.id` 是 `uuid_generate_v4()`（非时序），同一请求内 user/assistant 两条消息的 `create_time` 可能相同，因此**不依赖 id/时间戳排序**，用会话内自增 `seq`，并加唯一索引 `(session_id, seq)`。
- **D12 `execution_settings` 为 JSON 对象**：存 `{}`（temperature/topP/maxTokens 等键值）。legacy 默认写成 `'[]'` 系误用；`wiki_ids` / `plugins` 则统一为 JSON 数组 `[]`，两者语义不同、默认值不同。
- **D13 会话归属与外部访问预留**：`app_agent_session.create_user_id` 为会话归属用户，`user_type` 对齐 `MoAI.Infra.Models.UserType`，为「外部用户使用应用」预留；当前仅内部用户（`Normal=3`），不实现对外访问。
- **D14（入口修正）应用管理只在团队内，成员只能用**：移除侧边栏一级「应用」与 `/app` 页面，改为团队页的「应用」分区（`/team/:id/apps`）。原跨团队聚合页把管理放到团队之外，方向错了。同时按角色收敛团队页分区——Member 只保留 信息 / 应用 / 知识库，管理分区与应用配置对成员不可见（URL 直达也回落信息页）；后端权限不变（Member 403 / 非成员 404），前端只是不渲染。
- **D15（创建带头像）头像先直传、再随创建请求提交**：应用 id 要到创建成功才生成，无法先调 `POST /{id}/avatar`。因此在新建弹窗内选图即走存储直传拿 `objectKey`，点确定时作为 `CreateAppCommand.Avatar` 一并提交；服务端对 `avatar` 执行与头像接口**完全相同**的「必须已登记上传」校验（伪造 → 404）。这样避免了「先建空应用再补头像」的两段式失败态（应用建了但头像失败）；编辑态仍走独立的 `POST /{id}/avatar`（选中即生效）。
- **D16（已废止，被 D23 取代）**：原 D16 决定「允许外部使用」写 `enable_foreign`。该列已删除，统一改用 `is_external` / `is_auth` / `is_public`，见 D23。
- **D17（列表改卡片 + 管理页收口）**：应用列表由 `DataTable` 改为**卡片网格**，卡片右上角「管理」进入独立管理页；原编辑弹窗的职责（基础信息）并入管理页，`TeamApps` 只保留创建。理由：卡片更适合应用这类带图标的对象，且把「基础信息 + 资源配置」收口到一处，避免列表页同时承载编辑与配置两条入口。
- **D18（配置读权限给成员）**：`GET /agent-config` 允许团队 **Member** 读（配置属于「使用应用」的一部分，与列表/详情同级），写仍限 Admin+。若后续需要隐藏提示词，再按角色裁剪响应字段即可，不改接口形状。
- **D19（绑定校验在应用层，越权 400）**：`wiki_ids`/`plugins` 取值为「该团队有权使用」的资源，校验放在 `SaveAppAgentConfigCommandHandler`（wiki 按 `team_id`、plugin 按团队自有或系统公开/已授权），**不建物理外键**（沿用 D10）；内容越权返回 **400**（区别于角色的 403），且校验先于写入，失败不落库。
- **D20（配置保存为整体替换）**：管理页所有配置项共用一个 `PUT /agent-config`，提交时携带完整 `{modelId, prompt, wikiIds, plugins}`。不做「按字段局部更新」的接口，避免并发/漏字段导致绑定被静默清空。
- **D21（管理页不做左侧菜单，单页左右分栏）**：初版管理页照 `WikiDetail` 用「左 `Menu` 分区 + 右 `Content`」，把基础信息/插件/知识库/提示词拆成四个分区。实际使用中配置项只有四项、且互相有关联（模型 + 提示词 + 插件 + 知识库共同定义一次对话），分区切换反而要来回跳，于是**去掉左侧菜单**，改为**一页左右两栏**：左栏应用信息、右栏 Agent 配置。路由随之简化为 `/team/:teamId/app/:appId`（去掉 `:section?`），页面内不再有 URL 级的子状态。
- **D22（对话模型取值范围 = 团队可用模型）**：`modelId` 写 `ai_model.id`（D9），取值来源 `GET /api/team/{id}/ai/model/available`（公开模型 + `ai_model_authorization` 已授权本团队的私有模型 + 团队自有渠道模型，且模型与渠道均启用；原团队「模型网关」查询随网关下线迁至 aichannel 模块），不在应用模块另造一份模型可见性逻辑。服务端同样按这套口径复核（`SaveAppAgentConfigCommandHandler.ValidateModelIdAsync`）：模型不存在/未启用/渠道停用 → 400，私有模型未授权本团队 → 400。**未选模型允许**（落空 Guid），此时是否回落到默认模型属于会话运行阶段的事。
- **D23（`is_external` 唯一区分内外，废弃 `enable_foreign`；2026-11-13 由 D57 收敛）**：`false`=内部应用、`true`=外部应用；`is_auth` 仅外部应用有意义（**已退役，D57 起字段忽略、列恒 false**），`is_public` 仅内部应用有意义（是否公开到平台）。创建/更新校验组合：外部应用 `isPublic=true` → 400；`isAuth` 不再校验。旧列 `enable_foreign` 从库与代码移除。
- **D24（内部应用可见性隔离 + 公开广场）**：`QueryApps` 固定过滤 `is_external=false`（内部用户看不到外部应用）；外部应用走独立 `/app/external/list`（Admin+）。内部应用 `is_public && 已发布 && !is_disable` 时，`GET /app/public/list` 对任意登录用户可见，非成员可读详情（`myRole=-1`）、查/建自己的会话并对话；外部应用禁止走内部会话。
- **D25（外部应用在团队内管理；2026-11-13 由 D57 收敛）**：外部应用仍属团队、由团队 Admin+ 在「外部应用」分区创建与配置，复用同一套 `app_agent_config`；是否可被外部访问由**发布状态**决定（`is_auth` 已退役，外部应用一律匿名开放），外部访问链路见 [@EA-S1](./bdd.md#ea-s1)~[@EA-S19](./bdd.md#ea-s19)。
- **D26（应用接入放在 app 模块；2026-11-04 去范围化 / 2026-11-13 收敛）**：`access_app` 的 CRUD 直接放 `MoAI.App`（Shared/Core/Api），不新开模块；原因：它只服务应用、依赖 `app.is_external`，且单表 CRUD，独立模块的装配成本不划算。key 明文列存储，创建时生成并在创建响应返回，**列表中回显完整 key（支持再次查看，前端默认掩码、点击展开/复制）**；`app_ids`/`scopes` 均已退役（moai-ac- 团队级全量访问 `/api/teamres`，不再按应用授权）；key 换应用 token 已实现，key+externalUserId 换用户 token 已退役（D57）。

- **D27 工作台分区用左侧菜单**：修订原 D21「管理页不做左侧菜单」——分区由 1 个增至 4 个后必须有导航，采用与 `WikiDetail`/`TeamManage` 一致的 `Layout` + `Sider` + `Menu`，配置分区内部再左右分栏（左配置、右调试）。
- **D28 调试会话复用现有对话链路 + Redis 注册表**：不新建 AG-UI 端点与 store；dispatcher 在 DB 无会话行时回落 `IDebugSessionRegistry` 解析，判定归属后按调试装配。
- **D29 调试不落库靠「无 session 行」自然成立**：`AppChatFlushService.FlushAsync` 查不到会话行即 return，无需新增 `is_draft` 字段；`isDebug=true` 时工厂跳过用量计数器（不计用量）。
- **D30（双 audience 隔离）**：外部 token audience = `Server|external`（`ExternalAuthDefaults.BuildAudience`），与内部 JWT（aud=Server）同钥不同 aud，双向天然拒绝；这是「外部 token 不能访问正常接口」与「内部 token 不能访问外部接口」的唯一守卫，无需逐接口判断。
- **D31（应用/用户/匿名三类 token 统一出口）**：均由 `ExternalTokenProvider`（接口在 App.Shared，实现 `[InjectOnScoped]` 于 Core）签发；应用 token 对象是接入本身（不落 external 行），用户/匿名 token 主体是 `external_user.id`。用户 token 用 claim `appid` 圈定**单应用**授权（用户要求「只能访问一个应用」），授权判断统一走 `ExternalTokenContext.AppIds`。
- **D32（refresh 旋转 + 库内重建授权）**：refresh_token 无状态 JWT 只存主体；每次刷新查库恢复最新授权并签发新 token 对——接入的 `app_ids` 收窄、外部用户换绑应用、接入被删（吊销）都即时反映。access token 剩余有效期内的已签发凭据不做即时吊销（无状态 JWT 的既有取舍，见已知问题）。
- **D33（/api/teamres 拦截器形态）**：采用与网关一致的「`[AllowAnonymous]` + 显式认证」而非 `[Authorize(AuthenticationSchemes=...)]`——因为 `ApiApplicationModelConvention` 会给无 `[AllowAnonymous]` 的端点自动补默认 scheme 的 `[Authorize]`，且 `CustomAuthorizaMiddleware` 只认内部 JWT 的用户态。外部身份经 `ExternalTokenContext`（claims 解析产物）显式传给 Handler，不注入 `IUserContextProvider`。
- **D39（外部会话复用内部派发链路）**：`ExternalAuthenticationMiddleware`（注册于 `CustomAuthorizaMiddleware` 之前）对 `/api/teamres` + Bearer 用外部 scheme 认证并把 `external_user.id` 写入 `ClaimTypes.NameIdentifier`——`UserContextProvider` 沿用内部解析得到 `UserId=external_user.id`，`AppAgentDispatcher` 的「会话归属 = CreateUserId」校验与 `AppAgentFactory` 装配**零改动**复用（会话行 `user_type=External`、`create_user_id=external_user.id`）。外部对话端点在 `AppAgentEndpointMapper` 挂同一 `AgentName`（同 `AppAgentSessionStore`）；AG-UI 端点**不经 MVC `/api` 前缀 convention**，模板需写完整路径。应用 token（`typ=externalapp`）无数值主体，`NameIdentifier` 固定 0，不能发起会话等用户级操作（403）。
- **D30 调试会话 TTL 独立**：注册表 2h 滑动续期；前端刷新即弃用 id；残留热态键靠既有 24h TTL 清理。
- **D31 日志为压缩后视图**（Phase 2）：不做原始消息留存；外部身份按 `user_type` 区分展示。
- **D32 监控基于聚合用量表（无趋势）**（Phase 3 已交付）：直接查 `ai_model_token_audit`（`UseType=App` + `use_resource_id == appId`，该列为 Guid，无需 D6 字符串化迁移）交付汇总 + 按模型分布；**不含按日趋势**（聚合表逐维一行、无时间分桶），趋势需逐次用量日志或按日聚合，留后续。
- **D33 访问点（已交付，2026-11-13 扩展）**：外部应用=匿名开放入口（组件自动匿名换 token）；内部应用=身份穿透入口（访问用户 token + 公开 AG-UI 地址），见 D57。
- **D40 对话开场白为前端展示消息，随应用详情下发**：开场白（启用开关 + 内容）存 `app_agent_config`，语义是「新会话开始时的第一屏引导」——**不参与模型上下文、不入会话历史**（区别于系统提示词，也不经对话端点下发）。挂载点选 `GET /app/{id}` 应用详情而非 `/agent-config`：聊天页用户多为 Member，详情本就成员可读，避免为取开场白抬高权限门槛。开关与内容分离：关闭开关保留内容，重新打开无需重写；`enabled && 内容非空` 才生效。
- **D41 沙箱资源上限强校验（2026-09-19）**：`execution_settings.sandbox` 的存活时间 / CPU / 内存不得超出超级管理员在系统设置配置的上限（见 [../settings/sdd.md](../settings/sdd.md) 决策 9）。校验在 `SaveAppAgentConfigCommandHandler` 经 `SandboxSettingsLimitValidator`（纯函数，`App.Core/Validation/`）执行：**仅本次保存启用沙箱时强校验**——未启用仅暂存不生效，避免 root 收紧上限后连带阻断其他字段的保存；CPU/内存按 K8s 数量解析比较（解析器 `SandboxQuantity` 在 Settings.Shared，前后端语义一致）。上限对配置页经 `GET /app/sandbox-limits` 下发（登录可读，非敏感值；`/api/settings` 为 admin 专属不能复用），前端 InputNumber max 与保存前拦截为体验层，后端 400 为最终防线。行为见 [@AP-S48](./bdd.md#ap-s48)。
- **D42 发布配置快照双轨（2026-09-20）**：镜像 `app_workflow_config` 的 `PublishedDefinition` 模式——`app_agent_config` 现有列即「草稿」，新增 `published_config`（发布时整行快照 JSON，契约 `AppAgentConfigSnapshot` 于 Database.Shared，供 App.Core/App.Workflow.Core/AI.Core 三层共用）与 `status`（0=草稿有未发布变更）。**发布**（`PublishAppCommandHandler`，行不存在以默认值建行）写快照并置 status=1；**保存**（含流程应用开场白 upsert）只改草稿并置 status=0；**取消发布**保留快照（与流程保留 `PublishedDefinition` 一致），运行时按 `publish_status` 门控。**读取**：`AppAgentFactory` 对正式会话（非调试）解析快照克隆实体（模型/提示词/插件/技能/执行参数与 `context.Config` 下游全走快照，调试会话与未发布应用走草稿；快照为 null 的存量已发布应用回退草稿行）；`QueryAppCommandHandler` 详情开场白、`AppChatFlushService` 落库压缩同规则；`agent-config` 查询响应新增 `status` 供前端提示「重新发布后生效」。流程应用开场白（D18 复用本表）随 `PublishAppWorkflowCommandHandler` 一并快照，`workflow/config` 的 `status` 合成「编排定义 ∧ 开场白」。行为见 [@AP-S54](./bdd.md#ap-s54)。
- **D43 快捷输入为管理员配置的展示型数据（2026-09-20）**：存 `app_agent_config.quick_inputs`（JSON 字符串数组，与 wiki_ids/plugins 同模式），**不参与模型上下文**，仅聊天页欢迎态展示与点击发送；随 `GET /app/{id}` 应用详情下发（复用 D40 开场白的挂载点与发布快照双轨，D42 契约 `AppAgentConfigSnapshot` 增 `quickInputs` 字段）。上限 10 条 × 200 字在命令 Validate 与前端双侧校验；保存语义对齐 `skills`：请求携带才覆盖（null=保持原值），空数组清空，入库前规范化（去空白/丢空串/去重）。流程应用不开放编辑（设计器系统设置仅维护开场白）。行为见 [@AP-S57](./bdd.md#ap-s57)。
- **D44 流程应用绑定为工具（2026-09-20）**：Agent 应用可把本团队**已发布**流程应用绑定为工具（`app_agent_config.workflow_apps`，保存时强校验团队/类型/发布状态；null=保持原值、空数组清空，随 D42 快照整行发布）。运行期由 `WorkflowAppToolProvider`（AI.Core/Tools，Order=11）装配：每个绑定的流程应用产出一个 `workflow__<应用名>` 工具（同名加短 id 后缀），参数契约 `{"query": "..."}`（兼容 question/input/text/prompt 与纯 JSON 字符串），调用经 `IWorkflowAppChatInvoker` **按发布快照**执行一轮流程，结束节点输出以 `{success, reply, instanceId}` 回传（中文不转义）；会话 id 透传使流程内 `sys.conversationId/sys.history` 与当前对话一致。**关键约束**：`IWorkflowAppChatInvoker` 在本提供者必须经 `IServiceProvider` 惰性解析——其实现构造链（WorkflowEngine → INodeExecutorRegistry → AiChatNodeExecutor → 宿主 IAiChatClient → AppContextProviderFactory）回到 `IEnumerable<IAppToolProvider>` 本身，构造注入形成 DI 环导致解析死锁（E2E AP-59 实测）。流程应用被取消发布/禁用后工具自然下线；审批模式下 workflow 属重要工具需人工批准。行为见 [@AP-S61](./bdd.md#ap-s61)/[@AP-S62](./bdd.md#ap-s62)/[@AP-S63](./bdd.md#ap-s63)。
- **D48 沙箱出站网络策略与平台管控（2026-11-03）**：`execution_settings.sandbox.network` 升级为 per-rule 模型 `{ defaultAction: allow|deny, rules: [{ action, target, ports? }] }`——target 支持域名/`*.`通配符/IP/CIDR，`ports` 仅限 IP/CIDR 目标（域名目标在 DNS 层评估无端口维度，服务端亦拒绝），单条 ≤16 端口、每策略 ≤100 规则；旧 `egress` 字符串数组只读兼容（默认 deny→放行名单、否则拒绝名单），保存校验与读取统一经 `SandboxNetworkTarget`（Settings.Shared，前后端同语义）。**黑名单语义修复**：defaultAction 留空且有规则时显式按 allow 下发（OpenSandbox 缺省 deny，否则黑名单变全禁）。**平台管控双保险**：保存时校验（`SandboxSettingsLimitValidator.ValidateNetwork`，deny/intranet 模式下默认 allow 一律 400）+ 运行时兜底（`SandboxNetworkPolicyBuilder`，AI.Core，deny/intranet 强制默认 deny、intranet 注入内网网段放行并与应用 allow 规则去重，对经 `IAppSandboxService` 创建的所有沙箱生效含技能沙箱）；策略仅在沙箱创建时下发，改配置对已存活沙箱不回溯（TTL 15 分钟自然收敛）。管控模式与网段设置见 [settings/sdd 决策 18](../settings/sdd.md)；dns 模式下 CIDR/IP 规则不被强制执行、须部署层 `dns+nft`（见 [deployment/docker.md](../deployment/docker.md)）。行为见 [@AP-S125](./bdd.md#ap-s125)~[@AP-S127](./bdd.md#ap-s127)、运行时 [@AI-S35](../ai/bdd.md#ai-s35)/[@AI-S36](../ai/bdd.md#ai-s36)。
- **D49 沙箱命令过滤拦截（2026-11-04）**：`sandbox_run_shell.command` 与 `sandbox_run_code.code`（Jupyter 等价任意代码执行，`language=bash` 直通 shell，仅拦 shell 会被 code 通道绕过）在执行前经 `SandboxCommandGuard`（AI.Core/Sandbox）按禁用模式清单匹配，命中即不执行并返回结构化错误给模型（对话不断、结果落会话历史）。**双层清单取并集**：平台级 `SANDBOX_DENIED_COMMANDS`（换行分隔模式，root 全站强制、应用不可覆盖；行存在空串=关闭、仅行缺失回退内置基础危险命令集约 18 条）+ 应用级 `execution_settings.sandbox.commandFilter{enabled,deny[]}`（随发布快照，enabled=false 时仅平台级生效）。**匹配语义**（`SandboxCommandPatterns`，Settings.Shared，前后端同构）：模式默认全词边界匹配（`rm` 不误杀 confirm）、`regex:` 前缀原生正则（须可编译）、大小写不敏感；shell 按操作符（`; && || | &` 换行）粗拆段并逐段与首词（剥 sudo）匹配，code 整段匹配；每条 ≤200 字符、每清单 ≤100 条。挂点在 `SandboxAppToolProvider` 的两个执行闭包（每轮装配读一次平台清单快照，清单更新对已装配轮次不回溯）；文件类沙箱工具与技能装载（只写文件）不拦。**定位声明：命令过滤是纵深防御的一层、不是安全边界**（bash 拆段为尽力而为，引号内操作符可能误拆；沙箱容器隔离与网络策略才是边界）。不落独立审计库（拦截反馈随工具结果落会话历史 + ILogger 警告），审计扩展为已知问题。行为见 [@AP-S128](./bdd.md#ap-s128)/[@AP-S129](./bdd.md#ap-s129)、拦截逻辑 [@AI-S37](../ai/bdd.md#ai-s37)、平台设置 [@SET-S94](../settings/bdd.md#set-s94)。

- **D50 多模型绑定与对话端模型切换（2026-11-04）**：`model_id` 语义升级为「默认对话模型」，新增 `model_ids` JSON 数组列（含默认模型、去重、≤20 个，保存时逐个与默认模型同口径校验团队可用性——复用 `ValidateModelIdAsync`，且默认模型必须落在列表内；null/空归一为仅默认模型，存量客户端与单模型应用行为不变）。**发布快照**（D42 `published_config`）随整行携带 `modelIds`，存量快照无该字段时运行时归一为 `[快照 modelId]`。**对话端切换**：前端每轮经 SSE 请求头 `X-Moai-Model-Id`（`AppAgentConstants.ModelHeaderName`，仿审批模式头）携带所选模型，`AppAgentDispatcher.ResolveRequestedModelId` 解析（非法值按未携带）→ `AppAgentFactory` 解析链=所选 ∈ 生效配置可选列表且团队可用 → 用之，否则**静默回退默认模型**（管理员调整配置后旧会话的旧选择平滑降级，不炸会话），默认也不可用才拒绝（既有 400 语义）；不携带（外部渠道/ACP/A2A/嵌入）按默认模型。**实际模型贯穿**：装配成功后写 `app_agent_session.last_model_id`（仅变化时写，调试会话不落库），`QueryAppSessionContextUsageCommandHandler` 回显优先取它（已不在可选列表时落回默认）；压缩预算与摘要模型回退对象按本轮实际模型推导（`AppAgentBuildContext.ChatModelId` → `AppCompactionStrategyFactory.BuildAsync(chatModelId:)`，用户切到小窗口模型后阈值跟随）；次级管线（子代理、Agent-as-tool、标题提炼）固定默认模型。**回显面**：`agent-config` 响应加 `modelIds`（管理页）、`userconfig` 响应加 `defaultModelId`/`modelIds`（按发布快照生效口径，对话端切换器数据源）。坑：`AppController.SaveAppAgentConfig` 手动逐字段构造 Command（ContextUserId 后置回填），新字段必须同步补透传（首轮联调 modelIds 落 null 即此因）。存量库 `asserts/app_agent_config_model_ids.sql` + `asserts/app_agent_session_last_model.sql`（启动幂等补列已内置）。行为见 [@AP-S138](./bdd.md#ap-s138)/[@AP-S139](./bdd.md#ap-s139)/[@AP-S140](./bdd.md#ap-s140)。
- **D51 对话输入卡共享组件与调试面板一比一还原（2026-11-05）**：配置页调试面板输入卡原为简化版（TextArea+模型切换器+发送），与真实对话页输入卡差距明显；用户要求复用并一比一还原。①**抽共享组件**——AppChat 内联输入卡抽为 `chat/ChatComposer.tsx`（展示组件：TextArea+附件 chips+底部附件按钮/审批模式切换/模型切换器+右侧发送/停止；`contextUsageNode?: ReactNode` 透传上下文用量环，不传即隐藏；发送禁用逻辑——空输入且无附件、附件未就绪/失败阻断——内聚组件），附件上传/提取状态机抽为 `chat/useChatAttachments.ts`；两页共用后调试面板与对话页输入卡天然同构，不再各自手写（样式继续走 `app-chat.css` 全局类）。②**调试面板能力对齐**（[@AP-S148](./bdd.md#ap-s148)）——附件全链路复用（后端多模态注入对调试会话同样生效）；审批模式初始取 userconfig、面板内切换**仅本地生效不持久化**（调试不写用户级偏好，与真实对话页 `saveAppUserConfig` 的差异是有意设计）；工具调用展示对齐（call_tool 解析/ui_ 工具卡+`ChatSidePanel` 侧边栏/非豁免工具挂起 awaiting）。③**调试审批决策**（[@AP-S149](./bdd.md#ap-s149)）——审批闸口对调试会话同样生效（`AppAgentDispatcher` 调试回落路径透传审批模式头），但 `DecideAppSessionToolApprovalCommandHandler` 原只查 `app_agent_sessions` 归属 → 调试会话 404；改为查库失败回落 `IDebugSessionRegistry` 校验归属（`UserId` 一致放行，否则维持 404），决策仍落同一 Redis 审批记录。**边界**：调试会话不落库不计用量 → 上下文用量环不出现；专家绑定不支持（@AP-S147 已知边界）；i18n 清理无人引用的 `appDebug.empty/placeholder/send/stop`。行为见 [@AP-S148](./bdd.md#ap-s148)/[@AP-S149](./bdd.md#ap-s149)。
- **D52 绑定团队智能体与运行时派发（2026-11-05，team-agent Phase 2）**：Agent 应用绑定团队智能体资产（team_agent：主智能体+≤20 子智能体，参考 opencode agent 设计，替代 workflow 编排），落地 team-agent sdd §7 预留的「应用绑定 + 运行时派发」。①**绑定**——`app_agent_config` 新增 `team_agent_ids`（JSON uuid 数组 ≤20，本团队启用中智能体）与 `default_team_agent_id`（空=列表第一个），保存校验：绑定须开启子代理协作（派发工具由协作链路注册，生效口径=请求携带 subAgent 优先、未携带看库中现值）、智能体存在/启用/归属、默认 ∈ 列表、外部应用拒绝；依赖为**弱依赖**（team-agent D3 既定语义）：主依赖缺失不阻断绑定，agent-config 的 teamAgents 选项随带声明依赖（mainPluginIds/mainWikiIds/mainGraphIds）供前端对比应用绑定提示「一键添加」补齐，子依赖是运行时白名单不做保存校验；`AppController.SaveAppAgentConfig` 手动构造 Command 须透传新字段（D50 同坑二次踩）。②**快照冻结**——发布时把绑定智能体定义（主提示词/主依赖/子智能体定义）内嵌进快照 `teamAgentDefs`（`SnapshotTeamAgent/SnapshotTeamAgentSub` DTO，Database.Shared.Aggregates），发布后编辑/删除/停用智能体不影响线上；发布时存在已删除/停用绑定 400；调试会话按实时行装配（草稿跟随）。坑：`team_agent.subs` 由 TeamAgentJson 按 camelCase（Web）序列化，App.Core/AI.Core 反序列化必须同口径带 Web options（首轮默认大小写敏感解析致子智能体 Key 全空、具名工具静默回退通用 spawn）。③**运行时注入**——`X-Moai-Team-Agent-Id` 请求头（`AppAgentConstants.TeamAgentHeaderName`，D50 镜像）→ `AppAgentFactory.ResolveActiveTeamAgentAsync`：激活=请求头（∈绑定列表）> 默认 > 列表第一个，定义优先快照内嵌、缺失（调试/存量快照）查实时行，未绑定/定义缺失回退现状不炸会话；主提示词按「应用提示词 → [协作模式：{名称}] 主提示词 → 专家提示词」层级插入；会话落 `last_team_agent_id`（镜像 last_model_id）；外部应用 `CloneWithExternalRestrictions` 兜底解绑。④**具名派发**——`SubAgentAppToolProvider` 按生效智能体 Subs 逐个注册 `subagent_{key}` 工具（描述=子描述+委派说明，Kind=subagent）**替代**通用 `spawn_subagent`（无子智能体时保留通用，存量 SA 链路不变）；`SubAgentInvoker.InvokeNamedSubAsync`：模型跟随主会话本轮实际模型（`ChatModelId`，解析失败回退应用默认），子会话提示词=应用提示词+[子智能体：{名称}] 描述+子提示词+执行要求+[子代理模式] 后缀，工具按「声明即边界」收缩（子声明 ∩ 应用绑定的插件/知识库/图谱，技能/流程/Agent 应用/沙箱/前端展示工具清空，深度恒 1 与无记忆由 IsSubAgent 装配天然保证），超时/截断沿用 subAgent 配置。⑤**回显面**——`agent-config` 加 `teamAgentIds/defaultTeamAgentId/teamAgents`（实时行含停用标记），`userconfig` 按快照生效口径加 `teamAgents/defaultTeamAgentId`（对话端切换器数据源）；前端配置页「子代理协作」下方加团队智能体多选（带头像）与默认智能体下拉（≥2 才显示，关闭协作清空绑定），对话端 ChatComposer 加智能体切换器（**仅 ≥2 个时展示**，单选后端直接生效）并随每轮下发请求头，调试面板同构。次级管线（Agent-as-tool 嵌套执行）走目标应用快照默认智能体，无需改动。行为见 [@AP-S150](./bdd.md#ap-s150)~[@AP-S156](./bdd.md#ap-s156)，绑定资产与管理面见 [team-agent/sdd.md](../team-agent/sdd.md)。
- **D53 绑定与子代理协作解耦 + 子智能体过程实时可视化（2026-11-06，team-agent Phase 2 收敛）**：D52 把「绑定团队智能体」强校验在「开启子代理协作」上，语义混淆——绑定的本质是主智能体提示词注入主会话（opencode 的 primary agent 语义），子代理协作只控制子智能体派发工具是否注册（subagent 语义），两者应解耦。①**解耦**——删除保存校验 `EnsureSubAgentEnabledForTeamAgents`（`SaveAppAgentConfigCommandHandler`）与前端保存门禁/关闭协作自动清空绑定逻辑；配置页「团队智能体」绑定区独立分区固定渲染（外部应用仍隐藏），「子代理协作」区只剩开关+超时+结果上限；运行时本就支持（`ResolveActiveTeamAgentAsync` 与提示词注入不读 subAgent 开关），仅绑定不开协作=主提示词生效、无派发工具。外部应用两条限制（不能绑定/不能开协作）保持独立。②**注入块改造**（`AppAgentFactory.BuildTeamAgentBlock`）——标签 `[协作模式：{名称}]` 改 `[团队智能体：{名称}]`（不再暗示协作）；开启协作且有子智能体时追加 opencode 式名册「[可派发子智能体] 名称（工具名 subagent_{key}）：描述 + 派发说明」，主代理按职责自主决定派发；未开协作或无子智能体时注明独立完成、禁止虚构派发。③**过程实时可视化（moai.subagent）**——子代理执行原为后端黑盒（`SubAgentInvoker` 静默消费子会话流），现新增旁路通道实时注入主 SSE：`SubAgentChatStreamContract`（事件名 `moai.subagent`、媒体类型 `application/vnd.moai.subagent+json`，负载 traceId/agentKey/agentName/kind(started|text|toolCall|toolResult|completed|timeout|failed，枚举 camelCase 字符串)/text/toolName/result/finalText/elapsedMilliseconds）；`SubAgentProgressChannel`（AsyncLocal 有界通道，写满丢弃不阻塞主对话）由 `SubAgentInvoker.ExecuteSubAgentAsync`（通用/具名共用）发布子会话过程（正文增量有 2 万字符转发预算、嵌套工具经 call_tool 参数 toolName 解析真实名、结果摘要截 200 字、结束文本截 2000 字）；`AppAgentDispatcher.RunCoreStreamingAsync` 改合并循环——内层 `MoveNextAsync` 与通道读竞争（`Task.WhenAny`），窗口期事件先于内层块产出冲刷保持顺序，以合成 `AgentResponseUpdate(DataContent)` 注入同一 SSE，`AiCoreModule.MapProcessContent` 扩展第二媒体类型映射为 CustomEvent。**坑**：C# 异步迭代器 ExecutionContext 修改不跨 `MoveNextAsync` 段保留，须在每次内层 MoveNext 前重新 `SetPublisher`（该次等待子树=MAF 函数调用循环→工具→Publish 才能看到通道）；迭代器 `yield return` 不可位于带 catch 的 try 内，冲刷循环放 try 外。非流式管线（ACP/A2A/IM 渠道）无通道登记事件自然丢弃。④**前端嵌套活动卡（codex 风格）**——`agentChat.ts` 增 `SUBAGENT_CHAT_EVENT_NAME`/`SubAgentChatEventPayload`/`onSubAgentEvent`；trace 直接挂派发卡（`ToolCallDisplay.trace`，随会话消息作用域），`chat/subAgentTrace.ts` 的 `applySubAgentEvent` 把 started 绑定到首个同名执行中派发卡（`subagent_{agentKey}`/`spawn_subagent`，MAF 顺序执行保证唯一）、后续事件按 traceId 归并；`SubAgentTraceCard` 渲染头像/名称/子智能体徽标/状态/耗时 + 展开区（任务、嵌套工具步骤、流式正文、结论），运行中默认展开、完成折叠一行摘要；`subAgentProfiles`（userconfig teamAgents 按 key 映射）供头像与历史显示名。⑤**结论级历史回放**——过程事件不持久化；历史回放由 `selectSession` 把 `role=tool` 行按 toolCallId 回填 `ToolCallDisplay.result`，无 trace 的派发卡经 `buildHistoryTrace` 合成（任务取自 args.task、结论取自 AppToolResult.data）折叠展示。**切换器口径修正（同日）**：调试面板的团队智能体切换器选项原取 userconfig（快照口径），但调试对话按最新草稿装配——草稿新绑定的智能体在调试中生效却不出现在切换器；改为按应用草稿配置的启用中绑定取值（`getAppAgentConfig`，≥2 出切换器、默认=草稿 defaultTeamAgentId），正式对话页仍按快照口径（userconfig，发布后生效）。行为见 [@AP-S157](./bdd.md#ap-s157)/[@AP-S158](./bdd.md#ap-s158)/[@AP-S159](./bdd.md#ap-s159)。
- **D54 应用设置候选池收敛：绑定∪市场公开∪本人个人 + 绑定专家入口补齐（2026-11-06）**：用户定规——对话端「应用设置」可选专家/技能=①管理员配置应用时绑定 ②市场上架公开 ③用户个人，**不含团队全量**（团队资源经绑定筛选后开放；使用者可能非团队成员，无团队权限也不该读团队列表）。①**候选池后端聚合**——`QueryAppUserConfigCommandHandler` 一次查询组装双池：专家池=绑定（`app_agent_config.prompts` 配置顺序）∪市场公开（`IsPublic`）∪本人个人（`TeamId==0 && CreateUserId==me`），技能池同构（排除禁用、系统内置仅经绑定/市场入选），排序 绑定→市场（useCount 倒序）→个人（useCount 倒序）按 id 去重；响应新增 `promptOptions/skillOptions`（`AppUserPromptOption/AppUserSkillOption+isPublic`），`skills` 勾选语义改为「无配置行=绑定全集；有配置行=用户选择∩池」，`defaultSkills` 保留绑定目录语义。②**绑定专家入口补齐**——`prompts` 列（12a8c52a 埋点）此前无保存链路：`SaveAppAgentConfigCommand.Prompts`（int 数组，null=保持原值兼容旧前端）+ `ValidatePromptIdsAsync`（市场公开∪本团队，镜像技能绑定校验）+ `AppAgentConfigJson.ParseIntList/SerializeInts` + `AppController` 透传（D50 同坑：手动构造 Command 必须补字段）+ agent-config 回显 `Prompts`；发布快照不含 prompts（运行时按会话绑定 id 加载、无池校验消费方，绑定与技能同为草稿口径弱依赖）。③**校验口径收敛**——`SessionPromptHelper.EnsureUsableAsync` 签名 `sessionTeamId→appId`（去 ITeamService 依赖），放行=市场公开 ∪ 本人个人 ∪ 应用绑定；`SaveAppUserConfigCommandHandler` 技能校验从「仅绑定」改池口径（绑定 id 按配置 JSON 原样放行，容忍已删除/停用的存量勾选，避免禁用技能卡死用户保存其它偏好）；`CreateAppSession/UpdateAppSessionPrompt` 同步。④**运行时装配**——`AppAgentFactory` 技能装配从「用户勾选∩绑定」改「∩池（排除禁用）」，绑定在前保持配置顺序、其余按勾选顺序追加；调试会话仍绑定全集（应用默认视角）。⑤**前端**——AppChat 专家/热门专家数据源改 userconfig 池（删 getMyPrompts/getTeamPrompts/getTopUsedPrompts 三个团队口径请求，热门=池内 useCount 前 10）；AppUserSettings 技能选项改池、来源标签三态（市场/团队/个人，`is-market` 橙色 tag）；配置页「提示词」分组加可选专家多选（候选=本团队∪市场公开、来源后缀、回显 prompts）；i18n（expertMarket/skillMarket/boundPrompts*，zh/en）。行为见 [@AP-S160](./bdd.md#ap-s160)/[@AP-S161](./bdd.md#ap-s161)/[@AP-S162](./bdd.md#ap-s162)。
- **D55 资源命名规则 + 外部应用卡片开关改版（2026-11-07）**：①**命名规则**——应用名称与接入名称统一约束正则 `^[\u4e00-\u9fa5a-zA-Z0-9_]+$`（仅中文、英文、数字、下划线），`Create/UpdateAppCommand`、`Create/UpdateAccessAppCommand.Validate` 落 `Matches` 规则（长度上限沿用原值）；全平台同规则覆盖 prompt/skill/team-agent（含子智能体名）/wiki（含外部源名）/KG，前端各资源名称表单统一加 `NAME_PATTERN` pattern 校验（`ui/src/utils/validation.ts` + `validation.nameChars` i18n）；规则只约束新建/更新请求，存量特殊字符名称不回改（编辑时顺手改名）；**skill 提取预览（ExtractSkillPackageCommand）不设名约束**——名称来自 SKILL.md frontmatter，保存落库时经 CreateSkillCommand 校验。②**外部应用卡片开关**——「停用」全宽按钮改「管理」按钮下方小号 Switch（antd Switch，checkedChildren=停用/unCheckedChildren=发布，`busyId` 复用为 loading）：开启（发布）直接调用不确认，关闭（停用）经 Popconfirm 二次确认（复用 `appManage.unpublishConfirm` 文案，取消不改动——受控 checked 不回跳），流程应用与无管理权限者不渲染开关只显示「管理」；行为见 [@AP-S2](./bdd.md#ap-s2)/[@AP-S22](./bdd.md#ap-s22)/[@AP-S23](./bdd.md#ap-s23)。
- **D56 访问点显示形式与组件流式交互增强（2026-11-09）**：①**显示形式**——`app_access_point` 新增 `display_mode`（floating 悬浮组件（默认）/inline 内嵌小窗，`AccessPointDisplayMode` 枚举 + 存量库 asserts/app_access_point_display_mode.sql）；inline 由宿主页放占位容器（`data-target` 选择器或 `MoaiWidget.mount({ target })`）嵌入页面文档流、无悬浮按钮，两种形式面板头部均有 ⤢ 放大（近全屏浮层，Esc 还原）。②**开场白公开下发**——公开访问点响应新增 `openingStatement`（经 `AppAgentConfigSnapshot.ResolveEffectiveConfig(preferPublished:true)` 取**发布快照口径**，未启用/空为 null），组件新会话展示为首条助手消息（不参与模型上下文）；配置页嵌入片段随显示形式联动（inline 带占位容器 + data-target）。③**组件流式交互**——思考模型思考期不再空白：订阅 `onReasoning*` 事件以可折叠思考块实时渲染（正文首字到达自动折叠显示耗时，可展开回看），正文纯文本+光标流式、完成后转**自研轻量 markdown**（escape-first：围栏代码/行内代码/加粗/标题/列表/引用/仅 http(s) 链接，不引入 react-markdown 避免 IIFE 体积暴涨）；打字动效兜底、生成中发送按钮变停止（`HttpAgent.abortRun()` 保留部分内容）、失败重试重发、复制按钮、上滚暂停跟随+回到底部浮标。④**会话体验**——会话 id 持久化 localStorage（`moai-widget-session-{appId}`，Guid 白名单校验防注入），重挂载恢复最近会话历史（含思考块折叠展示，失效回退新建）；头部「新对话」清空并重开场白；会话改**懒创建**（首次发送才建），但打开面板即换 token（外部应用匿名换取、内部应用需 tokenProvider，接入错误尽早暴露）。⑤**修复**——访问点 position 读取侧统一归一化 camelCase（`AccessPointPositionText.Normalize`，兼容历史 kebab 存量与未配置行回退 bottomRight，原外部 Handler 默认 `bottom-right` 与组件判 `=== 'bottomLeft'` 永假的不一致一并修正）；**产物纪律**：widget 源码变更后必须 `npm run build:embed` 重建 wwwroot/embed/moai-widget.js（曾因产物过期仍调退役 /api/external/* 导致嵌入页组件整体不渲染）。行为见 [@EA-S21](./bdd.md#ea-s21)~[@EA-S24](./bdd.md#ea-s24)。
- **D57 外部应用授权退役 + 内部应用访问点身份穿透（2026-11-13）**：①**is_auth 退役**——`is_auth` 列保留但不再参与任何判定，创建/更新请求字段接收后忽略（列恒 false，组合校验删除；存量 `is_auth=true` 行由启动幂等 `UPDATE` 收敛，脚本 [asserts/app-is-auth-retired.sql](../../asserts/app-is-auth-retired.sql)）；外部应用一律匿名开放，`POST /api/teamres/token` 仅需 `appId` 即换匿名用户 token；`accessAppKey + externalUserId` 组合换外部用户 token 返回 400 并提示改走访问点；应用接入 key 仅保留团队资源用途。前端移除信息页「需要授权访问」开关、外部应用卡片「需授权/免授权」标签、嵌入代码 data-key/快速验证入口。②**内部应用访问点**——`PUT /api/app/{id}/access-point` 对外部与内部应用均开放；内部应用未保存配置时默认关闭（开启访问点即授权动作），外部应用保持默认启用。公开配置新增 `authMode`（open/token）与 `endpoints`（AG-UI 对话、会话创建/列表、会话消息模板、访问用户 token 颁发地址），内部应用匿名可读（未发布/禁用 404 不泄露存在性）。③**访问用户 token**——系统协作面新增 `POST /api/subsys/system/app-tokens`（`SystemAppAccessController`，SubsysAccessMiddleware 双轨鉴权 + `SystemFaceGuard`）：入参 `{appId, oauthProviderId, oauthSub, oauthUnionId?}`，按 `user_oauth_connection`（sub 或 unionId 任一命中）换算站内用户；未绑定 404 并指引先经系统用户接口建用户并绑定，多匹配 409，用户禁用 403，目标须为已发布未禁用且访问点开启的内部应用（外部应用 400）。签发 `typ=normal` token：sub=真实用户 id、claim `appid` 绑定单应用、`tokenType=accessuser`，响应回显 userId/userName/nickName；refresh 按库重建授权（用户未禁用 + 应用可用 + 访问点开启）。④**会话合并**——`ExternalAppAccessValidator.EnsureSessionIdentity` 统一解析主体：访问用户 token → 会话 `UserType.Normal` + `CreateUserId=真实用户 id`，与站内账号会话列表合并；外部 token/key 直连沿用 `UserType.External` + external_user.id。中间件对内部应用仅接受访问用户 token（否则 404），校验 token `appid`=路由应用、访问点开启（关闭 403 `access_point_disabled`）；`QueryExternalSessionMessages`/`AppAgentDispatcher` 增加应用绑定兜底（跨应用 404）。⑤**用户同步携带绑定**——`POST /api/subsys/system/users` 新增可选 `oauthProviderId/oauthSub/oauthUnionId`，upsert 后幂等绑定（同渠道+sub 已绑他人 409、同用户同渠道换 sub 409、未知渠道 400、幂等复用补写 unionId），响应新增 `oauthBound`；**绑定可行性在写用户前预校验**，避免冲突留下半成品用户。⑥**隐藏连接器**——`oauth_connection.is_visible`（存量库幂等补列）：false 时不出现在登录页 `oauth_prividers` 与个人中心 `bound_accounts`，管理端正常显示「隐藏」标记；绑定关系仍参与登录匹配、渠道归因与访问用户 token 换算（详见 [../oauthconnect/sdd.md](../oauthconnect/sdd.md) 决策 8）。⑦**前端**——访问点分区对内部应用展示「接入信息（身份穿透）」：token 颁发端点、AG-UI 直连示例（含 refresh）、组件 `tokenProvider` 示例；外部应用保留匿名嵌入片段。行为见 [@IA-S1](./bdd.md#ia-s1)~[@IA-S17](./bdd.md#ia-s17)、[@OC-S31](../oauthconnect/bdd.md#oc-s31)。

### D58 访问用户 token 首次申请自动初始化 OAuth 身份（2026-11-13）

`POST /api/subsys/system/app-tokens` 是第三方系统首次接入用户的唯一必经调用：调用方只提交第三方连接器 id、稳定 `sub`/`unionId` 和可选昵称，不提交 MoAI `userId` 或可控用户名。目标应用门禁在自动建户前执行；身份未命中时复用系统用户 upsert 命令，以 `oauth_<sha256>` 形式生成机器用户名，在同一事务内创建用户并写入 `user_oauth_connection`，随机密码不回传。数据库唯一索引和失败后重新查询保证并发首访只收敛到一个 MoAI 用户；旧 `/api/subsys/system/users` 仍用于资料同步，但不再是首次颁发 token 的前置步骤。响应 `userCreated` 仅表示本次是否新建用户。

### D59 系统应用接入与团队应用接入的权限边界（2026-11-13）

内部应用访问点的身份穿透只面向系统级接入：调用方必须是 `access_app.level=system` 的 `moai-sa-` 接入；`AppType=app` 表示系统级应用接入，`AppType=subsystem` 表示第三方系统，二者权限和接口一致，仅用途不同。团队级 `moai-ac-` 接入不能访问 `/api/subsys/**`。

### 工具人工审批（D-工具审批）

- 契约与键格式集中于 `MoAI.AI.AppToolApprovalContract`（AI.Shared，App.Core 引用之，避免环形依赖）：请求头 `X-Moai-Tool-Approval`（auto/approval，未携带按 auto）、Redis 键 `appagent:toolapproval:{id}`（记录）与 `appagent:toolapproval:pending:{sessionId}`（hash: field=审批 id, value=工具名，供决策接口按会话+工具名定位）；工具名/前缀契约常量（检索/技能/流程/Agent 工具名等）亦集中于此，闸口装配与 userconfig 下发同源。
- 闸口位置在 `AppToolContextProvider.InvokeJsonAsync`（call_tool 唯一同步调用点）：审批模式且工具 Kind ∈ {sandbox, dynamic, static, mcp, openapi, workflow, agentapp, skill, wiki, graph}（内部工具 memory/subagent 除外）时先 `AppToolApprovalService.WaitDecisionAsync`（400ms 轮询，最长 300 秒）再执行；拒绝/超时向模型返回说明性错误 JSON，对话流不断。知识库/知识图谱检索与技能装载自六类白名单改版（2026-10-30）起纳入审批范围（此前豁免，属行为变更：存量应用未配置白名单时审批模式下检索/装载同样挂起）。
- 审批模式为**用户级**偏好（`app_user_config.tool_approval_mode`），随每轮对话 SSE 请求头即时下发（改模式无需重启/下一轮即生效）；外部渠道/飞书等无请求头场景恒为自动模式。
- 前端审批卡由 AG-UI `TOOL_CALL_END` 事件解析 call_tool 内层 `toolName/argumentsJson` 驱动；豁免/自动放行清单均由 userconfig 下发（豁免清单当前为空，自动放行清单按 D45 解析），保证前后端判定同源。
- 审批等待期间 SSE 连接保持（无字节输出），Kestrel 无空闲响应超时；反向代理场景需放宽读超时（>300 秒）。

### 审批策略（D45 六类绑定资源自动放通与沙箱自动放行）

- **D45 审批策略（2026-09-20，2026-10-30 扩至六类）**：审批模式下的**应用级**放行白名单，存 `execution_settings.toolApproval` 节（`{ autoApprovePlugins: [uuid], autoApproveWorkflowApps: [uuid], autoApproveAgentApps: [uuid], autoApproveSkills: [uuid], autoApproveWikis: [long], autoApproveGraphs: [long], sandboxAutoApproved: bool }`，与沙箱配置同载体）——免加列、随 D42 快照整行发布（发布后改草稿不影响线上放行）。契约 `MoAI.AI.AppToolApprovalPolicy`（AI.Shared，闸口/保存校验/userconfig 三方共用）。
  - 判定：单源工具按 `AppTool.SourceId`（插件/流程应用/Agent 应用 id，由 Plugin/Workflow/Agent 提供者填充；技能装载工具补 `SourceId=skill.Id`）命中**各自类型**的白名单即放行（类型间隔离，同一 id 不跨类放行）；沙箱开关命中 `kind=sandbox`；多源检索工具（知识库/图谱）携带 `SourceLongIds`（全部绑定资源 id），须**全部命中白名单**才放行，任一未命中挂起。命中即直接执行不建待审批记录；其余工具仍按 D-工具审批挂起。用户切回自动模式则策略无差别全放行（既有语义）。
  - 保存校验：六类白名单必须是**生效绑定列表**的子集（插件/知识库/图谱按本次请求；流程应用/Agent 应用/技能未携带时按库中现值，外部应用技能固定空；未绑定/非法 id/结构不合法一律 400）；前端保存前先收敛（解绑资源自动剔出白名单）。
  - 下发：userconfig 按发布快照解析策略并展开为**工具名**清单（静态/动态=插件名，MCP/OpenAPI=`{插件名}__{函数名}`〔`AppPluginToolNaming`〕，流程应用=`workflow__{应用名}`、Agent 应用=`agent__{应用名}`〔同名加短 id 后缀，`AppResourceToolNaming` 与闸口装配同一去重规则〕，技能=`skill_{key}`，知识库/图谱=其全部绑定资源放通时下发检索工具名）与沙箱前缀 `sandbox_`，前端据此免展示审批卡（与豁免清单同一判定函数）。
  - 行为见 [@AP-S65](./bdd.md#ap-s65)~[@AP-S68](./bdd.md#ap-s68)。

### 外部应用能力限制（D46 沙箱与技能强制关闭）

- **D46 外部应用不能绑定技能也不能开启沙箱（2026-09-21）**：外部应用面向外部用户/匿名开放，技能包文件与代码执行面不可外溢，双层拦截：
  - 保存侧 `SaveAppAgentConfigCommandHandler`：`app.IsExternal` 时显式携带非空技能或执行参数中 `sandbox.enabled=true` 一律 400（判定复用 `SandboxSettingsLimitValidator.IsSandboxEnabled`）；保存同时把 `Skills` 收敛为 `[]`，历史存量随保存清空。
  - 装配侧 `AppAgentFactory`：对话装配对外部应用**克隆生效配置**（`ResolveEffectiveConfig` 结果可能是变更跟踪中的草稿行，禁止就地修改）——`Skills="[]"`、`Sandbox=null` 后回写 `ExecutionSettings`；沙箱/技能/审批策略工具链均按配置解析，一处生效覆盖发布快照与存量草稿、内部工作台/外部端点/调试全部对话入口。
  - 前端：外部应用配置分区隐藏「默认技能」「沙箱参数」与审批策略沙箱开关并加提示，保存固定 `skills: []`、`sandbox.enabled=false`。
  - 流程应用绑定为工具本就拒绝外部应用（`!IsExternal`），不受本决策影响。行为见 [@EA-S13](./bdd.md#ea-s13)、[@EA-S14](./bdd.md#ea-s14)。

### key 直连外部接入（D47 免换 token，2026-11-04 修订为凭证双轨）

- **D47 key 直连（2026-09-26；2026-09-27 团队接入 key 下线；2026-11-04 起为「moai-ac- 全量 + moai-tr- 包围圈」双轨，无范围概念）**：`ExternalAuthenticationMiddleware` 对 `/api/teamres` 支持三类凭证——外部 token（既有）、**应用接入 key（`moai-ac-`）**（Bearer 或 x-api-key，团队级**全量**访问，无任何范围勾选）、**团队资源 key（`moai-tr-`，见下方 2026-11-04 增量设计）**（仅能访问绑定资源端点，越圈 403 insufficient_scope）。key 直连构建 `ExternalTokenContext`（SubjectType=ExternalApp、ExternalId=0、`IsKeyDirect=true`；`Scopes/DefaultScopes` 字段已删）。规则：
  - **外部应用会话面**（建会话/会话列表/对话）不再区分历史 `is_auth`：key 直连以「直连会话身份」放行，匿名用户 token 以外部身份放行；应用 token 无用户身份仍 403。**内部应用**仅访问用户 token 可进入（且绑定应用=路由应用、访问点已开启）；访问点公开配置不受此门禁。
  - **免授权应用的 key 直连会话**：应用接入 key 以「直连会话身份」`external_user`（唯一键 `access_app_id + __key_direct__`）承载会话归属（`EnsurePrincipalUserAsync`），中间件解析后把 external_user.id 写入上下文与 NameIdentifier，`EnsureExternalUser` 相应放宽为「须携带已解析外部用户 id」（应用 token ExternalId=0 仍拒绝）；资源 key 直连身份按行 id 派生（`__key_direct_{行id}__`、`access_app_id=null`），且被包围圈拦截到不了会话面。
  - **团队接入 key 已下线（2026-09-27）**：`moai-`（非 `moai-ac-`/`moai-tr-`）凭证按外部 JWT 解析失败一律 401（[@EA-S19](./bdd.md#ea-s19)、[@TR-S29](./bdd.md#tr-s29)）。
  - **坑**：`IUserContextProvider` 按请求懒加载缓存用户上下文——直连身份落库若走请求级 `DatabaseContext`，审计拦截会在 NameIdentifier 写入前触发缓存并污染会话 `create_user_id`；`EnsurePrincipalUserAsync` 须用**独立 DI 子作用域**落库。行为见 [@EA-S15](./bdd.md#ea-s15)~[@EA-S17](./bdd.md#ea-s17)、[@EA-S19](./bdd.md#ea-s19)、[@TR-S16](./bdd.md#tr-s16)~[@TR-S31](./bdd.md#tr-s31)。

## 7. 已知问题 / 下阶段

- **外部应用访问链路已交付**：应用接入 key、外部 token、`/api/teamres` 会话/对话端点均已实现；`is_auth` 已退役（外部应用匿名开放），内部应用访问点身份穿透见 D57。
- 新建弹窗取消或创建失败时，已直传的头像对象会成为**孤儿文件**（无引用、无清理）。
- **库列注释与代码语义不一致**：`app.app_type` 的库注释仍是旧的「普通应用=0,流程编排=1」，而代码/文档已按 `AppType`（Agent=0 / 流程=1）执行。由于 `AppEntity` / `AppConfiguration` 由脚手架**按库注释逆向生成**，只改 C# 注释会在下次重跑时被覆盖——要彻底一致需先改库列注释（`comment on column app.app_type is ...`）再重跑脚手架。
- 应用删除、启用/禁用、分类绑定、列表分页与关键字筛选未实现；当前列表为团队维度全量。
- **「使用」应用尚无动作**：Member 在应用分区只能看到只读卡片——打开应用/对话依赖 Agent 运行时（会话），属下阶段；当前不放置无效的「打开」按钮。
- 应用列表未展示创建人（未接入 `IUserInfoFillService`）。
- **Agent 应用配置已可读写，但尚未运行**：`app_agent_config` 的 `model_id`/`prompt`/`wiki_ids`/`plugins` 已有读写接口与管理页；`execution_settings` 的 `sandbox` 子对象可经配置页读写（启用沙箱时受系统上限强校验，见 D41），其余键（temperature/topP/maxTokens 等）新建配置行时落 `{}`、默认值由运行时决定，会话（`app_agent_session`/`app_agent_message`）与对话运行未实现。**未选模型是合法状态**（空 Guid），「不指定模型时用什么」留待会话运行阶段定义。
- **绑定无反向查询**：`wiki_ids`/`plugins` 为 JSON 文本，删除插件/知识库时不会级联清理引用（D10 的代价）；已绑定的资源被删除后，管理页会显示一个无法解析为选项的 id（表现为裸 id 标签）。**模型同理**：模型被停用/取消授权后，已保存的 `model_id` 不会自动清空，管理页会显示空标签（选项已不在列表里）。
- 流程应用的应用级配置（`app_workflow_design` 等）未实现；管理页对流程应用只开放基础信息。
- 消息表未落 `status`（生成中/完成/失败）与逐条 token；会话表已按会话维度累计 token。
- `app` 表未建 partial 唯一索引，并发创建同名应用存在极小概率穿透（Handler 先查后写）。
- **访问点组件浏览器走查已完成**（2026-09-21）：宿主页引入嵌入代码后悬浮按钮渲染、点击开面板、匿名换 token、建会话、AG-UI 流式回复全链路通过。嵌入代码 `src` 指向站点自身源（开发期由 Vite 中间件挂 `/embed/moai-widget.js` 并代理 `/api`；产物仍由 `npm run build:embed` 输出后端 wwwroot，分离部署用 `data-server` 覆盖）；widget 初始化失败/访问点未启用改为 console 告警不再静默，`crypto.randomUUID` 在非安全上下文降级。
- **悬浮组件跨源宿主页兼容**（2026-09-21 补）：`file://`/沙箱等 `Origin: null` 宿主页的预检由后端 CORS `AllowAnyOrigin` 统一回答，开发期必须保持 Vite `server.cors: false`（内置 cors 只放行 localhost 系 origin，会抢答预检且不带 ACAO，报「No ACAO」的伪跨域错误）；代理对后端不可达回 502 `backend_unreachable` 并带 ACAO，避免误报成跨域；后端对 PNA（Private Network Access，公网页面→本机服务）预检回 `Access-Control-Allow-Private-Network: true`（Program.cs，置于 UseCors 之前）；widget 全部 `crypto.randomUUID` 调用走降级（`about:blank`/http 局域网 IP 宿主页为非安全上下文，直接调用必 TypeError）。
- **组件接入模型（2026-10-10，2026-11-13 收敛）**：①`tokenProvider` token 拦截器：业务后端签发 token 后经 `window.MoaiWidget.mount({ appId, server, tokenProvider })` 注入（外部应用可匿名换 token；内部应用必须由业务后端持系统级凭据调 `POST /api/subsys/system/app-tokens` 颁发访问用户 token），key 不落宿主页；`data-key` 快速验证路径随 `is_auth` 退役删除；②`onRequest` 请求中间件：组件发出的全部 API 请求（access-point/换 token/建会话/对话）先经其改写 url/headers/body，可整体代理到业务后端（跨源由后端 `AllowAnyOrigin` 兜底）。access token 临近过期（60s 内）自动续期：tokenProvider 模式重新调用提供方，内置模式以 refresh_token 调 `/api/teamres/token/refresh`；刷新失败保留旧 token 让请求自行失败。内部应用（`authMode=token`）未配置 tokenProvider 时直接提示，不发起匿名换 token。全局 API 形状 `window.MoaiWidget = { mount, MoaiWidget }`；无 `data-app-id` 的 script 引入静默跳过自动引导。行为见 [@EA-S20](./bdd.md#ea-s20)。
- **外部对话端点的会话范围守卫在中间件**：`ExternalAuthenticationMiddleware` 对 `/api/teamres/agent/{appId}/chat` 校验 `appId ∈ token 授权范围` + 应用可用（已发布、未禁用）；对话中未配模型时派发器以 SSE 文本返回装配错误（HTTP 200），不计费。真实模型对话的端到端 E2E（需自建桩模型与渠道配置）随访问点 4c 交付。
- **外部 access token 无即时吊销**：吊销接入/换绑应用依赖 refresh（≤7d）或 access 自然过期（2h）；期间已签发 access token 仍有效（无状态 JWT 取舍）。
- **监控无按日趋势**：用量数据来自聚合表 `ai_model_token_audit`，无时间分桶，无法画日趋势；趋势需逐次用量日志或按日聚合表，留后续迭代。
- **监控最多滞后约 1 分钟**：应用对话只累加 Redis 计数器，由 Hangfire 每分钟 flush 到 `ai_model_token_audit`。
- **日志为压缩后视图**：`app_agent_message` 只保留压缩后视图，被压缩掉的历史原文不可回溯；调试会话不落库，故不出现在日志中。
- **日志仅 Admin+**：Member 查看返回 403、非成员 404；`AuditsInfo.CreateUserId` 为 `int`，外部用户 `long` id 仅作 `ownerId` 原样返回（非内部人名）。
- **调试会话残留热态**：调试会话在 Redis 的消息/快照沿用 24h TTL，注册表 2h 过期后不可再解析，键随 TTL 自然清理；不做服务端即时销毁。
- **调试会话归属仅按 UserId 校验**：注册表未存 `UserType`，与正式会话的归属校验等价；如后续需唯一用户类型可扩展。
- **开场白仅内部 Web 聊天页与调试面板消费**：外部悬浮组件（widget）与飞书入口尚未读取 `openingStatement`，如需一致体验需在各入口分别接入；开场白不进模型上下文，改配即时生效（下一个新会话即可见）。
- **客户端工具多轮会话的历史回放保真度**（2026-12-02）：连续多轮客户端工具场景下，先前轮次的工具结果经会话历史回放到后续模型请求时内容为空串（本轮增量结果不受影响）——MAF AGUI 包会话序列化缺口，MoAI 侧无代码参与；单轮闭环与「本轮调用→本轮续轮」完全正常。诊断项见 `local-dev/agui-client-tool-e2e.mjs` INFO 行，协议注记见 [../protocol/agui.md](../protocol/agui.md) §8。

## 增量设计（2026-09-23：应用绑定分类 + 市场搜索/分类过滤）

- **应用分类**：启用 `app.classify_id`（存量列）。`CreateAppCommand/UpdateAppCommand` 增加 `ClassifyId`（≥0，>0 校验 type=app 分类存在否则 404，`MoAI.App.Core` 新增 Classify.Shared 引用）；`AppItem` 与详情响应携带 `classifyId`（团队列表/外部列表/公开列表/详情四处映射）。
- **市场搜索**：`QueryPublicAppsCommand` 增加 `Keywords`（名称/描述包含）与 `ClassifyId` 查询参数，`GET /api/app/public/list` FromQuery 绑定。
- **外部渠道入口**：`AppItem` 新增 `ExternalChannels`（`AppExternalChannelItem`：`AppExternalChannelType` 枚举 feishu/dingtalk + chatUrl）；`AppExternalChannelHelper`（App.Core）从各平台绑定关系反查启用连接（ChannelId 原始串在内存解析 Guid 比对，禁用连接不回显），团队列表与公开列表映射带出、未接入为空列表（详情/外部列表不带）。飞书 chatUrl 为 `{连接域名 open.→applink.}/client/bot/open?appId={飞书AppID}`；钉钉 chatUrl 为 `dingtalk://dingtalkclient/action/jumprobot?dingtalkid={chatbotUserId}`（钉钉侧首条机器人消息回填后才下发，见 [../dingtalk/sdd.md](../dingtalk/sdd.md)）。见 [@AP-S94](./bdd.md#ap-s94)。
- **团队名称与使用次数**（2026-10-26，2026-10-27 口径改计数器累计）：`AppItem` 新增 `TeamName` 与 `UseCount`（累计使用次数，来源 `app.use_count` 计数列，删除会话不回退，见下方计数器增量设计）；`AppListItemHelper.FillTeamAndUsageAsync`（App.Core/Services）批量两查填充（teams 按 teamIds 取名、apps 按 appIds 取 use_count，替代原会话表实时分组计数），团队列表/外部列表/公开列表三个 Handler 统一在映射后调用，详情响应不带。前端 `AppPlaza` 卡片底部两端对齐：左侧 `TeamOutlined` + 团队名称（图标 `colorPrimary` 蓝，不带「团队」前缀，超长省略），右侧 `FireFilled` + N 次使用（图标 `brandColors.warning` 橙；i18n `appPlaza.useCount`，原 `appPlaza.teamId`/`appPlaza.team` 键已删）。应用广场列表填充后按 `UseCount` 降序、同次数按发布时间倒序排列（团队/外部列表仍按创建时间倒序）。见 [@AP-S95](./bdd.md#ap-s95)。
- **前端**：`TeamApps` 新建弹窗与 `AppInfoSection` 编辑表单加分类下拉（ClassifyType.App + classifyLabel 带 emoji）；`AppPlaza` 首页应用市场加搜索框与分类 CheckableTag chip（emoji）。
- **验证**：`local-dev/feature-batch-e2e.mjs` AP-CLS-01~17（含上架审批→发布→市场过滤全链路）。

## 增量设计（2026-09-27：应用 ACP，agent-to-agent 协议接入）

- **目标**：内部应用（Agent 应用与流程应用）通过 ACP 协议（Agent Client Protocol v1，JSON-RPC 2.0：initialize → session/new → session/prompt）向外部 agent 提供 agent-to-agent 访问能力（当时权限收敛进应用接入 scopes `app_acp`=512——该 scope 体系已于 2026-11-04 退役，现由 moai-ac- 全量 + 应用资源 key moai-tr- 包围圈授权，见文末 2026-11-04 增量设计）。
- **端点**：`POST /api/teamres/app/{appId}/acp`（`MoAI.AI.Core/Acp/`，minimal API——不进 NSwag 文档，无需 syncapi）。官方 ACP v1 仅定义 stdio 传输，服务端场景映射为 HTTP：`session/prompt` 以 `text/event-stream` 流式下发 `session/update` 通知（文本→agent_message_chunk、推理→agent_thought_chunk、工具→tool_call/tool_call_update、流程节点→tool_call 序列）并以最终 response（stopReason：end_turn/cancelled）收口，其余方法 application/json。
- **执行管线同源**：AppAcpServer 复用 `AppAgentFactory` 装配（Agent 与 Workflow 应用通吃）+ `AppChatHotStore` 热态快照 + `AppChatFlushService` 落库压缩——ACP 会话即应用会话（`app_agent_session`，UserType=External，归属外部用户 id），与 AG-UI 对话面、飞书渠道同一套会话存储，各渠道互不可见对方会话（按归属隔离）。
- **取消**：`AppAcpRunRegistry`（单例）按会话 id 登记进行中一轮的 CTS，`session/cancel`（通知）跨请求取消；同一会话同时仅允许一轮（ACP 回合制）。
- **门禁**：`ExternalAuthenticationMiddleware` ACP 专属分支（先于通用 appId 门禁短路——不要求 `IsExternal`）：key 直连先 `EnsurePrincipalUserAsync` 解析直连会话身份（与对话面同口径）→ 外部用户语义（`ExternalId>0`，应用 token 403）+ `app_acp` 范围 + appId 归属团队（404 不泄露）+ 已发布未禁用；GET 405。
- **scope**：`AppAcp=512`（代码 `app_acp`），进 `ExternalDimensions`（token/直连均可携带）与 `AccessAppAllowed`；`AccessAppDefault` 随之 486→1014（「不传=存量全量」），DB 列 DEFAULT 同步（asserts/app_acp.sql，存量 `|=512` 已对开发库执行）。
- **前端**：应用工作台「ACP」菜单（Agent 应用左侧菜单、流程应用「配置」二级组，管理可见）——AppAcpSection 展示端点地址（serverinfo serviceUrl 拼接，回退 origin）+ JSON-RPC 方法 Tag + 鉴权提示；TeamAccessApps 范围编辑器加「应用 ACP」开关；i18n `gateway.scope.app_acp` 与 `appWorkspace.acp*`（zh/en）。
- **验证**：`local-dev/app-acp-e2e.mjs`（@ACP-S1~S9）21/21 零 SKIP（本地桩模型 + 确定性流程编排）。

## 增量设计（2026-10-06：应用安全配置，内容脱敏）

- **数据**：新表 `app_security_config`（1:1 app，Agent/流程通用；`enabled` + 三范围开关 `mask_tool_result/mask_tool_args/mask_model_output` + `rules` JSON + `model_output_rules` JSON（2026-10-08 增列，模型回复专属规则），asserts/app_security.sql）；聚合 `AppSecurityPolicy`（Database.Shared/Aggregates）负责两组规则编译（内置 phone/idCard/email/bankCard + custom 正则，500ms 匹配超时）与文本/JSON 节点级脱敏（字符串与数字字面量均处理，命中数字降级为字符串节点）。**两套规则相互独立**：`rules`（内容规则，作用于工具结果/工具参数范围，受 `enabled` 门控）；`model_output_rules`（模型规则，仅作用于模型回复，不依赖 `enabled`）。
- **API**：`GET/PUT /api/app/{id}/security`（保存 Admin+；规则校验在 Command Validate 与 Handler 双重执行——Controller 手动重建 Command 会绕过 MVC 自动校验）。
- **运行时挂点**（Microsoft Agent Framework 官方 `AIAgentBuilder.Use` 装饰器，见 docs/ai 的对话管线）：
  1. 函数调用中间件：工具结果在 `FunctionResultContent` 生成源头脱敏（模型可见、AG-UI 流式事件、会话历史同源生效）；MEAI 将工具返回值编组为 `JsonElement`，中间件按 string/JsonElement 归一取文本。
  2. Run 级中间件：流式产出**新 update 实例**脱敏工具参数与模型正文（禁止就地改 `FunctionCallContent.Arguments`——会污染 FunctionInvokingChatClient 尚未执行的原始参数）；非流式按官方 PIIMiddleware 模式就地改写响应消息。
  3. `PostgresChatHistoryProvider` 落库前脱敏 ToolCalls JSON 与 assistant 正文/思维链（工具消息 `Content` 为 TextContent 聚合、本就不含函数结果）。
  4. 读侧兜底：会话消息/日志消息/流程运行历史查询按当前规则脱敏，覆盖启用策略前的存量数据。
- **流程应用**：引擎新增 `INodeDataSanitizer` 扩展点（零依赖纯接口），`WorkflowScheduler` 在节点完成/失败后、检查点与事件前调用；实现 `WorkflowNodeSecuritySanitizer`（Workflow.Core，按 `WorkflowExecutionContext.AppId` 取策略，作用域内记忆化）。节点输入=工具参数范围、输出/错误消息=工具结果范围（aiChat/agentApp 输出叠加模型回复范围）；最终回复在 `WorkflowAppChatInvoker` 按模型回复范围脱敏。
- **前端**：AppWorkspace「安全」分区（Agent 侧栏 + 流程应用配置二级组，canManage 门控）、`AppSecuritySection`（四个选项独立成组且常显：内容脱敏与模型回复卡片各自**内嵌**脱敏规则编辑器（名称+类型+自定义正则+替换文本），开关关闭仅隐藏编辑器、不清空已配规则；工具调用结果/参数沿用内容规则；两组规则随保存原样提交），api 封装 `getAppSecurity/saveAppSecurity`、i18n `appSecurity.*`（zh/en）。

## 增量设计（2026-10-13：安全策略升级，redact/mask/hash/block/flag）

- **规则 schema v2**：`{name, type, pattern, replacement, strategy, keepLast}`——strategy ∈ redact/mask/hash/block/flag，缺省 redact（存量 JSON 兼容）；replacement 仅 redact 生效；keepLast（0~18，默认 4）仅 mask 且 custom/银行卡可配（内置手机 3+4/证件 6+4/邮箱保域名有固定遮蔽样式）。聚合 `AppSecurityPolicy` 按策略分发执行（MatchEvaluator），命中按（作用域, 规则, 策略, 动作）聚合进 `AppSecurityHitCollector`。
- **作用域扩展**：内容规则作用域从「工具结果/工具参数」扩展到「用户输入」（`mask_input` 列，受总开关门控）；用户消息在进入模型与落库前处理（模型只见脱敏形态）；读侧兜底同步覆盖 role=user 存量消息。
- **block 强制语义**（模型回复作用域不支持——流式不可撤回，保存双侧校验拒绝）：①函数调用中间件执行**前**预检工具参数，命中则不执行工具、向模型返回拒绝应答（模型可自行调整）；②Run 级中间件输入检查点——流式 yield 拦截提示（原文不落库）、非流式抛 400；③工具结果 block 命中整段替换为 `[BLOCKED]`；非强制上下文（读侧兜底/落库）block 降级为占位替换。
- **flag 观测模式**：内容原样放行仅记审计，供新规则灰度（先 flag 观察误报再切 redact/block）。
- **hash 策略**：SHA256(pepper+原值) hex 截断 16 位，同值同哈希保留跨记录可关联性；pepper 由 `SecurityHashPepperHelper` 从系统 AES 密钥+数据库连接串域分离派生（部署内重启/多实例稳定，换部署换盐），未派生时降级 redact 不裸露原文。
- **安全事件审计**：新表 `app_security_event`（追加写；team/app/session/user 归属 + scope/ruleName/ruleType/strategy/action/hitCount；`asserts/app_security.sql` 增量段，**EnsureCreated 对已存在库不建新表，必须手动执行增量 SQL**）；写入走有界通道（1 万，满丢最旧）+ `AppSecurityAuditStoreService` 后台攒批（50 条/批）落库，失败仅告警不反压对话；会话/用户归属由 dispatcher 装配时写入 StateBag、经 AsyncLocal 从 Run 级中间件传到函数级中间件。查询端点 `GET /api/app/{id}/security/events`（Admin+，分页 + scope + keyword 过滤，前端「日志→安全事件」Tab DataTable 展示）。keyword 匹配 rule_name 与 rule_type（LOWER Contains 大小写不敏感），并对内置规则提供中文类型别名归一（手机号→phone、身份证→idCard、银行卡→bankCard、注入→injection 等，Handler 内静态映射——内置规则 rule_name 为空串，用户搜中文标签须落到类型代码）。
- **坑：MAF 1.20 AGUI 适配器优先从 update 的 RawRepresentation（原始 SDK chunk）读文本**——流式脱敏产出新 update 时必须丢弃 RawRepresentation，否则脱敏后的 Contents 被原始 chunk 绕过（现象：落库已哈希而 SSE 流输出原文）。
- **前端**：AppSecuritySection 五组卡片（内容脱敏/工具结果/工具参数/模型回复/用户输入）+ 规则行策略选择器 + 按策略显隐的条件参数 + 「安全事件」列表（时间/作用域/规则/动作/次数，管理员可见）；api 封装 `getAppSecurityEvents`，i18n `appSecurity.strategy.*/scope.*/action.*/events.*`（zh/en）。

## 增量设计（2026-10-13 二期：模型回复 block 缓冲窗 + injection 启发式）

- **模型回复 block 解禁**：保存校验移除 allowBlock 限制（两组规则同套校验）。聚合新增 `ModelBlockActive`（模型规则含可编译 block）、`IsModelTextBlocked`（仅 block 规则检测）、`EnforceModelText`（非流式：先非 block 策略脱敏再整段检测）、`MaskModelTextExcludeBlock`（流式入缓冲前的 span 级脱敏，跳过 block 防止占位替换抢先）。**block 检测与脱敏分离**是缓冲窗的前提——整段命中要截断而非替换。
- **流式缓冲窗**（`AppSecurityAgentMiddleware.ModelOutputBuffer`）：`ModelBlockActive` 时流式路径切换缓冲模式——TextContent 先 excludeBlock 脱敏后积压，积压超 `HoldBackChars=120` 触发整段 block 检测，未命中释放前段、保留尾部 `TailKeepChars=32` 与后续合并重检（覆盖跨 chunk 边界），命中置 Blocked 丢弃未释放内容并下发 `BlockedModelOutputNotice`，`yield break` 终止消费（finally 仍写审计）；非文本 update 穿插时先清空缓冲再透传；流结束对尾段最终检测。非流式路径对完整回复检测命中整条替换为 `[BLOCKED]`。**已知权衡**：已释放出口的文本收不回（窗口 120 字符内的泄漏窗口换首字延迟）；落库侧 block 规则仍为 span 级占位替换（无泄漏但与前端截断展示略有差异）。
- **坑：MAF ChatClientAgent 会把相邻文本 chunk 合并为单个 update**——真实链路缓冲多为整段一次判定，逐 chunk 分片语义由累积缓冲兜住；单测断言须按合并行为写。
- **injection 内置类型**：提示词注入启发式正则集（指令覆盖 ignore/disregard/忽略之前指令、系统提示窃取 reveal/输出系统提示词——中英双语序、越狱关键词 developer mode/jailbreak/越狱模式/绕过审查），`(?i)` 大小写不敏感，低误报强信号选型；作为规则类型参与任意作用域与策略（建议 input+block 或 toolResult+flag），保存校验、审计 ruleType=injection 全链路兼容。
- **前端**：模型回复组策略选项放开 block、规则类型列表加 injection（i18n type.injection）；命令 schema 未变，Kiota client 无需重新生成。
- **已知边界**：规则为正则文本匹配，语义脱敏（如按人名语义识别）不在范围；脱敏对历史回放给模型的内容不追溯改写（仅新数据在源头脱敏，读侧兜底只作用于展示）。

## 增量设计（2026-10-08：前端展示工具，对话侧边栏渲染文档/代码/图表）

- **契约**：`FrontendToolContract`（AI.Shared）定义 `ui_` 工具前缀、三工具名（ui_show_document/ui_show_code/ui_show_chart）、开关请求头 `X-Moai-Ui-Tools` 与桩结果常量；前端 `chat/uiTools.ts` 同步前缀与参数契约（title/content/language/code/chart）。
- **后端**：`FrontendToolContextProviderContributor`（Order 19，按 `AppAgentBuildContext.EnableUiTools` 开关）→ `FrontendToolContextProvider` 以**顶层直连工具**注册（不经 list_tools/call_tool 渐进披露，AG-UI 事件流原生携带真实工具名）；工具参数全 JsonNode + 默认值（漏传/形态不符不抛异常中断对话），执行体为固定桩结果 `rendered=true`（后端不执行任何业务）。开关经 `AppAgentDispatcher.ResolveUiToolsEnabled` 从 SSE 请求头解析传入工厂；流程内 Agent 节点与嵌入/外部渠道未启用（未携带请求头即不注册）。
- **前端**：`agentChat.createAppChatAgent` 默认携带 `X-Moai-Ui-Tools: 1`（`uiTools:false` 可关）；`onToolCall` 扩展携带 toolCallId（流式占位卡与参数回填按 id upsert 去重，顺带修复非 call_tool 工具开始/结束双卡问题）。`ChatMessageList` 把 ui_ 前缀调用分流到 `UiToolCard` 折叠卡（类型图标+标签+标题+查看），其余工具维持折叠组/审批卡；`ChatSidePanel` 作为 `.moai-chat` 横向 flex 第三列停靠渲染（文档 markdown / 代码等宽+语言标签+复制 / 图表 `VisChart` 组件：`@antv/gpt-vis` 25 类图表工厂按 type 分发（2026-10-13 起，echarts 已移除），G2 autoFit 自适应容器、配置变化整体重渲染，`React.lazy` 独立 chunk 仅在首个图表标签渲染时拉取）。实时流参数结束即自动打开面板并高亮当前卡；历史回放仅点击展开；会话切换/新建/删除清空面板。窄屏（≤900px）面板转右侧浮层。
- **多标签与可调宽（2026-10-08 增强）**：面板状态由单项改为 `{items, activeKey, open}` 集合（AppChat 内聚，切换/新建/删除会话时清空）；头部为标签栏（图标+标题+独立关闭，关闭当前项自动切相邻项，全关即收起），操作区按当前项提供复制/收起；收起仅置 open=false，标签保留供消息卡片重开。左缘 6px 拖拽手柄（Pointer Events + 指针捕获）实时调宽，宽度经 CSS 变量 --mc-panel-w 生效（默认 min(46vw,520px)，下限 360/上限 1000 且主对话区保留 480），松手持久化 localStorage `moai:chat:panel-width`；窄屏（≤900px）浮层模式下宽度固定并隐藏手柄。
- **已知边界**：图表配置为模型产出的 type+data 纯声明式 JSON（禁函数，指引已注明），白名单 25 类（`summary` 为纯文本形态不纳入，文本产出走 ui_show_document）；白名单外 type / 数据形态不符该类型契约 / 历史遗留的旧版 ECharts option（echarts 已移除）一律按内容缺失降级，不挂载图表；同一轮多次调用时面板始终展示最新一项（旧项可从卡片重开）；嵌入 widget 未接入侧边栏（不发请求头，后端不注册，行为不变）。
- **参数形态归一化（2026-10-08 修复，2026-10-13 随 GPT-Vis 迁移演进）**：实测部分模型会把 ui_show_chart 的 chart 配置序列化成 JSON 字符串（工具参数 JsonNode 宽松 schema 下无类型约束所致），前端解析层统一归一——配置为字符串/ markdown 围栏包裹时解析为对象，漏嵌 chart 键而配置铺在顶层时去 title 后整体兜底；归一化结果须过结构校验（type 在 `visChartTypes.ts` 白名单内且数据形态与类型契约一致），否则按内容缺失降级；后端工具描述按类型逐类给出字段契约示例并强化「直接嵌套 JSON 对象」。
- **数据形态契约与字段漂移修复（2026-10-18，线上柱图塌缩事故根因修复）**：gpt-vis 渲染器按类型**硬编码 encode 字段名**（line/area 的 x=`time`，column/bar/pie/waterfall/funnel/boxplot/violin 的 x=`category`，scatter 为 `x`/`y`，y 一律 `value`），字段名不符时**不报错而是全部行塌进一个 x 槽位叠画**（20 根柱叠成 1 根的「一根大柱子」即此，线上实证：description 只给了 time 示例导致两张 column 全废）。三层收敛：①后端 description 改为全类型字段契约矩阵（含选型指导：量级+比率推 dual-axes、增减分解推 waterfall、负值环比用 column），并有单测锁住矩阵不丢失；②前端 `uiTools.ts` 结构校验按类型分形态（dual-axes 查 categories+series、liquid 查 percent、树/图家族查 data 对象、其余查 data 数组——**修复 dual-axes/liquid/mindmap/network-graph 等 8 类正确配置被 data 数组校验误杀**）；③新增 `repairChartDataFields` 字段漂移修复：行级数据缺失契约 x/value 字段但存在常见别名（time/category/date/month/name、count/amount/total 等）时整列自动改名（group 等其余字段保留），正确数据原样通过。见 [@AP-S90](./bdd.md#ap-s90)。
- **主题决策（2026-10-18）**：保持 gpt-vis 默认调色板不改 academy——默认首色即应用品牌靛蓝（#5B6CFF），academy 是 Tableau-10 系（#4e79a7 起）与 UI 品牌色冲突；模型可经 `chart.theme` 自行指定（渲染层原样透传）。专业度提升走 description 选型指导与专家提示词（商业分析报告专家，图表段内嵌字段契约）承担。
- **图表渲染实例生命周期（2026-10-08 修复二，2026-10-13 迁移后形态）**：`VisChart` 组件容器 div 常驻不卸载——渲染失败以覆盖层提示、配置更新后重试自动恢复（历史上 echarts 时代曾因条件卸载容器使实例与容器脱钩导致永久空白）；gpt-vis 工厂的 render 内部自毁重建图表、G2 `autoFit` 自适应容器尺寸，无需手动 resize。
- **图表下载为图片（2026-10-18 增补）**：`chat/visChartExport.ts` 把面板内 G2/G6 画布（`.moai-chat__panel-chart canvas`）平铺到白底画布后 `toBlob` 导出 PNG（画布像素尺寸即 devicePixelRatio 高清分辨率），经 `a[download]` 保存，文件名取内容标题（非法字符净化、空回退「图表」）；入口在面板头部操作区（与复制/收起同区），table 图表为 DOM 渲染无画布、不提供入口；失败以 warning 提示且不影响对话。见 [@AP-S89](./bdd.md#ap-s89)。

## 增量设计（2026-11-03：上下文压缩按模型窗口自适应 + 模型参数展示）

- **压缩管线双模式（决策对齐业界：Codex 90% clamp / Claude Code ~83% 触发压回 ~50% / MAF SummarizingChatReducer target）**：`execution_settings.compactionMode`（`auto` 缺省 / `custom`）——auto 按所选对话模型 `ContextWindow − MaxOutput` 推 input budget，工具折叠 50% → 摘要 80% 触发压回 50% → 紧急截断 95%（比例收口 `MoAI.AI.Shared/AppCompactionPolicy`，运行时与默认值端点同源）；custom 按绝对值。滑动窗口策略退役（`preserveTurns` 读取容忍不生效）；模型窗口缺失回落固定值管线，存量应用（含已发布快照）缺省即迁移 auto。校验：模式枚举 + custom 数值限幅（`CompactionSettingsValidator`，auto 不校验历史绝对值）。详见 [../ai/sdd.md](../ai/sdd.md) D5 与 [@AP-S115](./bdd.md#ap-s115)~[@AP-S120](./bdd.md#ap-s120)。
- **模型参数透出**：`TeamAvailableModelItem` 增加 `contextWindow/maxOutput/supportsToolCall/supportsReasoning`（实体字段本就存在）；配置页对话模型下拉右侧以 Tag 展示所选模型参数（上下文/输出 K·M 缩写 + 视觉/工具/推理，元数据缺失不展示），自动压缩说明按该模型实时换算显示具体 token 阈值。见 [@AP-S121](./bdd.md#ap-s121)。
- i18n：`appManage.compactionMode*/compactionAuto*/modelParam*` 新增，`appManage.modelHint/compactionPreserveTurns` 删除（zh-CN/en-US 同步）。

## 增量设计（2026-10-12：上下文压缩设置化 + 子代理协作 + 长期记忆分区与用户偏好）

- **上下文压缩设置化（2026-11-03 修订：压缩策略改为 auto/custom 双模式，见下方「2026-11-03 增量」）**：`AppConfigSection`「上下文压缩」卡片组改为「压缩策略下拉（自动/自定义参数）+ 摘要开关 + 摘要模型」，自动模式展示按当前所选模型换算的阈值**指标带**（2026-11-06 改版：浅边框面板内「压缩预算/工具折叠/摘要触发/压回/紧急截断」五项标签+数值横排，预算项主色强调、下方次要文本保留前缀缓存提示；替代原整段文字 Alert；无窗口元数据时提示固定值兜底），自定义模式保留三个阈值 InputNumber（工具折叠/摘要触发/紧急截断，**「保留最近对话轮数」随滑动窗口策略退役删除**）。`GET /api/app/agent/compaction-defaults`（登录可用）下发默认模式 auto、四个比例常量与 custom 兜底默认值（16/16000/64000，摘要默认关），输入框预填；保存写入 `compactionMode` 与绝对值并随发布快照生效，运行时按模式装配管线（auto 由模型窗口推导、忽略绝对值），见 [../ai/sdd.md](../ai/sdd.md) D5 与 [@AP-S115](./bdd.md#ap-s115)~[@AP-S120](./bdd.md#ap-s120)。
- **子代理协作**：配置区新增「子代理协作」卡片组（开关 + 单任务超时 30~1800s + 结果回传上限 500~100000 字符）；运行时见 [../ai/sdd.md](../ai/sdd.md)；外部应用固定关闭（保存强校验 + 装配兜底）。
- **长期记忆分区（2026-10-30 随记忆设置统一修订）**：「配置」分区「长期记忆」收缩卡片（`AppMemorySettingsPanel`，2026-10-27 起由工作台独立 `memory` 分区并入，默认收起、展开才加载，仅内部应用且 Admin+ 渲染，旧 `/memory` 深链回落配置分区）：总开关级联（记忆提示词、自动提取、检索条数、单用户上限；记忆类型由 AI 自行判定，后端已移除 `EnableSemantic/EnableEpisodic/EnableProcedural` 类型限制）+ **统一向量化模型只读回显**（模型/维度自 2026-10-30 起统一由系统设置 `MEMORY_*` 决定，应用配置不接收模型字段（保存剥离、memory 节不携带），面板经 `GET /api/app/agent/memory-defaults` 回显平台模型名/维度，平台未开启长期记忆时应用开关禁用）+ 应用记忆统计（`GET .../memory/stats`：总条数/用户数）+ 危险区「清空应用全部记忆」；「管理记忆」按钮已移除（入口仅保留对话页设置面板）；面板无自己的保存/发布按钮，经 `registerSettings` 把 memory 节注册给宿主页，随「保存设置」并入 executionSettings 一次提交（卡片未展开未注册时保持加载时原值）；记忆提示词（`memory.prompt`，≤2000 字）留空用平台默认——`GET /api/app/agent/memory-defaults` 拉取默认值展示为占位符，后端把它追加为记忆工具描述（见 [../memory/sdd.md](../memory/sdd.md) D-M3 与 [@MEM-S22/S23](../memory/bdd.md#mem-s22)）；模型/维度变更锁定的职责上移平台设置层（见 [../memory/sdd.md](../memory/sdd.md) D-M10 与 [@MEM-S18~S21](../memory/bdd.md#mem-s18)）。
- **面板专家/技能卡片化（2026-10-12 三次修订）**：应用设置面板的专家与技能改为**卡片网格**（两列，头像/名称/来源 Tag/描述，选中态高亮+角标）并各配搜索框；默认按**最热门十个**展示（专家按 `useCount` 降序；技能暂无使用计数，按应用默认技能目录顺序即管理员配置优先级），搜索按名称命中优先、同层按热度排序，均截断前十；已选项不在前十时置顶展示（搜索态只显示命中项）。专家为单选（点击已选=取消），技能为多选。
- **用户记忆偏好（2026-10-12 二次修订；2026-11-05 三次修订）**：对话页设置面板「长期记忆」分区仅 **开启/关闭** 两态分段选择（2026-11-05 起「管理记忆」入口移除、深链路由保留直达，见 [../memory/sdd.md](../memory/sdd.md) D-M7；不展示记忆明细，不设「跟随默认」避免用户无法判断应用是否开启记忆；未设置按开启生效）；设置面板宽度可拖拽调整（左缘可见手柄，默认 520，范围 360~760，localStorage 持久化；CSS 原生 resize 手柄在全高面板右下角不可发现，已弃用）。独立「我的记忆」管理页（路由 `team/:teamId/app/:appId/memory/mine`，MyMemoryPage）：分页查看本人记忆 + 删除单条 + 清空本应用（均 Popconfirm，不可编辑），工作台「长期记忆」分区与对话面板入口均已移除，经地址直达。**跨应用记忆功能整体移除**（各应用向量模型与维度不同无法统一检索），记忆仅应用内使用。`userconfig` 契约 `memoryMode/memoryEnabled`（见 [@MEM-S9](./bdd.md#mem-s9) 与 [../memory/bdd.md](../memory/bdd.md)）。
- 前端 i18n：`appManage.compaction*/subAgent*`、`appMemory.*`、`appChat.memory*`、`appManage.groupMemory/groupMemoryDesc`（zh-CN/en-US 同步；`appWorkspace.menuMemory`、`appMemory.title` 已随分区并入删除，`settings.compaction*` 已于 2026-10-28 随系统级默认参数下线删除）。

## 增量设计（2026-10-12：监控页使用活动统计 + 记忆条数）

- `GET /api/app/{id}/usage` 响应扩展 `stats` 块：会话总数、使用用户数（会话归属用户按 id+userType 去重）、消息总数（会话落库消息压缩后视图）、最近使用时间（会话最后消息时间）。
- 监控分区新增第二组指标卡：使用用户数 / 会话总数 / 消息总数 / 记忆条数（记忆来自 `GET .../memory/stats`，前端并行拉取、失败不影响用量展示）；最近使用时间以次要文字展示。
- 权限口径不变（团队 Admin+）。证据：ui/src/pages/teams/apps/__tests__/AppMonitorSection.test.tsx（3/3）。

## 增量设计（2026-10-27：应用使用次数计数器，删除会话不回退）

- **动机**：列表使用次数原为 `app_agent_session` 实时 COUNT，用户删除会话（软删除，全局过滤器剔除）后读数缩水，且与用量页 token 审计（历史累计）口径矛盾；使用次数应为不可抹除的历史累计。不引入 `IgnoreQueryFilters`（违反软删除铁律），复用既有 Hangfire 通用计数器框架（同 [../../aiplugin/](../../aiplugin/) 插件计数与模型 token 审计链路）。
- **数据**：`app.use_count int not null default 0`（实体 + Postgres 配置；存量库用幂等 DDL `ADD COLUMN IF NOT EXISTS` 补列，同 oauth_connection.agent_id 先例）。
- **写入链路**：7 个会话创建入口（`CreateAppSessionCommandHandler`、`CreateExternalAgentSessionCommandHandler`、飞书/钉钉/企微 `App*MessageHandler`、`AppAcpServer`、`AppA2aServer`）在会话落库成功后调 `IAppUsageCounter.IncrementAsync(appId)`（接口在 App.Shared，AI.Core 新增 App.Shared 引用）→ `IncrementCounterActivatorCommand` 对 Redis `counter:app-usage`（key=appId "N" 格式）HINCRBY → `AppUsageCounterActivatorJob`（App.Core/Services，DI 注册 `ICounterActivatorJob`）每分钟被 `CounterActivatorJobHandler` 拉快照，事务内按 appId `ExecuteUpdateAsync` 累加（带 `IsDeleted == 0` 防御过滤，对齐插件 ActivatorJob 写法），成功后框架回扣快照（非清零，读扣间隙增量不丢，写库失败下轮重试，至少一次）。
- **口径对照**：`app.use_count`=累计使用次数（删除会话不回退，列表「N 次使用」与使用分析 `stats.useCount`）；`app_agent_session` 存活行数=当前会话数（使用分析 `stats.sessionCount`，随删除缩水）；`ai_model_token_audit`（use_type=app）=历史 token/模型调用（与删除无关，调试会话两套均不计）。
- **验证**：`local-dev/app-usecount-e2e.mjs`（@AP-S100~S103）13/13；见 [@AP-S100](./bdd.md#ap-s100)。

## 增量设计（2026-10-27：会话上下文用量环形指示）

- **动机**：对话输入卡底部直观看「当前模型最大上下文 vs 已用 token」比例。SSE 流不下发 usage（契约改动大），走轻量 REST 查询——用量数据源已就绪（`UsageCapturingChatClient` → Redis 热态 `appagent:usage:{sessionId}`，流结束 flush 落库 `app_agent_session`），模型上限取生效配置模型的 `AiModel.ContextWindow`。
- **后端**：`GET /api/app/session/{sessionId}/context-usage`（AppSessionController，仅会话归属用户，非归属 404 不泄露存在性）；生效模型与正式对话同源——`AppAgentConfigSnapshot.ResolveEffectiveConfig`（已发布取快照、否则草稿；流程应用无 Agent 配置行 → 上限 0）；token 用量热态优先（流式期间落库值滞后一轮）、热态过期/为零回退落库。AI.Shared 新增只读门面 `IAgentChatUsageReader`（App.Core 不引用 AI.Core：接口放 Shared，AiCoreModule 以工厂注册与 `AppChatHotStore` 同单例）。
- **前端**：`AppChat` composer 底部操作区发送按钮左侧渲染 14px SVG 环（stroke-dasharray 比例弧；`--mc-success` 常态 / ≥70% `--mc-warning` / ≥90% `--mc-danger` 连文字变色）+ `formatTokenCount` 紧凑统计（8.4k / 128k；上限未知只显示 token 数不画弧）；Tooltip 明细（模型名/已用/上限/输入输出）。用量按会话分桶 `contextUsageBySession`，会话切换与每轮对话结束（finally）刷新；删除会话/切换应用清理。
- **口径（同日三轮修正）**：环形/`contextTokens` 为**当前上下文占用=最近一轮模型调用的输入 token**（`prompt_tokens` 即完整请求上下文；上下文压缩后随下一轮回落），而非累计值——累计口径在压缩后不回落、会虚高。热态 `AppAgentUsageAggregate.LastPromptTokens`（替换语义）+ `app_agent_session.context_tokens`。缓存命中行始终显示（未上报为 0）。
- **坑**：GET 端点 Command 在 Controller 手动构造（非模型绑定参数），`AddFluentValidationAutoValidation` 不触发——空 guid 行为与 `GET .../messages` 一致由 Handler 归一 404。
- **缓存命中（同日二轮）**：MEAI 10.9 `UsageDetails.CachedInputTokenCount`（OpenAI 兼容 `prompt_tokens_details.cached_tokens`）经 `UsageCapturingChatClient` 双路径捕获；数据落三处——热态聚合/`app_agent_session.cached_tokens`（环形 Tooltip）/`ai_model_token_audit.cached_tokens`（使用分析汇总与按模型聚合）。计数器 `IAiModelUsageCounter.IncrementAsync` 加可选 `cachedTokens`（网关直连暂传 0）；`AiModelUsageMetric` 增 `Cached`。存量库增列 `asserts/app_cache_tokens.sql`。

## 增量设计（2026-10-30：Agent 应用绑定为工具，Agent 复用团队其它 Agent）

- **动机**：Agent 已能把流程应用绑定为工具（@AP-S61~63），补齐另一半——绑定**其它 Agent 应用**作为 `agent__*` 工具，多绑定组合扩展能力（用户需求）。
- **数据**：`app_agent_config.agent_apps`（JSON Guid 数组文本，`asserts/app_agent_config_agent_apps.sql`，语义同 workflow_apps）；`AppAgentConfigSnapshot` 同步加 `agentApps`（发布快照整行携带，D42 契约扩展）。
- **契约**：`SaveAppAgentConfigCommand`/`QueryAppAgentConfigCommandResponse` 增 `agentApps`（null=保持原绑定）；保存校验：本团队、内部、未禁用、Agent 类型、已发布、**不含自身**；环防护见下。前端「能力扩展」卡与「流程应用」并列新增「Agent 应用」多选（排除自身，i18n `appManage.sectionAgentApps/agentApps*` 四件）；同日二轮：两个应用多选的选项与已选标签统一升级为**头像 + 名称**渲染（`renderAppOption`：`resolveStorageUrl` 解析 avatarPath、无头像首字母回退、`title` 字符串供 optionFilterProp 搜索），与团队应用列表头像口径一致；同日三轮：**插件多选同渲染**（能力扩展「插件」与「安全审批」白名单共用 `renderPluginOption`，后端 `TeamPluginItem` 增 `avatarPath` 随团队插件列表下发，见 [../teamplugin/bdd.md](../teamplugin/bdd.md) @TP-S10）；同日四轮：**技能多选同渲染**（`renderSkillOption`，后端 `SkillOptionItem` 增 `avatarPath` 随 `/api/skill/options` 下发，见 [../skill/bdd.md](../skill/bdd.md) @SKL-S1）。
- **执行形态（无头单轮）**：`AgentAppToolProvider`（AI.Core，Order 12，Kind=`agentapp`）注册 `agent__<应用名>`（同名短 id 后缀去重）；调用参数 `query`（复用流程工具的提取规则）+ 可选 `history`（`[{role,content}]`，非 assistant 按 user，截最近 10 条）→ 校验目标应用并按 `ResolveEffectiveConfig(preferPublished:true)` 解析 → `IWorkflowNodeAiInvoker.AgentAppAsync`（携带目标自身工具链、`InlineChatHistoryProvider(history)`，**从 IServiceProvider 惰性解析防 DI 构造环**，同 WorkflowAppToolProvider 备注）→ 回复文本作为工具结果；异常转工具错误文本不中断对话。装配点三处补 `AgentAppIds`：`AppAgentFactory`（子代理与外部克隆继承）、`SubAgentInvoker`、`WorkflowNodeAiInvoker.AgentAppAsync`（流程 agentApp 节点调用的 Agent 也可再调 Agent 工具）。
- **环防护三层**：①保存期（App.Core → `AppBindingCycleGuard.EnsureNoCycleFromAgentAsync`）**仅沿 Agent→Agent（agent_apps）边**做闭包：互绑（A↔B）与传递环（A→B→C→A 绑 C→A）400 拒绝；**刻意不拦截「Agent 绑定含自身节点的流程」**——该类环维持既有语义由流程侧守卫负责（@WF-S26：流程保存/发布/调试锁定 + 运行期根流程 BFS），Agent 侧保存放行（早期实现曾误拒，会破坏 WF-26h 场景）。②守卫下沉：`AgentWorkflowCycleGuard`（Workflow.Core）泛化为 App.Shared 的 `AppBindingCycleGuard`（BFS 三类边：agent_apps / workflow_apps / agentApp 节点，流程定义 JsonDocument 直读不依赖引擎），Workflow.Core 侧保留强类型 `CollectAgentAppIds` 薄入口，五处调用点语义不变。③运行期：AI.Core 新增 `AppToolCallChain`（AsyncLocal 祖先链）——Agent 工具调用前目标已在链上即拒绝（兜住保存竞态/快照回退），`WorkflowAgentAppClient` 调 AgentAppAsync 时同样入链（纵深防御）。
- **验证**：`local-dev/agent-app-tool-e2e.mjs`（@AP-S109~S111）21/21（校验/回显/null 不清空/互绑与传递环 400/无头单轮全链路/发布快照/ history 透传/解绑下线）；前端 AppConfigSection.test.tsx 23/23；subagent-e2e 回归 10/10。
- **坑**：AppController 的 Save 端点手工逐字段重建命令（非直接透传），新增请求字段必须同步补映射，否则静默丢失（本次 agentApps 初版即漏，表现为保存 200 但绑定不落库）。

## 增量设计（2026-11-04：应用收藏 + 广场收藏置顶）

- **动机**：应用广场热度排序已就绪（`use_count` 降序，[@AP-S95](./bdd.md#ap-s95)）且可视范围过滤已落地（[@AP-S131](./bdd.md#ap-s131)，语义见 [@PB-S20](../publication/bdd.md#pb-s20)），补用户级收藏：收藏的应用置顶，组内仍按热度排。
- **数据**：新表 `app_favorite`（`id uuid / app_id uuid / user_id bigint` + 审计四件 + `is_deleted bigint`），唯一部分索引 `(app_id, user_id) WHERE is_deleted=0`（软删感知：取消后重新收藏=插新行，不复活旧行）；[asserts/app_favorite.sql](../../asserts/app_favorite.sql)，存量库由 `DatabasPostgresModule` 内联幂等 DDL 自动补齐。
- **契约**：`POST /api/app/{id}/favorite`（`FavoriteAppCommand`）与 `DELETE /api/app/{id}/favorite`（`UnfavoriteAppCommand`），均 Empty。**门禁与广场可见性同口径**：应用须 `!is_external && is_public && 已发布 && 未禁用` 且经 `IPublicAppScopeService.IsAllowedAsync` 在可视范围内，否则 404 不泄露（注意：团队成员不豁免——广场看不到的应用不可收藏）；重复收藏/未收藏取消均幂等返回成功；取消不校验应用状态（下架/停用后遗留收藏仍可清理）。Handler：`FavoriteAppCommandHandler`（查活跃行→缺则插 `Guid.CreateVersion7()` 新行）、`UnfavoriteAppCommandHandler`（`Remove` 经框架拦截器转软删）。
- **列表**：`AppItem` 增 `IsFavorite`（仅公开列表填充，团队/外部列表恒 false）；`QueryPublicAppsCommandHandler` 按 `ContextUserId` 批量查收藏集填充后排序改为 `IsFavorite desc → UseCount desc → (PublishTime ?? CreateTime) desc`（收藏置顶，组内仍热度序）。
- **前端**：`AppPlaza` 卡片右上角收藏星标（`StarFilled` 橙 `brandColors.warning`/`StarOutlined`，Tooltip `appPlaza.favorite/unfavorite`），点击后静默刷新（不触发全屏 Spin，由后端返回置顶后新排序）；`ui/src/api/app.ts` 增 `favoriteApp/unfavoriteApp` 封装与 `isFavorite` 字段；zh-CN/en-US 同步。
- **验证**：`local-dev/publication-e2e.mjs` PB-24a~m（[@AP-S132](./bdd.md#ap-s132)~[@AP-S134](./bdd.md#ap-s134)）95/95 全绿；`AppPlaza.test.tsx` 6/6。

## 增量设计（2026-11-04：接入去范围化 + 统一团队资源 key teamres_key）

- **moai-ac- 去范围化（scope 体系整体退役）**：`TeamApiKeyScopes` 枚举（wiki_read/wiki_write/wiki_mcp/app_chat/kg_read/kg_write/kg_mcp/app_acp/app_a2a 位表）与全部掩码常量删除；`access_app.scopes` 列 DROP（[asserts/team-resource-key.sql](../../asserts/team-resource-key.sql) 与 `DatabasPostgresModule` 幂等 DDL 同步，存量库重启即生效）。`Create/UpdateAccessAppCommand` 不再接收 scopes（请求携带——含非法代码——被忽略返回 200），列表项不回显 scopes；`ExternalTokenCommandHandler/RefreshExternalTokenCommandHandler` 删除 `app_chat` 资格检查；token 不再写 scope claim（`ExternalAuthDefaults.ClaimScope` 与 `ExternalTokenContext.Scopes/DefaultScopes` 删除）。中间件删除资源范围分档（`GetRequiredResourceScope`）与全部 scope `HasFlag` 检查，控制器 `RequireCaller` 删 `requireWrite` 分档参数（签名简化）——moai-ac- 全量访问 `/api/teamres`。
- **新表 `teamres_key`（一资源一把）**：`Id(Guid v7)/TeamId(int)/ResourceType(1=app 2=wiki 3=knowledgeGraph)/ResourceId(varchar(64) 资源实例 id：app 行=应用 Guid、wiki 行=wikiId、kg 行=kgId)/Key(moai-tr-+32 位随机，明文等值命中，唯一部分索引 (key,is_deleted))/KeyPrefix(前 12 位)/Status(enabled=0/disabled=1)+审计五列`。实体 `TeamResourceKeyEntity`、配置 `TeamResourceKeyConfiguration`、枚举 `TeamResourceKeyEnums`（`TeamResourceType`/`TeamResourceKeyStatus`，JsonPropertyName camelCase wire 值）、生成器 `TeamResourceKeyGenerator`（`ExternalAuthDefaults.ResourceKeyPrefix="moai-tr-"`）与 **`TeamResourceKeyEnsurer.EnsureAsync`**（查库无则写、有则复用——key 的唯一生成时机）。重置=同表行重生成 key（行 id 不变——直连身份 `__key_direct_{行id}__` 延续）；停用 401、删除（软删）401，均每请求直查 DB 即时生效。
- **资源功能开关（key 的生成时机与端点总闸，2026-11-04 返工定稿）**：`app.is_acp_enabled/is_a2a_enabled`、`wiki.is_mcp_enabled`、`knowledge_graph.is_mcp_enabled`（默认 false，幂等 DDL 补列）。专属配置接口：`GET/PUT /api/app/{id}/feature`（`UpdateAppFeatureCommand/QueryAppFeatureCommand`，团队 Admin+）、`GET/PUT /api/wiki/{id}/mcp-config`（`UpdateWikiMcpConfigCommand` 等，wiki Admin+）、`GET/PUT /api/knowledge-graph/{id}/mcp-config`（`UpdateKnowledgeGraphMcpConfigCommand` 等，`IKnowledgeGraphAuthorizer` adminOnly+托管图 400）。**PUT 开启即调 `TeamResourceKeyEnsurer` 自动生成/复用该资源的 key**（应用 ACP/A2A 共用其应用的一把），未开启功能不生成（手动 `POST /api/team-resource-key` 400）；关闭开关后端点与其资源 key 一律 403 `feature_disabled`（中间件端点门禁 + `EnsureResourceFeatureAsync`），重新开启复用原 key。
- **包围圈（中间件 `IsResourceKeyAllowedAsync`，前置拦截）**：app key 绑定应用实例（仅该应用的 ACP/A2A 端点，路由 appId 须等于绑定 Guid，打其它应用 403 insufficient_scope）；wiki key 仅 `/api/teamres/wiki/{绑定id}/**`（含 `/mcp`）+ 团队级 `POST /api/teamres/wiki/list`（结果经 `OnlyWikiId` 过滤，`QueryExternalWikisCommandHandler`）；knowledgeGraph key 同构（`OnlyGraphId`）；wiki/kg key 在绑定资源 MCP 关闭时 403 feature_disabled。资源 key 直连身份 `external_user`（`access_app_id=null`）且到不了会话面。MCP 端点接受 moai-ac-（团队隔离照旧 404，未开 MCP 403 feature_disabled）与该资源自己的 moai-tr- key；wiki_mcp/kg_mcp scope 概念删除。
- **管理端 `/api/team-resource-key`**（`TeamResourceKeyController`，团队 Admin+ 经 `ITeamService.GetMyRoleAsync` 门禁，模式同 AccessAppController）：`GET list?teamId=`（key 明文回显）、`POST`（get-or-create：同 (team,type,resource) 原样返回 created=false；校验资源归属团队（404）与**功能已开启**（未开启 400））、`POST {id}/reset`（新 key 一次返回）、`PUT {id}`（启停）、`DELETE {id}`（软删）。三层：`MoAI.App.Shared/Commands/TeamResourceKeyCommands.cs`、`Queries/QueryTeamResourceKeysCommand.cs`、`MoAI.App.Core/Handlers/TeamResourceKeyHandlers.cs`。
- **前端（无手动生成入口）**：`ui/src/api/teamres-key.ts` + `ResourceKeyCard.tsx`（公共组件：复制/掩码展开/重置/启停/删除，props `featureEnabled/canManage/keyInfo/onChanged`——key 由父页功能配置接口取回，**没有生成按钮**）挂载于应用工作台「ACP」「A2A」页（`AppAcpSection/AppA2aSection`，开关+卡片）与 `WikiMcp.tsx`/`KnowledgeGraphMcpPage.tsx`（MCP 开关+卡片）；**`TeamAccessApps.tsx` 只有应用接入列表**；i18n `teamresKey.*`/`appWorkspace.acp*·a2a*`/`wiki.mcp*`/`knowledgegraph.mcp*`（zh-CN/en-US 同步）。
- **行为**：后端 E2E `local-dev/teamres-key-e2e.mjs` 41/41 + 前端卡片 vitest（[@TR-S32](./bdd.md#tr-s32)~[@TR-S35](./bdd.md#tr-s35)）；模块回归 WX 58、KX 105、WM 34、KGM 36、ACP 23、A2A 22、EA 75、TC 39。

## 增量设计（2026-11-04：使用分析改版——消息计数走统计模块 + 聚合缓存 + 趋势端点）

- **动机**：使用分析原实现把全部会话行载入内存算去重用户数、消息总数用 `Contains(sessionIds)` COUNT，会话量增长后每次刷新都重查库；消息计数未走统计模块；顶部提示条与渐变横幅、按模型排行条被用户否定。**决策**：会话规模不可控的统计一律「增量维护 + 缓存读」，不做实时大查询。
- **消息总数接入统计模块**（[@AP-S141](./bdd.md#ap-s141)）：新 name `ResourceUsageNames.AppMessage="app-message-usage"`（SOP 三步，见 [../statistics/sop.md](../statistics/sop.md) §1）；`IAppMessageUsageCounter`（App.Shared，AI.Core 引用）实现委托 `IResourceUsageService.RecordAsync`；写入器累加 `app.message_count`（bigint 新列，asserts/app_message_count.sql）。**推送点 `AppChatFlushService.FlushAsync`**（AI.Core，所有对话链路唯一落库咽喉）：`ExecuteDeleteAsync` 前 Count 现有行数、`SaveChangesAsync` 成功后推 `compacted.Count - existingCount`（压缩折叠历史为负增量，与旧 COUNT 口径一致）；删除会话不回减（与 use_count 同累计口径）；推送失败仅告警。前端 AppChatFlushService 无需感知，UI 刷新即可见（分钟级滞后）。
- **用量聚合两层读取**（[@AP-S142](./bdd.md#ap-s142)）：`QueryAppUsageCommandHandler` 拆「缓存区 + 实时区」。缓存区={Summary, ByModel}（源 `ai_model_token_audit`，本身按模型×用户预聚合，且 byModel 必须依赖其 ModelId 维度），新 `AppUsageAggregateCache` Redis cache-aside 1 分钟 TTL（key `app:usage:agg:{appId:N}`，`RedisValueExtensions` 序列化，故障 try/catch 降级直查）；实时区=会话数 `CountAsync`/最近使用 `MaxAsync`/去重用户 `SELECT DISTINCT(CreateUserId,UserType)`（替代全行载入，规避 PG 42601）+ 使用次数/消息总数随 app 行带出。**会话统计刻意不进缓存**：删除会话须立即生效（AU-05c 断言语义），且已是廉价聚合。
- **趋势端点**（[@AP-S143](./bdd.md#ap-s143)）：`GET /api/app/{id}/usage/trend`（days 1~90 缺省 30，Controller 以 `[FromQuery] QueryAppUsageTrendCommand` 绑定命令本体触发 IModelValidator——**原始类型参数绑定不进 SharpGrip 自动校验**）；Handler 查统一日表 `resource_usage_daily`（name ∈ app-usage/app-message-usage，ResourceId="N" 格式）按日透视双指标、hour 桶并入当天、缺日补 0 升序；门禁与用量一致（401/403/404）；有界查询不加缓存。
- **前端改版**：`AppMonitorSection` 重写——删提示条（lagHint 键删除）与渐变横幅；Tokens 四卡（合计大数+最近使用/输入+缓存命中/输出+调用次数/缓存命中率浅色 conic 环）+ 五张设计系统 `StatCard`；模型用量改芯片卡片（色点+名称+合计 tokens+modelMeta+占比徽标，为多模型应用预留，无表格）；「近 30 天趋势」`@antv/gpt-vis` DualAxes 双轴图（使用次数柱+消息条数线，light 主题）**动态 `await import()` 引入**——其 CJS 构建（type:module）无法被 vitest ESM 静态解析，动态引入同时避免拖累其它测试模块图并拆出首屏 chunk，加载失败降级空态；i18n zh/en 同步（byModelTitle 改「模型用量」、增 trend* 四键）。接口响应 DTO 字段形状不变（`/usage` 无需 syncapi，`/usage/trend` 已 regen）。
- **验证**：app-e2e 241/241（AP-99d 缓存命中 + AP-99e 消息总数经统计落库）、app-usecount-e2e 22/22（AU-07 趋势九断言）、AppMonitorSection/AppLogsSection vitest 15/15。

### 多对话模型支持（2026-11-05）

- **动机**：应用已支持多对话模型（`model_ids` ≤20 + `X-Moai-Model-Id` 切换），但芯片卡只显示有审计记录的模型——配置了未调用的模型不可见、无默认标记；趋势无模型维度。
- **芯片卡并集**（[@AP-S144](./bdd.md#ap-s144)）：`AppUsageModelItem` 增 `IsDefault/IsConfigured`；Handler 读 `AppAgentConfigs` 行并按生效口径解析（已发布取 `AppAgentConfigSnapshot.TryParse(PublishedConfig)` 快照，否则草稿——与 userconfig/对话端一致；`AppAgentConfigJson.ParseGuidList` 解析、空归一 `[ModelId]`）。**合并在 Redis 缓存外做**：缓存只存审计聚合（token 数值 1 分钟滞后），配置并集/标记/排序实时计算——保存配置后芯片卡立即反映；排序 = 默认 → 其它配置（配置顺序）→ 历史使用未配置（tokens 降序）。
- **各模型 token 趋势**（[@AP-S145](./bdd.md#ap-s145)）：响应增 `ModelTokenSeries`。数据源零新增计数器——统一日表 `ai-model-usage` 行的 `resource_id` 存复合 key `v1:{modelId}:{teamId}:{userId}:{useType}:{useResourceId}:{metric}`，以 `resource_id LIKE '%:{appIdN}:total'` 后缀唯一锚定该应用的模型总 token 行（N 格式 Guid 无冒号，后缀段位无歧义），`Database.SqlQuery<FormattableString>` 原生 SQL 按 `usage_date + split_part(resource_id,':',2)` 聚合（返回行数=天数×模型数，规避 hour 粒度行放大）；内存取区间合计 top 8 并零填充完整区间。**趋势响应整体 1 分钟缓存**（新 `AppUsageTrendCache`，key 含 days）。
- **前端**：默认模型芯片加「默认」徽标（colorPrimaryBg/colorPrimary）；零用量配置芯片弱化态（虚线边+弱底色+「暂无调用」）；趋势卡新增「各模型 Token 消耗趋势」gpt-vis `Line` 分组折线（palette 传 chartColors 且序列按芯片顺序重排——折线颜色与芯片色点一一对应）；**坑：两图表并发动态 import 同一被 mock 模块时第二个 import 会绕过 vitest mock 打到真实 CJS 模块（module is not defined）——改模块级单飞 `loadGptVis()` 共享同一 in-flight import**。Kiota 对 `DateOnly` 生成 `{year,month,day}` 对象类型（非字符串），封装层 `toDateText` 归一化兼容两种形态。i18n 增 modelDefaultBadge/modelNoUsage/trendModelTitle/trendModelEmpty（zh/en）。
- **验证**：app-e2e（AP-43f 字段存在 + AP-99f1 默认模型标记 + AP-99f2 趋势序列落库轮询）、app-usecount-e2e 23/23（AU-07j 空序列）、AppMonitorSection vitest 6 用例（默认徽标/零态/多折线对齐）。

## 增量设计（2026-12-02：AG-UI 对话客户端工具，前端注册 tool 接线）

- **动机与定位**：AG-UI 协议的客户端工具（前端在 `RunAgentInput.tools` 声明、模型发起调用后前端执行、结果回传续轮）在 AGUI.Server 包层已就绪但产品从未接线——`runAppChat` 恒传空对象、widget 不消费 `TOOL_CALL_*`。本轮把三类入口（站内 `/api/agent`、外部面 `/api/teamres/agent`、widget）全链路接通；**后端零代码改动**（透传由 MAF AGUI 承载），协议契约真源 [../protocol/agui.md](../protocol/agui.md)（端点鉴权矩阵/请求头/事件目录/工具契约/审批旁路/已知限制一册收拢）。
- **站内机制层**（`ui/src/api/agentChat.ts`）：新增 `AgentClientTool { name, description, parameters?, execute(args) }`（execute 剥离不上传）与 `runAppChat` 第 4 参 `{ clientTools }`（向后兼容）。续轮循环：每轮 `runAgent({ tools })` → 收集命中注册表的 `TOOL_CALL_END` 调用（按 toolCallId 去重）→ 本端执行（抛错序列化 `{error}`、未注册执行器同样回 error，对话不中断）→ `setMessages(仅工具结果消息)` 续轮 → 无待执行调用或达 5 轮上限收尾（`onDone` 仅在全部轮次正常结束时触发一次；run 出错或用户中止均不再续轮且不触发）；新增 `onClientToolResult` 回调。**服务端工具（call_tool/ui_*/subagent_*）不在注册表内不触发续轮**。站内按产品决策只给机制不内置工具（AppChat/AppDebugChat 现有调用零改动）。
- **widget 宿主页工具**（`ui/src/embed/widget.ts`）：`WidgetOptions` 增 `tools: WidgetToolDef[]` 与 `onToolCall({ id, name, args })`；自实现同一续轮循环（**不引 agentChat.ts**——会拽入 zustand store/Env 进 embed 产物）；消息流内联工具状态条（running→done/failed 两态，自绘 DOM+CSS，无 antd）。事件消费面维持原样（`REASONING_*`/正文流），工具仅消费 `TOOL_CALL_END` 定稿驱动状态条。
- **契约要点**（详见协议文档 §4）：续轮 `messages` 只回传工具结果消息（服务端 `AppAgentSessionStore` 权威管理历史，全量回传会重复落历史）；**跨轮正文累计交付**（`onDelta`/气泡缓冲跨轮不清空，续轮事件按新 messageId 入桶——两端消费方均为整体替换语义，清空会丢工具调用前正文）；**可继续门控**：循环以「收到 `RUN_FINISHED` 且有待执行调用」为续跑条件，run 出错或用户中止（abortRun 后无收尾事件）不执行已收集调用、不续轮（站内不触发 `onDone`，widget 保留已生成内容按完成收敛）；客户端工具不经服务端执行器与审批闸门（宿主页自担执行安全）；`@ag-ui/client` 0.0.59 不自动执行客户端工具（全包 0 处 execute），循环为自研。
- **验证**：`local-dev/agui-client-tool-e2e.mjs`（[@AP-S163](./bdd.md#ap-s163)~[@AP-S168](./bdd.md#ap-s168)）23/23 零 SKIP——本地 OpenAI 兼容桩检查请求体 tools 与 role:tool 消息并回显，覆盖站内闭环（含 RUN_FINISHED 收尾门控）/历史不重复/外部面同闭环/ui_ 共存/未注册回归/连续两轮续轮；agentChat.test.ts 12/12、widget.test.ts 20/20（[@EA-S25](./bdd.md#ea-s25)~[@EA-S27](./bdd.md#ea-s27)，含用户中止不执行不续轮与跨轮正文累计用例）。**发现**：多轮客户端工具场景先前轮次工具结果经会话历史回放内容为空串（MAF AGUI 序列化缺口，见已知问题节），单轮闭环不受影响。
