# 前端布局导航与路由（layout-routing）设计规格（SDD）

> 关联：[SDD](./sdd.md) ｜ [BDD](./bdd.md) ｜ [TDD](./tdd.md) ｜ [SOP](./sop.md) ｜ 上游：[../../docs/auth-flow/sdd.md](../../docs/auth-flow/sdd.md)（认证守卫与 checkToken）、[../../docs/store-i18n/sdd.md](../../docs/store-i18n/sdd.md)（用户态与偏好持久化） ｜ 下游：[../../docs/components-base/sdd.md](../../docs/components-base/sdd.md)、[../../docs/components-form/sdd.md](../../docs/components-form/sdd.md)（页面构成） ｜ 证据：[路由 curl 实测](./tdd.md)、[消费方单测](../../src/pages/users/__tests__/Users.test.tsx)
> 规范：[DOC-STANDARD](../../../docs/DOC-STANDARD.md)。行为场景见 BDD（@FE-LR-Sxx），本文不重复。

## 目标

应用骨架：路由表（公开页 + 受保护布局）、RequireAuth 登录守卫、AppLayout/AppSider 导航壳、`/design-system` 展示台。挂载链：`main.tsx`（StrictMode → AppProviders）→ `App.tsx`（RouterProvider）→ 路由表。

## 路由表（`ui/src/router/index.tsx`，react-router v7 createBrowserRouter）

| 路径 | 组件 | 守卫 | 说明 |
|---|---|---|---|
| /login、/register、/oauth_login、/design-system | 对应页 | 无 | 公开页；design-system 为设计系统活文档 |
| / | RequireAuth→AppLayout | 登录态 + 60s 周期 checkToken | 子路由经 TabOutlet 按工作标签渲染 |
| ├ index、* | Navigate /apps | | 兜底重定向（replace） |
| ├ /dashboard | Navigate /apps | | 概览页已下线（2026-09-28），旧地址兜底 |
| ├ /apps、/prompt-market、/skill-market、/account | 对应页 | | 全员 |
| ├ /users、/settings、/oauthconnect 等 | 对应页 | 页面内再判 isAdmin/isRoot（非管理员 Navigate 回 /apps） | 管理员 |

约定（router 注释）：新业务页追加在 children；页面级权限在页面内 `isAdmin/isRoot` 判断 + Navigate 兜底，**接口层才是最终防线**。

## AppLayout / AppSider

- 双栏：外层 Layout(minHeight:100vh) → AppSider + 内层 [标签栏(TabBar) + Content(TabOutlet)]。
- **真全屏分区去全局内边距**：地址判定集中在 `layouts/shellRoutes.ts`——`isFullscreenPath`（`/\/app\/[^/]+\/(design|chat)(\/[^/]+)?\/?$/`，流程设计器 design 分区与应用对话 chat 分区（可带会话段）均为整页沉浸布局）命中时 Content `padding:0`；流程应用的调试/配置/运行历史分区与 Agent 应用分区同路径、URL 无法区分，由页面经 `useShellStore.fullscreen` 标记补充。
- **二级页面隐藏一级侧边栏**：同文件的 `isSecondaryNavPath`（`/^\/team\/[^/]+/`，团队详情及其下属应用设计/应用对话/知识库/知识图谱/团队提示词编辑等）命中时不渲染 AppSider，内容区全宽；这些页面自带二级导航与返回入口（分区菜单/面包屑/返回按钮）。返回一级页面时 AppSider 重新挂载、恢复展开（[@FE-LR-S22](./bdd.md#fe-lr-s22)/[@FE-LR-S23](./bdd.md#fe-lr-s23)）。
- Sider 五区（上→下）：品牌区（logo 28×28 + 系统名）；用户卡（Dropdown click 触发：Avatar 34（avatar 缺省首字母/U 兜底）+ 主行 `nickName ?? userName` + 副行 `email ?? userName`；菜单「设置」→/account、divider、「退出登录」→clearUserInfo + /login）；主导航（flex:1 滚动；mainNav = 应用广场/提示词市场/技能市场/记忆管理/团队，另有子系统入口按「可见子系统数 > 0」插入；概览项已随页面下线移除）；管理导航（**仅 `userInfo?.isAdmin === true`** 渲染 divider + adminNav，其中设置仅 root 可见，普通用户完全不可见）；底部双 Select（主题 light/dark 与语言 zh-CN/en-US，行为归属 [../theme/sdd.md](../theme/sdd.md) 与 [../../docs/store-i18n/sdd.md](../../docs/store-i18n/sdd.md)）。
- Sider 本体：width 232、theme 跟随明暗、sticky top:0 height:100vh、右边框按明暗切 `rgba(255,255,255,.08)` / `rgba(16,24,40,.08)`。
- 导航项与菜单键：**单一来源 `layouts/navItems.tsx`**（`mainNav`/`adminNav`/`subsystemsNavItem` + `resolveMenuKey`/`menuLabelKey`/`menuIcon`），侧栏渲染、高亮与标签身份共用。选中态：`resolveMenuKey` 精确映射 → `/prompts`、`/skill` 前缀归组到对应市场键 → 最长路径前缀；未命中不高亮任何菜单项。
- 菜单文案走 `nav.*` i18n 键（apps 应用广场 / promptMarket 提示词市场 / skillMarket 技能市场 / memory 记忆管理 / team 团队 / subsystems 子系统 / plugin 插件 / classify 分类管理 / adminTeams 组织用户 / adminIntegrations 应用接入 / logEvents 日志事件 / notificationCenter 通知中心 / publications 审批上架 / channel 模型渠道 / oauthconnect 第三方登录 / settings 设置；`nav.overview` 已随概览下线删除）。

## 工作标签栏（右侧内容区顶部，2026-12）

一个菜单一个标签、一个团队分区一个标签、一个资源一个标签；团队范围的标签自动归入该团队的标签组。标签条只是一份元数据，页面实例由出口按保活名额管理（行为见 BDD @FE-LR-S25~S51）。

| 文件 | 职责 |
|---|---|
| `router/teamSections.tsx` | 团队分区登记（key / 图标 / 文案 / 管理分区）：团队页二级菜单与标签身份共用同一份顺序与文案 |
| `router/tabIdentity.ts` | 地址 → 标签身份（纯函数 `resolveTab`）：资源规则优先（对话 > 应用 > 知识库 > 图谱 > 团队分区 > 个人中心）再菜单规则；团队范围的身份带 `groupKey`（`team:<id>`）；design/canvas 分区 `keepAlive:false` |
| `store/tabs.ts` | 标签列表/激活项/收起的分组/保活上限 zustand store：`open`/`close*`/`closeGroup`/`closeOtherGroups`/`clickGroup`/`collapseGroup`/`expandGroup`/`setFlag`/`reload`；上限 30（LRU 挤出可关闭标签，未保存/进行中的不受影响）；会话写 sessionStorage（按用户隔离，登出清空）；`selectWarmKeys`/`isTabResident` |
| `layouts/TabOutlet.tsx` | 替代 `<Outlet/>`：按标签 key 缓存页面元素；激活页 + 保活名额内的页用 `<Activity mode="hidden">` 保持挂载，其余切走即卸载；滚动位置记取；回收页面时清标记并通知 `disposeTab` |
| `layouts/components/TabBar.tsx` | 只借用 antd `Tabs` 的行为（激活、溢出滚动、键盘、溢出下拉），卡片外观由标签内容自绘：中键关闭、右键菜单（刷新/关闭/关闭标签组/关闭左右/其他/全部）、分组头（团队名、标签数、关闭）、更多菜单（保活上限 0/3/5/8）、未保存/进行中圆点 |
| `layouts/TabLeaveGuard.tsx` | `useBlocker` 离开拦截：激活标签未保存且离开后不保活时，切标签/前进后退先确认 |
| `layouts/tabContext.ts` | `TabInfoContext`（key + 刷新序号）、`useTabKey`、`useTabDisposed`（真正卸载才回调） |
| `layouts/useTabMeta.ts` | 页面回写：`useTabTitle` / `useTabDirty` / `useSetTabBusy` |

关键决策：
1. **身份只由地址决定**：不引入「当前团队」全局态，多团队的资源标签靠 URL 里的 teamId 天然区分；浏览器地址 = 激活标签的最后地址，后退/前进原生映射到标签（关闭的标签可被后退重新打开）。
2. **内存**：标签条最多 30 条，默认保活上限 0（纯导航，仅激活页挂载）；开启保活后暖页按最近使用 LRU 淘汰，画布/设计器类页面不参与。
3. **保活语义**：`<Activity mode="hidden">` 会清理副作用、切回时重新执行，页面状态保留。页面侧约定——初始化类副作用须能重复执行（对话页用 `initedAppRef` 跳过重置）；后台任务收尾挂 `useTabDisposed`（隐藏状态下被回收不会再触发副作用清理）；「进行中」用 `useSetTabBusy` 由任务直接写（隐藏期间副作用不执行）；异步流程收尾要改地址时先确认地址栏仍在自己的路径上（对话页 `syncSessionUrl`，否则替用户导航把人拽回）。
4. **标签栏高度**：实测写入 CSS 变量 `--moai-tabbar-h`（当前 43px，与标签组合、是否溢出无关）与 `useShellStore.tabBarHeight`；页面内按视口高度计算的面板追加 `- var(--moai-tabbar-h, 0px)`。
5. **吸顶表头**（[@FE-LR-S41](./bdd.md#fe-lr-s41)）：`DataTable` 开启 `sticky` 且表格随窗口滚动时自动带 `offsetHeader = 标签栏高度`。表头相对「最近的滚动容器」吸顶，所以：卡片用 `overflow: clip` 而非 `hidden`（只裁切圆角、不构成滚动容器，否则偏移被按卡片计算，未滚动时表头就被往下推盖住表体）；表格处在页面内部的滚动容器或弹窗/抽屉里、或 `flat` 模式时不加偏移（挂载后向上检测最近的滚动容器）；页面显式传入 `offsetHeader` 时以页面为准。
6. **团队标签分组**（[@FE-LR-S43](./bdd.md#fe-lr-s43)~[@FE-LR-S48](./bdd.md#fe-lr-s48)）：分组是身份的一部分（`groupKey`，由地址里的 teamId 决定），不另设状态。同组标签在列表里保持连续：新标签接在该组末尾（与当前激活标签同组时紧跟其后），新分组追加在末尾，所以一级标签始终在前、各分组按首次打开的先后排列。分组头不是标签，只是标签条上的一个占位项（key 前缀 `group:`）；分组色按分组 key 散列取自主题预设色板（同组恒定，只作辅助识别）。收起只影响标签条的显示（标签、保活与回收不变），但激活标签必须可见——收起当前所在分组时切到组外相邻标签，导航到已收起分组里的标签时自动展开。关闭整组与批量关闭遇到仍在生成的对话先确认，直接关某个标签不拦。
7. **标签外观自绘**：antd `Tabs` 不支持给单个标签挂样式（`items[].style` 不生效），所以 `.ant-tabs-tab` 只做布局与溢出测量，背景/边框/圆角/关闭按钮都画在标签内容节点上（分组色以 CSS 变量逐标签内联指定）；溢出下拉复用同一份内容节点，由 `.ant-tabs-dropdown` 作用域的规则还原成纯文字。标签高度固定 38px。右键菜单在 React 树上挂在标签节点内部，菜单项的点击须截断冒泡，否则会被当成点了标签（[@FE-LR-S50](./bdd.md#fe-lr-s50)）。

## 守卫链

`RequireAuth.tsx`（`TOKEN_CHECK_INTERVAL = 60_000`，认证语义见上游 [../../docs/auth-flow/sdd.md](../../docs/auth-flow/sdd.md)）：

1. 无 accessToken（store）→ 同步 `<Navigate to="/login" replace/>`（不发请求）；
2. 挂载执行一次 checkToken（异常按失败计）：失败 → clearUserInfo + replace 跳 /login（active 标志防卸载后 setState）；成功 → 放行 children；
3. 每 60 秒 setInterval 重复 checkToken；
4. 检查期间渲染全屏 Spin(large)；cleanup 清 interval 并置 active=false。

请求侧拦截在 `api/kiota.ts` 中间件：401 且非 login 接口 → 清态跳 /login（不发 toast）。

## /design-system 展示台

公开路由（不在 RequireAuth 内），设计系统可视化活文档：顶部 Alert（控件高度 36/圆角 8/内边距 16）+ Section 演示——色彩令牌、间距/字号、按钮、表单控件、Tag/Badge、StatCard、主题切换、QueryBar、FormPage（含校验）、DataTable（mock + toolbar + onRefresh + 分页）、Feedback（message/notification/modal + Popconfirm）、Chat、五种页面模板。

## 已知问题（as-built，未改代码）

1. ~~规划中的 /app /wiki /team /plugin 无路由实现~~：已过时——/team、/plugin 均已实现，/wiki、/knowledge-graph 收敛重定向到 /team（[@FE-LR-S19~S21](./bdd.md)）；`*` 兜底现落 /apps（2026-09-28 概览下线同步修订）。
2. 页面级权限靠页面自判（Navigate），菜单仅按 isAdmin 折叠——root 专属菜单项（settings 对 root）无区分。
3. [frontend-conventions.md](../frontend-conventions.md) 与现状不符：目录结构写有 `layouts/components/AppHeader.tsx` 但实际不存在；「主题切换入口统一放 AppHeader（Switch）」与现状不符（现为 Sider 底部 Select，用户菜单/语言切换也在 Sider）。行为以代码为准。
4. `/design-system` 为**无鉴权公开路由**，演示页含 mock 数据与大量硬编码中文演示文案（仅 Alert/部分提示走 t()）；不希望对外暴露需在网关或路由层处理。
5. i18n 中 `nav.chat`（全量 AI）/`nav.model`（模型）/`nav.admin`（管理）键存在但当前菜单未使用。
6. 保活下的弹层：切走时 React 会卸载隐藏页面里的 portal 内容（Modal/Drawer 的内部临时输入会丢，页面级状态保留、无残留遮罩）；带遮罩的弹窗开着时鼠标无法点标签，只有键盘/前进后退/程序化导航会触发。接受为已知限制，不单独设场景。
7. 保活只对按本文「页面侧约定」接入的页面完整生效：普通页面切回时副作用重新执行（数据会重拉），初始化时自行重置本地状态的页面会丢失那部分状态；目前只有对话页做了适配，设计器/画布不参与保活。新页面若有后台任务或「挂载即重置」的副作用，按 [SOP 第 1 节](./sop.md) 接入。
8. 开发期修改 `store/tabs.ts` 会触发 Vite 热更新，新旧两份 store 实例并存，标签条可能表现异常（如标签被清空重建）——刷新页面即可，线上构建不存在此问题（模块单例）。
