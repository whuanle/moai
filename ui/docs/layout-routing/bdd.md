# 前端布局导航与路由（layout-routing）行为规格（BDD，Gherkin）

> 关联：[SDD](./sdd.md) ｜ [BDD](./bdd.md) ｜ [TDD](./tdd.md)（场景→验证映射） ｜ [SOP](./sop.md)（操作与验收流程）
> 编号规则与标签语义见 [DOC-STANDARD](../../../docs/DOC-STANDARD.md) 第 3 节。认证语义（token 生命周期）见上游 [../../docs/auth-flow/bdd.md](../../docs/auth-flow/bdd.md)。
> 变更：2026-09-28 概览页下线，登录后首页改为应用市场 `/apps`（S6/S7/S8/S9/S18/S23 已按现状修订；S11 随菜单项全部实现作废）；2026-12-07 新增工作标签栏（S25~S42），S8/S9 菜单清单按现状修订；2026-12-07 新增团队标签分组（S43~S51），S26/S27/S30 按分组修订。

```gherkin
Feature: 路由守卫（RequireAuth）
  @FE-LR-S1 @manual
  Scenario: 未登录访问受保护路由
    Given 本地无访问令牌
    When 直接打开受保护页面
    Then 同步重定向到登录页（不发起任何请求）

  @FE-LR-S2 @manual
  Scenario: 首次进入的令牌检查
    Given 已持有访问令牌
    When 受保护布局挂载
    Then 先执行一次令牌校验，期间渲染全屏加载指示
    And 校验通过后渲染布局（侧栏 + 内容区）
    And 校验失败（含异常）时清空登录态并跳转登录页

  @FE-LR-S3 @manual
  Scenario: 周期性令牌续期
    Given 已登录停留在任意受保护页
    Then 每 60 秒自动执行一次令牌校验
    When 校验失败
    Then 清空登录态并跳转登录页

  @FE-LR-S4 @manual
  Scenario: 令牌过期后的请求侧拦截
    When 某业务接口返回未授权（401，且非登录接口）
    Then 请求中间件清空登录态并整页跳转登录页（不发提示）

Feature: 路由表与兜底
  @FE-LR-S5 @manual
  Scenario: 公开页直通
    When 访问 登录/注册/OAuth 登录/设计系统展示台 任一
    Then 不经过登录守卫直接渲染

  @FE-LR-S6 @manual
  Scenario: 根路径与未知路径兜底
    When 访问根路径、旧概览地址 /dashboard 或任意未注册路径
    Then 均重定向到应用市场 /apps
    And 侧栏高亮「应用广场」

  @FE-LR-S7 @manual
  Scenario: 业务子路由
    Given 已登录
    When 访问 应用市场/账号设置/用户/系统设置/第三方登录 任一
    Then 经统一布局的内容区渲染对应页面

Feature: 侧边栏导航（AppSider）
  @FE-LR-S8 @manual
  Scenario: 普通用户不见管理区
    Given 当前用户非管理员
    Then 只见主导航（应用广场/提示词市场/技能市场/记忆管理/团队，有可进入的子系统时另见「子系统」），无管理区

  @FE-LR-S9 @manual
  Scenario: 管理员可见管理区
    Given 当前用户是管理员
    Then 主导航下出现分隔线与管理区（插件/分类管理/组织用户/应用接入/日志事件/通知中心/审批上架/模型渠道/第三方登录，root 另见设置）

  @FE-LR-S10 @manual
  Scenario: 点击菜单导航并高亮
    When 点击「用户」菜单
    Then 跳转用户页且菜单高亮跟随

  @FE-LR-S11 @manual（已作废，编号不复活）
  Scenario: 未实现菜单项兜底回概览
    Given 概览页时代菜单项曾存在未实现路由（应用/知识库/团队/插件）
    When 现菜单项均已有路由实现（知识库/知识图谱入口收敛到团队，见 S19~S21）
    Then 本场景作废

  @FE-LR-S12 @manual
  Scenario: 用户卡信息展示
    When 查看侧栏顶部用户卡
    Then 头像取用户资料（缺省以首字母兜底）
    And 主行显示昵称（缺省用户名），副行显示邮箱（缺省用户名）

Feature: 用户卡操作
  @FE-LR-S13 @manual
  Scenario: 打开账号设置
    When 点击头像区菜单中的「设置」
    Then 跳转账号设置页

  @FE-LR-S14 @manual
  Scenario: 退出登录
    When 点击「退出登录」
    Then 清空登录态并跳转登录页

Feature: 布局级偏好切换入口（Sider 底部）
  @FE-LR-S15 @manual
  Scenario: 底部切换主题
    When 在侧栏底部主题选择器的 亮色/暗色 分组中选择一套主题预设
    Then 主题预设状态更新并写入本地存储，全站即时生效（行为规格见主题模块）

  @FE-LR-S16 @manual
  Scenario: 底部切换语言
    When 在侧栏底部选择 简体中文/English
    Then 语言状态更新并写入本地存储，界面文案与内置组件文案同步（行为规格见状态模块）

  @FE-LR-S24 @manual
  Scenario: 多套主题预设可选
    Then 亮色分组提供 经典白/米黄纸/樱花粉/护眼绿 四套，暗色分组提供 经典黑/午夜蓝/墨玉绿/暗夜紫 四套
    And 每个选项展示该主题的底色与强调色色点，当前预设高亮
    And 选中的暗色预设下，页面底色、侧栏、表格头与滚动条随该预设变化

Feature: 设计系统展示台
  @FE-LR-S17 @manual
  Scenario: 匿名查看设计系统活文档
    When 未登录访问展示台
    Then 渲染令牌色板/间距字号/组件/模板的全部演示段
    And 顶部提示控件高度、圆角与常规内边距基准值

Feature: 页面级权限（页面内自判）
  @FE-LR-S18 @auto:vitest
  Scenario: 非管理员访问管理页被重定向
    Given 普通用户已登录
    When 直接访问用户管理页
    Then 被重定向到应用市场（且不拉取数据）
```

Feature: 知识库/知识图谱入口收敛到团队
  @FE-LR-S19 @manual
  Scenario: 一级侧边栏不展示知识库与知识图谱
    Given 任意角色用户已登录（含平台管理员/root）
    Then 一级侧边栏不出现「知识库」「知识图谱」菜单项
    And 概览页已下线（原「仪表盘快捷入口」一并移除）

  @FE-LR-S20 @manual
  Scenario: 直连全局路由被重定向
    Given 任意角色用户已登录
    When 直接访问 /wiki 或 /knowledge-graph
    Then 被重定向到 /team（知识库/知识图谱仅可从团队详情分区进入）

  @FE-LR-S21 @manual
  Scenario: 团队详情分区入口不受影响
    Given 团队成员进入团队详情
    Then 「知识库」「知识图谱」分区按角色规则正常展示与访问

Feature: 二级页面隐藏一级侧边栏
  @FE-LR-S22 @manual
  Scenario: 进入团队详情及下属二级页面时隐藏一级侧边栏
    Given 已登录用户
    When 进入 /team/:id 及其下属任意页面（团队分区/内部应用/应用设计/应用对话/知识库/知识图谱/团队提示词编辑）
    Then 一级侧边栏整体不渲染（非收缩），内容区占满全宽
    And 页面自身二级导航（团队分区菜单/面包屑/返回按钮）保持可用

  @FE-LR-S23 @manual
  Scenario: 返回一级页面时侧边栏恢复展开
    When 从二级页面返回 团队列表/应用市场 等一级菜单页面
    Then 一级侧边栏恢复展开显示（收起状态不复用二级页期间的隐藏）

Feature: 工作标签栏（右侧内容区顶部）
  @FE-LR-S25 @auto:vitest
  Scenario: 打开菜单页新增标签，菜单内子路径归入同一标签
    Given 首页标签固定在第一位且不可关闭
    When 从首页进入某个菜单页
    Then 在首页标签右侧新增该菜单的标签并激活
    When 继续访问该菜单下的其它子路径
    Then 不新增标签，该标签的最后访问地址更新为新的子路径

  @FE-LR-S26 @auto:vitest
  Scenario: 多个团队的标签并存
    Given 首页标签固定在第一位
    When 先后进入团队 A 与团队 B 的页面
    Then 两个团队的标签各归入各自的标签组，分组按首次打开的先后排在一级标签之后
    And 资源标签的标题由页面回写，未回写时显示占位文案
    And 切换标签互不影响

  @FE-LR-S27 @auto:vitest
  Scenario: 分组头显示团队名，资源标签只显示资源名
    Given 打开某团队下的页面
    Then 该团队的分组头显示团队名（团队列表为空时自动拉取一次我的团队，拉不到时显示占位）
    And 团队范围的资源标签只显示资源名（对话为「应用名 · 对话」），不带团队名前缀

  @FE-LR-S28 @auto:vitest
  Scenario: 点标签回到该标签最后访问的地址
    Given 在提示词市场标签内进入了新建提示词页
    When 切到首页标签后再切回提示词市场标签
    Then 回到新建提示词页

  @FE-LR-S29 @auto:vitest
  Scenario: 关闭激活标签后激活相邻标签
    When 关闭当前激活的标签
    Then 激活其右侧最近的标签（没有则取左侧），并以替换方式导航过去
    And 被关闭的标签从标签条移除

  @FE-LR-S30 @auto:vitest
  Scenario: 标签条数量上限
    Given 标签条已满 30 个标签
    When 再打开一个新标签
    Then 挤掉最久未激活的可关闭标签，首页与当前激活标签不受影响
    And 未保存或进行中的标签不被挤掉

  @FE-LR-S31 @auto:vitest
  Scenario: 刷新页面恢复标签条
    Given 标签条上有若干标签
    When 在同一浏览器标签页内刷新
    Then 标签列表、激活标签、各标签的最后访问地址与标题原样恢复
    And 已收起的分组保持收起（收起状态只对仍然存在的分组有效）
    And 标签会话按登录用户隔离，退出登录后清空

  @FE-LR-S32 @auto:vitest
  Scenario: 切走的滚动位置切回时恢复一次
    Given 在某标签页内滚动到中部后切到其它标签
    When 切回该标签
    Then 恢复到切走前的滚动位置，且只恢复一次（标签内继续跳转回到页顶）

  @FE-LR-S33 @manual
  Scenario: 标签栏吸顶并让出高度
    Given 右侧内容区顶部渲染吸顶的标签栏
    When 页面滚动
    Then 标签栏固定在顶部，压住页面内的吸顶表头但仍低于弹层
    And 页面内按视口高度计算的面板与吸顶元素通过 CSS 变量 --moai-tabbar-h 让出标签栏高度，不出现多余滚动
    And 团队二级页与全屏分区（流程设计器/应用对话）下标签栏同样保留

  @FE-LR-S34 @auto:vitest
  Scenario: 保活名额内切走的页面保持挂载
    Given 保活上限设为 1
    When 在页面内修改状态后切到其它标签
    Then 该页面保持挂载但不可见，状态保留，不触发页面的回收回调
    When 切回该标签
    Then 页面状态原样保留

  @FE-LR-S35 @auto:vitest
  Scenario: 保活名额内被挤出的隐藏页面被回收
    Given 保活上限设为 1，某页面隐藏保活中且带未保存标记
    When 再打开另一个保活页面，该页面被挤出名额
    Then 该页面卸载并收到一次回收回调，未保存标记清零，标签本身仍留在标签条

  @FE-LR-S36 @auto:vitest
  Scenario: 未保存页面切到其它标签先确认
    Given 当前页有未保存修改且离开后不保活（如流程设计器）
    When 点击其它标签
    Then 弹出离开确认，导航被拦下
    When 选择取消
    Then 仍停留在原页面，修改保留
    When 再次点击其它标签并选择仍要离开
    Then 切换到目标标签，原页面卸载，未保存标记清零

  @FE-LR-S37 @auto:vitest
  Scenario: 关闭或刷新未保存的标签先确认
    Given 某标签的页面有未保存修改
    When 关闭或右键刷新该标签
    Then 弹出确认；确认后才执行，取消则标签与页面保持不变

  @FE-LR-S38 @auto:vitest
  Scenario: 对话页保活时切到其它标签后继续生成
    Given 保活名额内，对话页正在流式生成
    When 切到其它标签
    Then 进行中的流不中止，标签上保留「生成中」标记
    And 流在隐藏期间结束则标记随之清除
    When 切回对话标签
    Then 仍是原会话的对话视图，不重新初始化
    And 该页面被挤出名额或标签被关闭时才中止流

  @FE-LR-S39 @auto:vitest
  Scenario: 对话页在后台新建会话不替用户导航
    Given 发送首条消息后、会话创建接口返回前，用户已切到其它标签
    When 会话创建接口返回
    Then 不发起导航，用户停留的页面不变
    And 会话地址记录到对话标签上，点回该标签即到达该会话

  @FE-LR-S40 @auto:vitest
  Scenario: 二级页与全屏分区判定
    Given 访问 /team/:id 及其任意下级地址
    Then 判定为二级页（隐藏一级侧边栏），团队列表 /team 除外
    And 应用对话与流程设计器分区（可带会话段、可带结尾斜杠）判定为全屏分区，同前缀的其它分区不是

  @FE-LR-S41 @auto:vitest
  Scenario: 吸顶表头让出标签栏且不被推开
    Given 页面表格开启了吸顶表头且随窗口滚动
    Then 表头吸顶偏移等于标签栏高度，并随标签栏高度更新
    And 页面未滚动时表头停在表格顶部，不遮挡首行（表格卡片只裁切内容，不构成滚动容器）
    When 表格处在页面内部的滚动容器里，或以 flat 模式用在弹窗/抽屉中
    Then 不加标签栏偏移
    When 页面显式传入吸顶偏移
    Then 以页面传入的为准

  @FE-LR-S42 @manual
  Scenario: 标签栏高度不随标签组合变化
    Given 标签条里出现无图标的标签（未归入菜单的地址）、已收起的分组头，或标签溢出出现「更多」按钮
    Then 标签栏高度与只有带图标标签且未溢出时相同

Feature: 团队标签分组
  @FE-LR-S43 @auto:vitest
  Scenario: 团队标签按团队自动分组
    Given 已进入某团队
    When 依次打开该团队的不同分区
    Then 每个分区各成一个标签，连续排列在该团队的分组头之后
    And 分组头显示团队名，组内标签带同一分组色，不同团队各占一组互不相混
    And 一级菜单标签始终排在各分组之前

  @FE-LR-S44 @auto:vitest
  Scenario: 团队范围的资源页归入所属团队分组
    Given 当前激活标签在团队 A 的分组内
    When 打开团队 A 的应用页
    Then 应用标签紧跟在当前标签之后，标题为应用名
    When 在其它分组或一级标签下打开团队 A 的知识库
    Then 知识库标签接到团队 A 分组的末尾

  @FE-LR-S45 @auto:vitest
  Scenario: 分区下的下级页面不单独成标签
    When 访问团队提示词编辑器、智能体编辑器或插件模板库
    Then 归入所属分区的标签
    When 团队地址缺省分区或为未登记的地址段
    Then 回落到默认分区「内部应用」的标签

  @FE-LR-S46 @auto:vitest
  Scenario: 点击分组头进入或收起分组
    Given 当前激活标签不在某分组内
    When 点击该分组的分组头
    Then 进入该分组最近使用的标签（进入浏览历史）
    When 点击当前所在分组的分组头
    Then 该分组收起，切到分组右侧相邻的标签（没有则取左侧），以替换方式导航
    When 点击已收起分组的分组头
    Then 分组展开并回到该分组最近使用的标签

  @FE-LR-S47 @auto:vitest
  Scenario: 收起的分组
    Given 某分组已收起
    Then 标签条上只保留该分组的分组头，并显示组内标签数
    And 组内有进行中或未保存的标签时，分组头上显示对应圆点
    When 导航到该分组内的标签
    Then 分组自动展开
    When 右键分组头选择「展开标签组」或「收起标签组」
    Then 只改变展开状态，当前激活标签不变（收起当前所在分组时切到组外相邻标签）

  @FE-LR-S48 @auto:vitest
  Scenario: 关闭标签组
    When 点击分组头的关闭按钮，或右键选择「关闭标签组」
    Then 该分组全部标签与分组头移除；激活标签在组内时落到分组右侧相邻的标签，否则激活标签不变
    When 右键分组头选择「关闭其他标签组」
    Then 其它分组的标签全部移除，一级标签与当前分组保留
    And 分组清空后其收起状态一并清除

  @FE-LR-S49 @auto:vitest
  Scenario: 批量关闭遇到仍在生成的对话先确认
    Given 某分组内有对话标签仍在生成
    When 关闭该标签组，或执行关闭其他/全部等批量关闭
    Then 弹出确认；取消则标签不变
    When 直接关闭该对话标签自身
    Then 不拦截，页面卸载

  @FE-LR-S50 @auto:vitest
  Scenario: 右键后台标签选菜单项不切换标签
    Given 当前激活的是首页标签
    When 右键另一个标签并选择菜单项
    Then 执行对应操作，激活标签仍是首页

  @FE-LR-S51 @manual
  Scenario: 溢出下拉里的标签内容
    Given 标签条溢出，出现「更多」按钮
    When 打开溢出下拉
    Then 每项只显示文字与下拉自带的关闭按钮，不出现卡片外观或重复的关闭按钮
