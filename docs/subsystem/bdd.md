# 子系统接入（Subsystem，SUB）行为规格（BDD，Gherkin）

> 关联：[SDD](./sdd.md) ｜ [BDD](./bdd.md) ｜ [TDD](./tdd.md)（场景→验证映射） ｜ [SOP](./sop.md)（对接指引与排障）
> 编号规则与标签语义见 [../DOC-STANDARD.md](../DOC-STANDARD.md) 第 3 节。

```gherkin
Feature: 管理面门禁
  @SUB-S1 @auto:e2e
  Scenario: 非 root 无权管理子系统
    Given 普通用户已登录
    When 请求子系统的列表或创建
    Then 返回没有权限（403）

  @SUB-S2 @manual
  Scenario: 未登录访问管理面
    When 不带 token 请求子系统列表
    Then 返回未认证（401）

Feature: 子系统注册与一次性密钥
  Background:
    Given root 已登录

  @SUB-S3 @auto:e2e
  Scenario: 创建子系统并生成密钥（掩码回显）
    When root 以合法 appid 创建子系统（全员可用）
    Then 创建成功并返回子系统 id 与密钥展示掩码（不回原文）
    And 库内以 AES 可逆密文存储，原文可随时经信封解密查看

  @SUB-S4 @auto:e2e
  Scenario: 非法 appid 被拒
    When root 以非法格式 appid（数字开头等）创建子系统
    Then 返回参数错误（400）

  @SUB-S5 @auto:e2e
  Scenario: 重复 appid 被拒
    Given 已存在 appid 为 report 的子系统
    When root 再以 report 创建子系统
    Then 返回冲突（409）

Feature: 接入 token 换取（机器面）
  @SUB-S6 @auto:e2e
  Scenario: 错误密钥换取 token 被拒
    Given 子系统 report 存在
    When 以错误密钥请求换取 token
    Then 返回未认证（401）

  @SUB-S7 @auto:e2e
  Scenario: 不存在的 appid 换取 token 被拒
    When 以不存在的 appid 请求换取 token
    Then 返回未认证（401）

  @SUB-S8 @auto:e2e
  Scenario: 正确密钥换取 token
    When 以 appid 与正确密钥请求换取 token
    Then 返回接入 token（Bearer）与有效期

Feature: 心跳与在线状态
  @SUB-S9 @auto:e2e
  Scenario: 心跳需要子系统 token
    When 无 token 或伪造 token 请求心跳
    Then 返回未认证（401）

  @SUB-S10 @auto:e2e
  Scenario: 心跳保活在线状态
    Given 接入已换取接入 token
    When 接入携带 token 与实例标识心跳
    Then 心跳成功且 root 列表展示该接入在线（在线实例数 1）

  @SUB-S61 @auto:e2e
  Scenario: 心跳必须携带实例标识
    Given 接入已换取接入 token
    When 心跳请求缺少实例标识
    Then 返回参数错误（400）

  @SUB-S62 @auto:e2e
  Scenario: 多实例分别心跳回显在线实例数
    Given 同一接入的两个实例以各自实例标识先后心跳
    When root 查询列表与接入自省
    Then 均展示在线且在线实例数为 2（实例超窗未续期后自动掉出集合）

  @SUB-S11 @auto:e2e
  Scenario: 未心跳时为离线
    Given 接入从未心跳
    When root 查询接入列表
    Then 该接入展示为离线（在线实例数 0）

  @SUB-S12 @auto:e2e
  Scenario: 接入自省
    Given 接入已换取接入 token
    When 请求接入自省接口
    Then 返回自身 appid/名称/类型/状态/团队授权范围/在线状态与在线实例数

  @SUB-S13 @auto:e2e
  Scenario: 无 token 自省被拒
    When 无 token 请求子系统自省接口
    Then 返回未认证（401）

Feature: 停用即时生效
  Background:
    Given 子系统已存在且持有有效接入 token

  @SUB-S14 @auto:e2e
  Scenario: root 停用子系统
    When root 将子系统状态改为停用
    Then 更新成功且在线状态被清除

  @SUB-S15 @auto:e2e
  Scenario: 停用后拒绝换取 token
    When 以正确密钥请求换取 token
    Then 返回禁止（403）

  @SUB-S16 @auto:e2e
  Scenario: 停用后已有 token 立即失效
    When 子系统以停用前换取的 token 心跳
    Then 返回禁止（403）

Feature: 密钥重置
  Background:
    Given 子系统已存在

  @SUB-S17 @auto:e2e
  Scenario: 重置密钥返回新密钥
    When root 重置子系统接入密钥
    Then 返回新的 48 位密钥原文（仅此一次）

  @SUB-S18 @auto:e2e
  Scenario: 旧密钥立即失效
    When 以旧密钥换取 token
    Then 返回未认证（401）
    When 以新密钥换取 token
    Then 换取成功

Feature: 团队授权
  Background:
    Given root 已登录且存在团队 A 与团队 B

  @SUB-S19 @auto:e2e
  Scenario: 全员可用对所有团队可见
    Given 子系统为全员可用且启用
    When 团队 A 成员查询本团队可用子系统
    Then 结果包含该子系统

  @SUB-S20 @auto:e2e
  Scenario: 指定团队仅授权团队可见
    Given 子系统切换为指定团队并仅授权团队 A
    When 团队 A 与团队 B 成员各自查询可用子系统
    Then 团队 A 可见该子系统
    And 团队 B 不可见

  @SUB-S21 @auto:e2e
  Scenario: 授权团队清单回显
    Given 子系统为指定团队且已授权团队 A
    When root 查询该子系统的授权团队
    Then 返回团队 A 的 id

  @SUB-S22 @auto:e2e
  Scenario: 授权不存在的团队被拒
    When root 以不存在的团队 id 更新授权
    Then 返回参数错误（400）

  @SUB-S23 @auto:e2e
  Scenario: 非团队成员查询可用列表被拒
    When 非团队成员查询某团队的可用子系统
    Then 返回不存在（404）

Feature: 删除与 appid 复用
  Background:
    Given 子系统 report 已存在

  @SUB-S24 @auto:e2e
  Scenario: root 删除子系统
    When root 删除该子系统
    Then 删除成功（软删除）

  @SUB-S25 @auto:e2e
  Scenario: 删除后密钥失效
    When 以删除前的密钥换取 token
    Then 返回未认证（401）

  @SUB-S26 @auto:e2e
  Scenario: 删除后 appid 释放可复用
    When root 再以 report 创建子系统
    Then 创建成功

Feature: 管理页（前端）
  @SUB-S27 @auto:vitest
  Scenario: 非 root 访问管理页被重定向
    Given 普通用户登录
    When 访问子系统管理页
    Then 重定向到应用广场且不渲染表格

  @SUB-S28 @auto:vitest
  Scenario: 列表展示子系统概况
    Given root 登录且存在子系统若干
    When 打开子系统管理页
    Then 展示 appid/名称/团队授权范围/状态/在线状态/创建时间
    And 指定团队范围时完整展示全部授权团队名称（团队已删除回退 #id，名称缺失回退计数）

  @SUB-S29 @auto:vitest
  Scenario: 创建后弹出一次性密钥
    When root 填写表单创建子系统
    Then 弹窗展示一次性密钥与保存警告
    And 密钥可复制

  @SUB-S30 @auto:vitest
  Scenario: 编辑回显授权团队并整体覆盖
    When root 编辑指定团队范围的子系统并保存
    Then 已授权团队被回显且保存按整体覆盖提交

  @SUB-S31 @auto:vitest
  Scenario: 危险操作需二次确认
    When root 点击停用/重置密钥/删除
    Then 均需 Popconfirm 确认后执行

Feature: 委托 SSO 登录
  子系统无自建用户表，用户经 MoAI 登录后跳转子系统；回跳地址恒为服务端拼接的「注册基地址 + /sso/callback」（防开放重定向与套层注入）。

  @SUB-S32 @auto:e2e
  Scenario: 未登录用户请求委托码被拒
    When 未登录用户请求签发委托码
    Then 返回未认证（401）

  @SUB-S33 @auto:e2e
  Scenario: 未配置子系统地址的子系统不开放委托登录
    Given 子系统未配置子系统地址（基地址）
    When 登录用户请求签发委托码
    Then 返回禁止（403）

  @SUB-S34 @auto:e2e
  Scenario: root 配置子系统地址
    When root 更新子系统并设置子系统地址（http(s) 根地址）
    Then 更新成功（落库为规范 origin）

  @SUB-S64 @auto:e2e [已废弃 2026-11-30] 原多回调地址按 redirect_uri 指定入口——多回调白名单模型已移除，编号不复用
  @SUB-S65 @auto:e2e [已废弃 2026-11-30] 原未注册 redirect_uri 被拒——redirect_uri 参数全链路废弃，编号不复用
  @SUB-S66 @auto:e2e [已废弃 2026-11-30] 原缺省回跳注册列表第一个——回跳恒为基地址拼接，编号不复用

  @SUB-S100 @auto:vitest
  Scenario: 跳转携带 redirect_uri 被忽略
    Given 子系统已配置子系统地址
    When 引导跳转 /sso/authorize?client=<appid>&redirect_uri=<任意地址> 或请求体携带 redirectUri
    Then 参数被忽略（不报错），回跳地址仍为基地址拼接的 /sso/callback

  @SUB-S101 @auto:vitest
  Scenario: 非法子系统地址被拒
    When root 创建或更新子系统，地址为非 http(s)、含账号信息（@）、带路径、带查询参数或带锚点的地址
    Then 返回校验失败（子系统地址须为 http(s) 根地址）

  @SUB-S35 @auto:e2e
  Scenario: 未获授权的用户不能签发委托码
    Given 子系统为全员可用且用户未加入任何团队
    When 用户请求签发委托码
    Then 返回禁止（403）
    Given 子系统切换为指定团队且用户团队不在授权清单
    When 用户请求签发委托码
    Then 返回禁止（403）

  @SUB-S36 @auto:e2e
  Scenario: 授权用户签发一次性委托码
    Given 子系统开放登录且用户团队已获授权
    When 用户请求签发委托码（可携带透传参数）
    Then 返回委托码与「注册基地址+/sso/callback」拼接的回调地址和子系统名称

  @SUB-S37 @auto:e2e
  Scenario: 委托码兑换需子系统机器凭证
    When 不带子系统 token 请求兑换
    Then 返回未认证（401）

  @SUB-S38 @auto:e2e
  Scenario: 子系统兑换委托码获得用户委托 token
    Given 子系统持有机器 token 且委托码有效
    When 子系统请求兑换
    Then 返回用户 access/refresh token 与用户基本资料（id/用户名/昵称）

  @SUB-S39 @auto:e2e
  Scenario: 委托码一次性不可重放
    When 以已兑换过的委托码再次兑换
    Then 返回未认证（401）

  @SUB-S40 @auto:e2e
  Scenario: 委托码绑定子系统不可跨子系统兑换
    Given 委托码为子系统 A 签发
    When 子系统 B 以自己的机器 token 兑换
    Then 返回未认证（401）

  @SUB-S41 @auto:e2e
  Scenario: 用户委托 token 刷新
    When 子系统以有效 refresh token 请求刷新
    Then 返回新的 access/refresh token 与用户资料
    When 以无效 refresh token 请求刷新
    Then 返回未认证（401）

  @SUB-S42 @auto:e2e
  Scenario: 停用后委托登录一并失效
    Given 子系统已停用且存在未过期 refresh token
    When 用户请求签发委托码
    Then 返回禁止（403）
    When 子系统请求刷新用户委托 token
    Then 返回禁止（403）

  @SUB-S43 @auto:vitest
  Scenario: MoAI 委托 SSO 跳转页
    Given 子系统以 /sso/authorize?client=<appid> 引导用户到 MoAI
    When 用户已登录
    Then 自动签发委托码并回跳「基地址+/sso/callback」（携带 code 与可选 state）
    When 用户未登录
    Then 先跳转 MoAI 登录页，登录成功后回到本页继续

  @SUB-S90 @auto:vitest
  Scenario: 未登录经第三方 OAuth 登录后继续委托回跳
    Given 用户经 /sso/authorize 引导到登录页并选择第三方 OAuth（飞书等）登录
    When 第三方授权完成登录（已绑定直通或未绑定一键注册确认）
    Then 回到委托 SSO 跳转页继续签发委托码并回跳子系统
    And 回跳目标仅接受本站相对路径（离开本站前暂存、登录成功消费即清除；不安全目标兜底应用广场）

  @SUB-S44 @auto:vitest
  Scenario: 跳转页错误处理
    When 缺少 client 参数或签发失败（未开放/未授权）
    Then 展示错误原因与返回应用广场入口，不做任何跳转

  @SUB-S45 @auto:e2e
  Scenario: 机器 token 刷新轮换
    When 子系统以 appid+密钥换取 token
    Then 返回 access token 与 refresh token
    When 以 refresh token 请求刷新
    Then 返回全新 access/refresh token 且新 access 可用
    When 以伪造 refresh token 请求刷新
    Then 返回未认证（401）

  @SUB-S46 @auto:e2e
  Scenario: 组织授权写入与校验（统一组织授权表 org_grant，资源类型 subsystem）
    Given 已创建父子两级组织角色并绑定成员
    When root 对子系统整体覆盖组织授权
    Then 保存成功；同一组织角色重复授权 400、不存在的组织角色 400
    And 指定团队空清单（仅组织授权）为合法配置

  @SUB-S47 @auto:e2e
  Scenario: 组织授权回显
    When root 查询子系统组织授权配置与子系统列表
    Then 回显授权角色（id/名称/方向）与列表 authorizedOrgs

  @SUB-S48 @auto:e2e
  Scenario: down 方向按子树命中
    When 父角色以 down 授权后，其子角色成员请求签发委托码
    Then 放行
    When 无团队且无组织角色的用户请求签发
    Then 403

  @SUB-S49 @auto:e2e
  Scenario: self 方向仅该角色命中
    When 授权方向改为 self
    Then 子角色成员 403，父角色成员放行

  @SUB-S50 @auto:e2e
  Scenario: up 方向含授权角色及以上
    When 授权子角色并选 up
    Then 父角色成员放行

  @SUB-S51 @auto:e2e
  Scenario: 团队与组织授权取并集
    When 指定团队 A 且组织授权存在
    Then 团队 A 成员（无组织角色）与组织成员任一命中即放行
    When 清空组织授权
    Then 组织成员 403，团队授权成员仍放行

  @SUB-S52 @auto:e2e
  Scenario: 组织授权管理门禁
    When 非 root 读写子系统组织授权
    Then 返回 403
```

```gherkin
Feature: 合并模型：子系统与应用接入同一接入（同表/同列表/同接口）
  @SUB-S53 @auto:e2e
  Scenario: 创建应用接入自动生成 appid
    When root 以 appType=app 创建应用接入
    Then 返回 moai-sa- 前缀 appid 与 48 位密钥原文（均仅此一次）
    And 应用接入无回调与授权配置，新建即启用

  @SUB-S54 @auto:e2e
  Scenario: 子系统 appid 禁用保留前缀
    When root 以 moai- 保留前缀自填 appid 创建子系统
    Then 返回参数错误（400）

  @SUB-S55 @auto:e2e
  Scenario: 列表同表回显两类接入
    When root 查询接入列表
    Then 子系统与应用接入同列表回显（类型/标识前缀/在线实例数/审计列）
    And 应用接入仅回显 key 前缀不回显原文，且无授权范围字段
    And 支持按类型过滤

  @SUB-S56 @auto:e2e
  Scenario: 直连轨仅限应用接入
    When 应用接入以 moai-sa- appid 直连协作面自省
    Then 返回 200
    When 子系统以自填 appid 直连
    Then 返回 401（自填 appid 可读性高，必须以 appid+密钥换取 token）

  @SUB-S57 @auto:e2e
  Scenario: 统一 token 换取与旧端点下线
    When 子系统或应用接入以 appid+密钥请求 /api/subsys/token
    Then 均换取成功（同一套接口）
    When 请求旧 /api/subsys/system/token 或 /api/subsys/system/info
    Then 端点已下线（404/405）

  @SUB-S58 @auto:e2e
  Scenario: 任一接入全量访问系统资源面
    When 任一系统级接入读写 /api/subsys/system/* 资源接口
    Then 均返回 200（资源范围分档已下线，无只读限制）

  @SUB-S59 @auto:e2e
  Scenario: 应用接入行无子系统专属端点
    When 对应用接入行查询授权团队、组织授权或写组织授权
    Then 返回 404
    When 以应用接入 appid 请求签发委托码
    Then 返回 404（委托登录为子系统专属）

  @SUB-S60 @auto:e2e
  Scenario: 应用接入同样可心跳
    When 应用接入携带实例标识心跳
    Then 心跳成功且列表/自省展示在线（与应用接入共用同一心跳端点）

  @SUB-S63 @auto:e2e
  Scenario: 查看密钥（信封加密回显，随时可查）
    When root 携带 RSA 加密的信封 key 请求回显密钥
    Then 以该 key 的 AES-GCM 密文返回原文与掩码，本地解密即可查看/复制（列表与传输全程无明文）
    When 对存量哈希行请求回显
    Then 返回 400 提示重置
```

```gherkin
Feature: 接入头像（子系统与应用接入通用，同表同字段）
  @SUB-S67 @auto:e2e
  Scenario: 创建接入携带头像
    Given root 已直传一张头像图片并完成登记（objectKey）
    When 创建子系统/应用接入时携带 avatarPath
    Then 创建成功且列表回显该 objectKey（前端拼装 /static 地址展示）

  @SUB-S68 @auto:e2e
  Scenario: 头像 objectKey 防伪校验
    When 创建或更新携带未登记/未完成上传的 avatarPath
    Then 返回 404（头像文件不存在或未完成上传，防止任意伪造 objectKey）

  @SUB-S69 @auto:e2e
  Scenario: 更新替换与保持
    Given 接入已设置头像
    When 更新携带新的合法 avatarPath
    Then 更新成功且列表回显新 objectKey
    When 更新不携带 avatarPath（如停用切换等调用）
    Then 头像保持不变（null=不修改）

  @SUB-S70 @auto:e2e
  Scenario: 不带头像默认为空
    When 创建接入不携带 avatarPath
    Then 列表回显头像为空串（前端显示名称首字符兜底）；子系统与应用接入同表同结构均回显

Feature: 系统应用接入（系统级接入 key）
  @SAA-S1 @auto:e2e
  Scenario: 管理面仅 root 可用
    Given 已注册普通用户
    When 普通用户查询或创建系统应用接入
    Then 返回 403

  @SAA-S2 @auto:e2e
  Scenario: 创建与一次性 key
    When root 创建应用接入（appid 自动生成，无资源范围选择）
    Then 返回 moai-sa- 前缀的 appid 与密钥原文（均仅此一次）
    And 列表仅回显 key 前缀（appid 为直连凭证不回显原文）

  @SAA-S4 @auto:e2e
  Scenario: key 直连自省
    When 携带正确 key 请求协作面自省（统一入口 /api/subsys/info）
    Then 返回接入身份（类型/状态），不含资源范围
    When 携带伪造 key 或其它前缀 key 请求
    Then 返回 401

  @SAA-S5 @auto:e2e
  Scenario: 更新即时生效
    When root 修改接入名称
    Then 自省即时回显新名称
    When 更新不存在的接入
    Then 返回 404

  @SAA-S6 @auto:e2e
  Scenario: 停用与恢复
    Given 一个启用的系统应用接入
    When root 停用后自省
    Then 返回 403
    When root 重新启用后自省
    Then 返回 200

  @SAA-S7 @auto:e2e
  Scenario: 删除即失效
    When root 删除系统应用接入
    Then 该 key 自省返回 401 且列表不再可见

  @SAA-S8 @auto:e2e
  Scenario: 搜索
    When root 按 key 前缀搜索
    Then 仅命中匹配的接入

  @SAA-S9 @auto:vitest
  Scenario: 管理页单列表与类型列
    Given root 打开应用接入中心
    Then 子系统与应用接入在同一列表展示（类型列区分，不再分 Tab）
    And 列表展示接入名称、类型、appid（前缀）、在线、状态与审计列
    And 非 root 无法进入页面

  @SAA-S10 @auto:vitest
  Scenario: 创建弹窗与一次性 key 展示
    When root 提交新建表单
    Then 弹窗展示 key 原文与仅显示一次提示

  @SAA-S11 @auto:e2e
  Scenario: 更新不存在的接入
    When root 更新不存在的接入 id
    Then 返回 404

  @SAA-S12 @auto:e2e
  Scenario: 创建返回 appid 原文与密钥掩码
    When root 创建系统应用接入
    Then 返回 moai-sa- 前缀 appid 原文与密钥展示掩码（不回原文，原文可随时信封查看）
    And appid 直连协作面自省返回 200

  @SAA-S13 @auto:e2e
  Scenario: 错误密钥换取 token 被拒
    When 以 appid 与错误密钥请求换取 token
    Then 返回 401

  @SAA-S14 @auto:e2e
  Scenario: appid+密钥换取 access/refresh token
    When 以正确 appid+密钥请求换取
    Then 返回 access token、refresh token 与有效期
    And 以 access token 调用协作面自省与系统资源接口均返回 200（token 轨）

  @SAA-S15 @auto:e2e
  Scenario: refresh token 轮换
    When 以 refresh token 请求刷新
    Then 返回全新 access/refresh 且新 access 可用
    When 以伪造 refresh token 请求刷新
    Then 返回 401

  @SAA-S16 @auto:e2e
  Scenario: 停用后双轨凭据即时拒绝
    Given 系统应用接入已停用
    When 以 appid 直连或以 access token 调用协作面
    Then 均返回 403
    When root 重新启用
    Then token 轨恢复 200

  @SAA-S17 @auto:e2e
  Scenario: 重置密钥旧密钥立即失效
    When root 重置密钥
    Then 返回 48 位新密钥原文（仅此一次）
    And 旧密钥换取 token 返回 401，新密钥换取返回 200

  @SAA-S18 @manual
  Scenario: （已退役）范围分档——只读接入可读不可写
    Given 资源范围分档已随合并模型下线（见 @SUB-S58）
    Then 本场景退役，编号不复用

  @SAA-S60 @auto:e2e
  Scenario: 资源面全量访问
    When 任一系统级接入直连写组织角色或写用户
    Then 均返回 200（原 scope 分档 403 语义随合并模型移除）

  @SAA-S61 @auto:e2e
  Scenario: 子系统与应用接入同一套接口
    Given 子系统与应用接入各自换取 token
    When 分别访问 /api/subsys/system/* 资源面
    Then 均返回 200（同一套接口调用 MoAI 平台资源）

  @SAA-S62 @auto:e2e
  Scenario: 应用接入心跳在线
    When 应用接入携带实例标识心跳
    Then 自省回显在线与在线实例数

  @SAA-S19 @auto:e2e
  Scenario: 用户 upsert 创建返回初始密码
    When 按 userName 推送新用户（未提供密码）
    Then 创建成功并返回一次性初始密码
    And 该初始密码可用于登录

  @SAA-S20 @auto:e2e
  Scenario: 用户 upsert 重复推送幂等更新
    When 以相同 userName 再次推送（更新昵称）
    Then 返回 created=false 与同一用户 id，且不返回初始密码

  @SAA-S21 @auto:e2e
  Scenario: 用户推送参数校验
    When 推送非法邮箱、与他用户冲突的邮箱或弱密码
    Then 分别返回 400、409、400

  @SAA-S22 @auto:e2e
  Scenario: 超级管理员账号受保护
    When 推送 userName=admin 且要求禁用
    Then 返回 400 拒绝禁用

  @SAA-S23 @auto:e2e
  Scenario: 禁用与启用用户
    When 禁用用户后其登录被拒
    And 重新启用返回 200

  @SAA-S63 @auto:e2e
  Scenario: 用户 upsert 携带第三方身份绑定
    When 推送用户并携带连接器 id、第三方标识与 union_id
    Then 返回 oauthBound=true（新建时附一次性初始密码）
    When 以相同用户与身份重复推送
    Then 幂等复用绑定（created=false、oauthBound=true、userId 不变）
    When 同一身份绑给另一用户，或同一用户在同一渠道更换标识
    Then 返回 409；未知渠道 400
    And 绑定冲突在写用户前被拒绝，不留下半成品用户

  @SAA-S64 @auto:e2e
  Scenario: 为第三方身份颁发内部应用访问用户 token
  When 以系统级凭据提交应用 id、连接器 id 与第三方标识
  Then 返回 accessToken/refreshToken/expiresIn、站内 userId 与 userName
  When 第三方身份未绑定站内用户
  Then 在本次请求内自动创建用户并绑定第三方身份，返回 userCreated=true
  When 使用相同第三方身份再次请求
  Then 幂等复用同一用户并返回 userCreated=false
  When 命中多个用户、用户被禁用、目标为外部应用或未发布/访问点关闭
  Then 分别返回 409、403、400、403
    When 目标为已发布且访问点开启的内部应用
    Then 颁发的 token 仅能访问该应用，刷新按用户/应用/访问点状态重验

  @SAA-S66 @auto:e2e
  Scenario: 系统级子系统与系统级应用接入共享用户身份能力
    When 以系统级子系统接入凭据调用内部应用访问用户 token 颁发接口
    Then 返回访问用户 token
    When 以团队级应用接入凭据调用该接口
    Then 返回未认证

  @SAA-S65 @auto:e2e
  Scenario: 访问用户 token 自动建户不产生孤儿用户
    When 对未发布或访问点关闭的内部应用以全新第三方身份申请 token
    Then 请求被拒且不会创建用户或 OAuth 绑定
    When 目标应用恢复可用后以相同第三方身份再次申请
    Then 本次才自动创建用户并完成绑定

  @SAA-S24 @auto:e2e
  Scenario: 组织角色创建与层级
    When 创建根角色与子角色
    Then 列表按 path 物化路径回显父子层级
    When 同父创建重名角色
    Then 返回 409

  @SAA-S25 @auto:e2e
  Scenario: 用户角色分配与查询
    When 整体覆盖用户角色集合
    Then 角色下用户清单与用户持有角色均可回显

  @SAA-S26 @auto:e2e
  Scenario: 组织角色删除保护
    When 删除仍有子角色的角色
    Then 返回 400
    When 清空用户角色后删除子角色
    Then 返回 200

  @SAA-S27 @auto:e2e
  Scenario: 系统创建团队
    When 创建团队
    Then 返回团队 id 且不添加成员
    When 创建同名团队
    Then 返回 409

  @SAA-S28 @auto:e2e
  Scenario: 团队更新与团队列表
    When 更新团队简介与查询全部团队
    Then 更新生效且列表含新建团队

  @SAA-S29 @auto:e2e
  Scenario: 团队成员幂等 upsert
    When 添加成员后以不同角色重复推送
    Then 两次均成功且角色更新为最新

  @SAA-S30 @auto:e2e
  Scenario: 移除团队成员
    When 移除成员后再移除一次
    Then 第一次 200、第二次 404

  @SAA-S67 @auto:e2e
  Scenario: 按用户查询所属团队
    Given 用户已在团队中（指定角色）
    When 查询该用户的所属团队清单
    Then 返回团队信息（名称/简介/禁用/成员数/头像）与该用户在此团队的角色/加入时间
    And 单次调用取齐，子系统无需拉全量团队再逐队对账

  @SAA-S31 @auto:e2e
  Scenario: 删除接入后全链凭据失效
    When root 删除系统应用接入
    Then token 轨调用、密钥换取与 refresh 刷新均返回 401

  @SAA-S58 @manual
  Scenario: （已退役）管理面板资源分组
    Given 资源范围编辑器已随范围分档下线移除（新建应用接入即开即用）
    Then 本场景退役，编号不复用；重置密钥弹窗行为由 @SAA-S10 承接

  @SAA-S59 @auto:vitest
  Scenario: 团队接入面板密钥展示与重置
    When 管理员创建团队接入
    Then 弹窗同时展示 appid 与一次性密钥
    When 点击重置密钥并确认
    Then 弹窗一次性展示新密钥
```

```gherkin
Feature: 委托 SSO 进入前预检（登录前拦截）
  @SUB-S71 @auto:e2e
  Scenario: 匿名预检判断子系统可用性
    Given 未登录访问者请求预检某子系统
    When 子系统启用且已配置子系统地址
    Then 返回允许继续并要求先登录
    When 子系统不存在、已停用或未配置基地址（未开放登录）
    Then 统一返回不可用（不区分原因，避免匿名枚举探测）
    When 请求携带 redirectUri
    Then 参数被忽略，预检结果不受影响

  @SUB-S72 @auto:e2e
  Scenario: 指定团队但未配置任何授权
    Given 子系统为指定团队范围且团队与组织授权均为空
    When 未登录访问者请求预检
    Then 直接返回未配置授权（不进入登录流程）

  @SUB-S73 @auto:e2e
  Scenario: 登录用户预检授权
    Given 用户已登录
    When 用户所在团队或组织获授权时请求预检
    Then 返回放行且无需先签发委托码
    When 用户未获授权时请求预检
    Then 返回未获授权并要求不跳转

  @SUB-S74 @auto:vitest
  Scenario: 跳转页进入前预检
    Given 子系统以 /sso/authorize?client=<appid> 引导用户到 MoAI
    When 预检判定不可用或当前用户未获授权
    Then 停在错误页展示原因，不进入登录流程、不回跳子系统
    When 预检要求登录
    Then 清理本地过期登录态后跳转登录页
    When 预检放行且已登录
    Then 签发委托码并回跳基地址拼接的固定回调

  @SUB-S75 @auto:unit
  Scenario: 创建时团队范围落库
    When root 以指定团队范围创建子系统
    Then 团队范围与授权团队一并落库（不被默认值覆盖为全员可用）

Feature: 子系统门户（用户面入口）
  @SUB-S82 @auto:unit
  Scenario: 有权限用户看到并可进入子系统
    Given 管理员在「应用接入」中创建并启用了子系统，且配置了子系统地址
    When 用户所在团队在授权范围内（或按组织授权放通）请求可进入的子系统列表
    Then 列表返回该子系统的 appid、名称、描述与头像
    And 前端「子系统」菜单出现，点击进入走委托 SSO（/sso/authorize?client=<appid>）
    When 子系统已停用、未配置基地址（未开放登录）或用户未获授权
    Then 该子系统不出现在列表中
    And 一个可进入的子系统都没有时菜单不出现

Feature: 系统级接入事件推送
  @SUB-S76 @auto:e2e
  Scenario: 机器端 Hub 建连
    Given 系统级接入持有效机器 token 或 moai-sa- appid
    When 接入连接 /hub/subsys
    Then 建连成功并收到 onReady（首次要求全量对账）
    When 团队级接入、用户 token 或停用接入尝试连接
    Then 拒绝建连

  @SUB-S77 @auto:e2e
  Scenario: 用户事件推送
    Given 接入已连接事件 Hub
    When 系统接口创建用户、更新资料、禁用用户、覆盖组织角色或绑定第三方身份
    Then 依次收到 user.created / user.updated / user.status_changed / user.org_roles_changed / user.oauth_*
    And 事件只携带主体或关联 ID 与轻量上下文

  @SUB-S78 @auto:e2e
  Scenario: 组织与团队事件推送
    Given 接入已连接事件 Hub
    When 创建/更新/删除组织角色或调整用户角色
    Then 收到对应 org.* 事件
    When 创建团队、增删改成员或转让 Owner
    Then 收到对应 team.* 事件

  @SUB-S79 @auto:e2e
  Scenario: 接入自身事件与停用最终投递
    Given 接入已连接事件 Hub
    When 修改接入资料、团队授权或重置密钥
    Then 目标接入收到 access_app.* 事件（含关联 teamIds/orgRoleIds）
    When root 停用该接入
    Then 接入最后一次收到 status_changed(disabled)
    And 之后 REST 调用立即被拒绝

  @SUB-S80 @auto:e2e
  Scenario: 断线补发与过期游标
    Given 接入断开期间产生了新事件
    When 接入携带 lastEventId 重连
    Then 从最近事件窗口补发缺失事件
    When 携带早于窗口起点的游标重连
    Then 收到 resync_required（cursor_expired）

  @SUB-S81 @auto:e2e
  Scenario: 协作面对账接口
    Given 系统级接入持有效凭据
    When 查询自身授权快照、事件补发或团队成员
    Then 返回团队范围/授权团队/组织授权、最近事件与成员清单
    When 不携带游标查询事件
    Then 返回需要全量对账

  @SUB-S83 @auto:e2e
  Scenario: 事件通道自描述
    Given 系统级接入换取 token 或查询自省
    Then 响应携带 events（hubPath/restPath/catalogPath/schemaVersion/retentionDays/maxReplay）
    And token 与 info 回显同一组路径与版本
    And 接入方可据此建立连接而无需硬编码 Hub 路径

  @SUB-S84 @auto:e2e
  Scenario: 事件目录
    Given 系统级接入持有效凭据
    When 请求事件目录
    Then 返回全部事件名、受众（all/target/control）与 data 字段名
    And 事件名唯一且统一 subsys. 前缀
    And 控制事件 resync_required 以 control 受众登记

  @SUB-S85 @auto:e2e
  Scenario: 事件补发过滤与分页游标
    Given 接入补发窗口内已有多个领域的事件
    When 按 eventPrefix（如 subsys.user.）或 event 精确名查询
    Then 只返回匹配事件（过滤先于条数截断）
    When 命中数超过 limit
    Then 返回 nextCursor 指向下一页且 hasMore=true
    When event 与 eventPrefix 同时指定或 limit 越界
    Then 返回 400

  @SUB-S86 @auto:e2e
  Scenario: 心跳响应增强
    Given 接入实例发送心跳
    When 心跳被服务端接受
    Then 响应回显 serverTime、在线实例数、判定窗口 60s 与建议间隔 20s
    And 在线实例数与自省接口口径一致

  @SUB-S87 @auto:unit
  Scenario: 客户端事件处理
    Given 接入引用 MoAI.Subsystem.Client
    When 服务端重复投递同一事件、或配置了本地事件前缀白名单
    Then 客户端按事件 id 去重且过滤事件仍推进游标
    And 事件载荷读取支持字符串/数字双形态 ID、数组与 truncated 标记
    And 事件与心跳后台宿主随应用生命周期启动/停止

  @SUB-S88 @auto:unit
  Scenario: 客户端资源与错误语义
    Given 接入引用 MoAI.Subsystem.Client
    When 查询自省、心跳、事件页/目录、用户/组织/团队对账
    Then 请求形状与查询参数符合协作面契约
    And 非 2xx 统一转换为带 error.type/error.code 的 SubsysException

  @SUB-S89 @auto:e2e
  Scenario: 用户会话吊销事件
    Given 系统级接入已建立事件连接
    When 用户被禁用/启用
    Then 收到 subsys.user.status_changed，data 含 disabled 与递增后的 authVersion
    When 管理员对用户执行强制下线
    Then 收到 subsys.user.session_revoked，data 含 userId/userName/authVersion/reason=force_logout
    And 接入方可按 authVersion 清理本地保存的该用户会话

Feature: 子系统站内信与个人通知
  @SUB-S91 @auto:e2e
  Scenario: 组合受众发送并固定来源
    Given 一个有效系统级接入选择全员、人员、团队和组织方向作为包含及排除条件
    When 发送站内信
    Then 包含范围取并集后减去排除范围且每名启用用户仅收到一份
    And 来源由可信接入确定且空选择或不存在的目标被拒绝

  @SUB-S92 @auto:unit
  Scenario: 组织方向与可用用户过滤
    Given 存在上下级组织及多角色用户
    When 组合当前、当前及祖先、当前及后代并排除指定范围
    Then 按组织路径覆盖集合解析且禁用及删除用户不接收消息

  @SUB-S93 @auto:e2e
  Scenario: 个人通知不得广播至无关接入
    Given 开放登录的子系统仅订阅获准用户
    When 目标用户收到新消息
    Then 只有有效订阅收到无正文的个人通知
    And 应用接入及未获准用户的订阅不生效

  @SUB-S94 @auto:unit
  Scenario: 订阅权限实时撤销
    Given 用户原先满足子系统准入条件
    When 团队授权撤销、用户禁用或接入停用
    Then 后续个人通知与未读回查不再放行

  @SUB-S95 @auto:unit
  Scenario: 浏览器通知凭据隔离
    Given 用户已取得有效的用户委托访问凭据
    When 浏览器读取本人消息或连接个人通知通道
    Then 共用本人身份与原有业务权限且不能调用系统协作面
    And 机器、刷新或其它受众凭据均不能替代

  @SUB-S96 @auto:unit
  Scenario: 原始会话版本吊销和到期
    Given 用户已连接个人通知通道
    When 凭据过期或用户鉴权版本变更
    Then 旧连接不再收到个人通知且旧委托不能换取有效通知权限

Feature: 子系统用户直连 MoAI
  @SUB-S97 @auto:unit
  Scenario: 用户与机器身份不混用
    Given 用户通过子系统完成委托登录
    When 访问 MoAI 用户功能
    Then 以真实用户身份执行原有权限校验而不获得接入的机器权限
    And 机器与刷新凭据不能替代用户访问凭据

  @SUB-S98 @auto:unit
  Scenario: 委托来源与实时撤销
    Given 一个用户委托会话已创建
    When 来源不在注册范围或会话已撤销、用户强退、禁用、接入停用或准入授权移除
    Then 旧委托不再访问用户功能或接收通知

  @SUB-S99 @auto:unit
  Scenario: 委托刷新保持同一会话
    Given 用户委托仍有效且接入与用户匹配
    When 由所属子系统续期或撤销该会话
    Then 续期保持原始身份版本与会话关联而撤销不影响其它会话
```

Feature: 系统协作面 AI 模型目录
  @SUB-S102 @auto:e2e
  Scenario: 系统级接入查询平台可用模型列表
    Given 一个已启用的系统级接入（子系统或应用接入）
    When 调用 GET /api/subsys/system/models/list
    Then 返回 200 且 items 为数组，每项含 aiModelId/name/modelId/channelName/providerKey/modelKind

  @SUB-S103 @auto:e2e
  Scenario: 模型项结构与能力标记
    Given 平台存在启用的模型与渠道
    When 查询模型列表
    Then 每项能力标记为布尔（supportsVision/supportsToolCall/supportsReasoning）且带 isTeamChannel 来源标记

  @SUB-S104 @auto:e2e
  Scenario: 应用接入同样可访问模型目录
    Given 一个已启用的应用接入（appType=app）
    When 调用 GET /api/subsys/system/models/list
    Then 返回 200（系统协作面对子系统与应用接入同等开放）

  @SUB-S105 @auto:e2e
  Scenario: 未携带凭据访问模型目录被拒
    When 不携带凭据调用 GET /api/subsys/system/models/list
    Then 返回 401

Feature: mesh token 服务间统一体系
  @SUB-S110 @auto:e2e
  Scenario: 机器 token 全网通用（MoAI 机器面）
    Given 一个已启用的系统级接入且 mesh_scopes 含 ai:invoke
    When 以 POST /api/subsys/token 换取的 Bearer token 调用 /api/subsys/ai/v1/responses
    Then 返回 200/4xx 业务响应而非 401（token 被机器面接受）

  @SUB-S111 @auto:e2e
  Scenario: 裸 appid 直连已下线
    Given 一个系统级接入的 appid（moai-sa- 前缀或存量格式）
    When 以 Bearer <appid> 直连任意 /api/subsys/** 端点
    Then 返回 401 code=raw_key_rejected，并提示经 /api/subsys/token 换取 token

  @SUB-S112 @auto:e2e
  Scenario: scope 拦截放行与拒绝
    Given 接入 mesh_scopes=["ai:invoke"]
    When 调用 /api/subsys/ai/v1/responses 与 /api/subsys/system/models/list
    Then 前者进入业务逻辑、后者 403 code=insufficient_scope

  @SUB-S113 @auto:e2e
  Scenario: 空配置 scope 全量放行（存量兼容）
    Given 接入 mesh_scopes="[]"（未配置）
    When 调用 /api/subsys/system/users/* 等任一协作面端点
    Then 仅做认证与身份判定，不因 scope 拒绝

  @SUB-S114 @auto:e2e
  Scenario: mesh 公钥分发
    When 匿名调用 GET /api/subsys/mesh/public-key
    Then 返回 keyId（模数 SHA256 前 16 hex）/algorithm=RS256/publicKeyPem（SPKI）/issuer/audience

  @SUB-S115 @auto:e2e
  Scenario: 子系统开放面以公钥验签接受 mesh token
    Given 子系统开放面已注册 MeshTokenValidator（惰性公钥缓存）
    When 以机器 token 调用子系统 /api/open/capabilities
    Then 首次验签触发一次公钥拉取并缓存，随后请求不再拉取；伪造 token 被拒 401

  @SUB-S116 @auto:e2e
  Scenario: 平台自签 token 调用子系统开放面
    Given MoAI 出站调用子系统开放面
    When 使用 SubsysSelfTokenProvider 签发的 Bearer token
    Then 子系统验签通过且 caller appid=moai-platform（scopes 空=全量）

Feature: 子系统模型网关（OpenAI Responses 兼容）
  @SUB-S117 @auto:e2e
  Scenario: 非流式模型调用
    Given 接入具备 ai:invoke 且 X-Moai-Team-Id 在授权范围内
    When POST /api/subsys/ai/v1/responses {model:<模型id>, input:"你好"}
    Then 返回 200，response.output[0].content[0].type=output_text 含模型回复，usage 含 input/output tokens

  @SUB-S118 @auto:e2e
  Scenario: 流式 SSE 事件序列
    When 以 stream:true 调用网关
    Then 依次收到 response.created → output_item.added → content_part.added → output_text.delta* → output_text.done → output_item.done → response.completed（completed 载荷含 usage）

  @SUB-S119 @auto:e2e
  Scenario: 无会话无消息落库
    Given 一次网关调用完成
    When 查询 app_agent_session 与 app_agent_message 表
    Then 两表均无本次调用的新增行（审计仅在 ai_model_token_audit，UseType=Subsystem、use_resource_id=接入 id）

  @SUB-S120 @auto:e2e
  Scenario: 团队范围门禁
    Given 接入 TeamScope=specifiedTeams 且团队 T 未授权
    When 以 X-Moai-Team-Id=T 调用网关
    Then 403 code=team_not_authorized

  @SUB-S121 @auto:e2e
  Scenario: on-behalf-of 归属
    When 携带 X-Moai-On-Behalf-Of=<userId> 调用网关
    Then ai_model_token_audit 该次用量记录 user_id=<userId>；缺省时 user_id=0（归属子系统）

  @SUB-S122 @auto:e2e
  Scenario: 每接入限流
    Given 接入 60s 窗口内已发起 120 次网关调用
    When 第 121 次调用
    Then 429 code=rate_limit_exceeded

Feature: 子系统能力开放面与应用绑定
  @SUB-S123 @auto:e2e
  Scenario: 团队面能力概览
    Given 团队 T 可用子系统 S（启用 + TeamScope∪授权）且 S 开放面在线
    When 团队成员调用 GET /api/team/{T}/subsystem/capabilities
    Then 返回 S 的 online=true 与能力数/工具数（探测缓存生效）

  @SUB-S124 @auto:e2e
  Scenario: 团队面能力清单代理
    When 团队成员调用 GET /api/team/{T}/subsystem/{S}/capabilities
    Then 返回能力清单（subsystem 自述 + capabilities[].tools[]）

  @SUB-S125 @auto:e2e
  Scenario: 应用绑定子系统能力工具
    Given 团队管理员编辑应用勾选 S 的能力工具
    When 保存 agent-config
    Then subsystem_tools 列写入 [{subsystemId,capabilityId,tool}] 并随发布写入快照

  @SUB-S126 @auto:e2e
  Scenario: 绑定校验拒绝不可用子系统
    Given 子系统 S2 未授权给团队 T
    When 保存 agent-config 携带 S2 的工具绑定
    Then 400「包含该团队不可用的子系统能力」

  @SUB-S127 @auto:e2e
  Scenario: 应用会话调用子系统工具
    Given 应用已绑定 S 的工具且进入会话
    When 模型经 call_tool 调用该工具
    Then MoAI 以自签 token 连 S 的 /api/open/mcp 执行工具并把结果回给模型（Kind=subsystem 默认进审批闸）

  @SUB-S128 @auto:e2e
  Scenario: 子系统离线静默降级
    Given S 开放面不可达
    When 装配应用工具
    Then 不产出 S 的工具（其余工具不受影响），团队面概览 online=false 附错误信息



Feature: 子系统模型网关 tools 透传（v2，2026-12-02）
  @SUB-S130 @auto:e2e
  Scenario: tools 声明透传且模型发起 function_call
    Given 接入具备 ai:invoke 且所用模型渠道支持函数调用
    When POST /api/subsys/ai/v1/responses 携带 tools:[{type:"function",name,description,parameters}] 并指示模型调用该工具
    Then 网关把声明透给模型（只声明不执行）；流式响应透出 function_call 输出项
      （response.output_item.added(type=function_call) → function_call_arguments.delta* → arguments.done → output_item.done），
      非流式响应 output 数组在 message 项后含 function_call 项；网关自身不执行工具

  @SUB-S131 @auto:e2e
  Scenario: 工具循环历史回传进模型上下文
    Given 调用方已执行 function_call 并取得结果
    When 下一轮以全量 input 回传（含 function_call 与 function_call_output 项）
    Then 网关把历史调用与结果映射进模型上下文，模型可基于工具结果继续对话（agent 编排仍由子系统自建）

  @SUB-S132 @auto:e2e
  Scenario: 模型目录按团队可用口径过滤
    Given 平台存在团队渠道模型、公开模型与授权模型
    When GET /api/subsys/system/models/list?teamId=<团队id>
    Then 返回该团队可用口径子集（团队自有渠道 ∪ 公开模型 ∪ 授权模型，与模型网关解析口径一致）；
      不带 teamId 时仍返回全量目录（存量调用方不受影响）

  @SUB-S133 @auto:e2e
  Scenario: 临时会话多轮（conversation 请求头）
    Given 接入具备 ai:invoke
    When 轮 1 携带 X-Moai-Conversation-Id 发送增量 input，轮 2 仅发送本轮新消息
    Then 网关在 Redis 热态合并历史后全量发上游（模型可见前轮上下文），模型输出追加回热态；
      零落库、TTL 2h 滑动；X-Moai-Conversation-Reset=1 时热态清空重建；
      不带会话头的请求仍为无状态全量（存量行为不变）

  @SUB-S134 @auto:e2e
  Scenario: 强制思考模型使用兼容的快速模式
    Given 子系统选择了必须思考的 GLM 模型
    When 子系统请求快速模式
    Then 网关降低推理强度而不禁用模型必需的思考，并正常返回工具或文本结果

  @SUB-S135 @auto:e2e
  Scenario: 系统模型调用与系统目录口径一致
    Given 系统级接入可查询模型目录且模型和渠道均启用
    When 接入以系统资源模式调用模型
    Then 模型可被调用且用量归属该接入，不依赖任意团队的授权

  @SUB-S136 @auto:e2e
  Scenario: 团队模型限制不因系统资源模式放宽
    Given 某启用模型对指定团队不可用
    When 接入以该团队的资源模式调用模型
    Then 模型调用被拒绝

  @SUB-S137 @auto:e2e
  Scenario: 显式无效团队不回退系统资源
    Given 接入提供了无效团队上下文
    When 接入调用模型
    Then 请求被拒绝且不调用模型渠道
```
