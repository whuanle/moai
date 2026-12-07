# 前端布局导航与路由（layout-routing）操作手册（SOP）

> 关联：[SDD](./sdd.md) ｜ [BDD](./bdd.md)（验收场景编号） ｜ [TDD](./tdd.md)（自动化映射） ｜ [SOP](./sop.md)
> 页面内部套路见 [../../docs/components-base/sop.md](../../docs/components-base/sop.md) 与 [../../docs/components-form/sop.md](../../docs/components-form/sop.md)。

## 1. 新增业务页面（标准动作）

1. `pages/<domain>/Xxx.tsx` 写页面（用 design-system 组件）。
2. `src/router/index.tsx` children 追加 `{ path: 'xxx', element: <Xxx /> }`。
3. 需要菜单入口：在 **`src/layouts/navItems.tsx`** 的 mainNav/adminNav 加 NavItem + i18n `nav.xxx` 两个语言包 + `exactPathToKey` 映射（侧栏渲染、高亮与标签归并共用这一份）。NavItem 四要素：key / icon / labelKey（`nav.*`）/ path。**归属**：全员入口进 mainNav；管理入口进 adminNav（自动获得 isAdmin 可见性 + 分隔线）。
4. 受限页面：页面内 `isAdmin/isRoot` 判断 + `<Navigate to="/apps" replace/>`（样板 `Users.tsx`：`if (!isAdmin) return <Navigate .../>`，且 `useEffect([isAdmin])` 里仅 isAdmin 为真才拉数据——管理员身份变更后刷新即收敛；`Settings.tsx`/`OauthConnect.tsx` 同款）。菜单折叠只是体验，**接口层才是最终防线**（[@FE-LR-S18](./bdd.md#fe-lr-s18)）。
5. 标签栏适配（新页面默认已可用，按需追加）：标题回写 `useTabTitle(name)`；有未保存修改 `useTabDirty(dirty)`（自动获得标签圆点 + 离开/关闭/刷新确认）；后台任务用 `useSetTabBusy()` 置位/复位「生成中」；任务不随副作用收尾的（流、长连接）在 `useTabDisposed(fn)` 里结束——**不要**在 `useEffect` 清理里做，保活切标签时清理也会执行；初始化副作用要能重复执行（切回时会重跑）；页面里有按 `100vh` 计算高度或吸顶的元素，追加 `var(--moai-tabbar-h, 0px)`。

参照实例：`ui/src/pages/users/Users.tsx`、`ui/src/pages/oauthconnect/OauthConnect.tsx`。

## 2. 排障

| 现象 | 原因 | 处理 | 场景 |
|---|---|---|---|
| 菜单点击后回应用市场 | 目标路由未注册（走 `*` 兜底）——检查 router 与 navItems.tsx 的 `resolveMenuKey` | 补路由或暂缓 | [@FE-LR-S6](./bdd.md#fe-lr-s6) |
| 管理菜单不出现 | store userInfo.isAdmin 非 true | 重新登录/刷新用户态 | [@FE-LR-S9](./bdd.md#fe-lr-s9) |
| 退出后仍能回退访问 | 前端 Navigate 已挡；直接改 URL 会被守卫拦（无 token） | 无需处理 | [@FE-LR-S1](./bdd.md#fe-lr-s1)/[@FE-LR-S14](./bdd.md#fe-lr-s14) |
| 页面空白全屏加载不消失 | checkToken 未返回 | 查 refresh_token 是否有效、后端刷新接口可达 | [@FE-LR-S2](./bdd.md#fe-lr-s2) |
| 60 秒被踢出 | 周期 checkToken 失败（刷新失败） | 看 Network 面板 refresh_token 响应 | [@FE-LR-S3](./bdd.md#fe-lr-s3) |
| 主题/语言选择不记忆 | localStorage 键 `moai-web-theme` / `moai-web-locale` | 清缓存或查 store 动作 | [@FE-LR-S15](./bdd.md#fe-lr-s15)/[@FE-LR-S16](./bdd.md#fe-lr-s16) |
| 点菜单出现两个同名标签 | 新页面的路径没归到已有菜单 key（走了 `path:<地址>` 兜底） | 在 navItems.tsx 补 `exactPathToKey` 或前缀映射 | [@FE-LR-S25](./bdd.md#fe-lr-s25) |
| 资源标签标题是「应用 #xxx」占位 | 页面没有回写标题或数据未返回 | 页面里调用 `useTabTitle(名称)` | [@FE-LR-S26](./bdd.md#fe-lr-s26) |
| 分组头显示「团队 #123」 | 「我的团队」列表为空且拉取失败 | 刷新页面重试；不影响标签功能 | [@FE-LR-S27](./bdd.md#fe-lr-s27) |
| 团队的分区标签太多占满标签条 | 团队每个分区各成一个标签（按团队分组展示） | 点分组头收起该组，或点分组头的 × 关闭整组；上限 30 个，未保存/进行中的不会被挤掉 | [@FE-LR-S43](./bdd.md#fe-lr-s43)/[@FE-LR-S46](./bdd.md#fe-lr-s46)/[@FE-LR-S48](./bdd.md#fe-lr-s48) |
| 点分组头后当前页面切走了 | 点的是「当前所在分组」的分组头 = 收起并切到组外相邻标签 | 再点一次分组头展开并回到组内；进入其它分组点它的分组头 | [@FE-LR-S46](./bdd.md#fe-lr-s46) |
| 刷新后标签条没了/只剩当前页 | sessionStorage 按用户隔离，退出登录会清空；存储被清理 | 属预期；检查是否被登出过 | [@FE-LR-S31](./bdd.md#fe-lr-s31) |
| 切回页面表单内容丢了 | 保活上限为 0（默认纯导航），切走即卸载 | 标签栏「更多」里调高保活上限；重页面（设计器/画布）不参与 | [@FE-LR-S34](./bdd.md#fe-lr-s34) |
| 开着弹窗时切不走标签 | 弹窗遮罩挡住了标签栏 | 先关弹窗，或用键盘/浏览器后退（会触发未保存确认） | — |
| 切到别的标签后被拽回对话页 | 页面在异步回调里直接导航 | 按「标签栏适配」第 5 条：先确认地址栏仍在自己的路径上 | [@FE-LR-S39](./bdd.md#fe-lr-s39) |
| 开发时标签条错乱、标签被清空 | 改 `store/tabs.ts` 触发热更新，新旧 store 实例并存 | 刷新页面；线上无此问题 | — |
| 表格首行被表头盖住半截 | 表头吸顶偏移被按非窗口的滚动容器计算（卡片 overflow hidden、内部滚动面板、弹窗） | 用 design-system 的 `DataTable`（卡片 overflow clip，自动判断是否随窗口滚动）；自行实现吸顶时先确认最近的滚动容器是窗口 | [@FE-LR-S41](./bdd.md#fe-lr-s41) |
| 页面内自己写的吸顶元素被标签栏盖住一半 | 没让出标签栏高度 | 吸顶 `top` 追加 `var(--moai-tabbar-h, 0px)` | [@FE-LR-S33](./bdd.md#fe-lr-s33) |

## 3. 验收流程（改路由/布局后）

1. 自动化：跑 [TDD 回归命令](./tdd.md)（消费方用例 + 全量 + lint/typecheck + 路由 curl）。
2. 手工走查（`npm run dev`）：
   - 未登录直接开 `/users` → 跳 `/login`；登录后落地 `/apps`；登录普通用户开 `/users` → 跳 `/apps`（[@FE-LR-S1](./bdd.md#fe-lr-s1)/[@FE-LR-S18](./bdd.md#fe-lr-s18)）；
   - 普通用户侧栏无管理区；admin/root 出现管理区（[@FE-LR-S8](./bdd.md#fe-lr-s8)/[@FE-LR-S9](./bdd.md#fe-lr-s9)）；
   - 用户卡：设置 → `/account`；退出 → `/login`（[@FE-LR-S13](./bdd.md#fe-lr-s13)/[@FE-LR-S14](./bdd.md#fe-lr-s14)）；
   - 底部切 暗色/English → 全站即时生效，刷新保持（[@FE-LR-S15](./bdd.md#fe-lr-s15)/[@FE-LR-S16](./bdd.md#fe-lr-s16)）；
   - `/design-system` 匿名可访问且各演示段正常（[@FE-LR-S17](./bdd.md#fe-lr-s17)）。
3. 工作标签栏（登录后）：
   - 点侧栏菜单逐个新增标签、同一菜单内跳转不新增；点标签回到最后访问地址；关激活标签落到相邻标签；刷新后标签条原样恢复（[@FE-LR-S25](./bdd.md#fe-lr-s25)/[@FE-LR-S28](./bdd.md#fe-lr-s28)~[@FE-LR-S31](./bdd.md#fe-lr-s31)）；
   - 团队标签分组：进团队 A 点多个分区 → 各成一个标签、排在「团队 A」分组头之后并带同一分组色；再进团队 B → 另起一组，一级标签仍在前；打开一个应用 → 应用标签落在所属团队分组内；点后台分组的分组头 → 进入该组最近使用的标签，再点 → 收起并切到组外，再点 → 展开回到组内；右键分组头 收起/展开/关闭；分组头 × 关闭整组；收起后刷新状态保持；窄屏溢出下拉只显示文字（[@FE-LR-S43](./bdd.md#fe-lr-s43)~[@FE-LR-S51](./bdd.md#fe-lr-s51)）；
   - 长列表页滚动：标签栏吸顶、表头吸顶在标签栏下方；组织用户、应用接入、通知中心等按视口定高的页面无多余滚动；对话与流程设计器满屏无溢出（[@FE-LR-S33](./bdd.md#fe-lr-s33)）；
   - 标签栏「更多」把保活上限调到 3：切走再切回，列表筛选与分页保留；弹窗里未提交的输入会丢（已知限制）；
   - 对话页发送后立刻切到别的标签：生成继续、标签有「生成中」圆点、用户不被拽回；切回仍在原会话（[@FE-LR-S38](./bdd.md#fe-lr-s38)/[@FE-LR-S39](./bdd.md#fe-lr-s39)）；
   - 流程设计器里改动一处（不保存）后点其它标签：弹出「有未保存的修改」，取消留在原页、仍要离开才切走，切回后草稿已丢弃（[@FE-LR-S36](./bdd.md#fe-lr-s36)）。

## 4. 历史验收存档（L3 证据，保留原始记录）

- **2026-09-01 交付验收（轮 16，as-built）**：路由 9 项 curl 全 200（Vite dev 实测）；消费方 `npx vitest run src/pages/users` 1 file / 3 tests；全量 13 files / 42 tests；lint 0 error / 0 warning。pathToKey/路由表对照复核，**更正既有 T5 的「pathToKey 缺键」误记**：pathToKey 实际包含 /app /wiki /team /plugin 四键（AppSider.tsx:44-53），缺的是路由表项——点击后 pathname 落 `*` 兜底回 /dashboard，高亮回「概览」。发现并记录：frontend-conventions 的 AppHeader 描述与现状不符、/design-system 为公开路由（见 [SDD 已知问题](./sdd.md)）。
- **2026-09-01 文档标准重构回归**：10 路由 curl 复测全 200（含 /app）；消费方 3/3 复测通过。
- **2026-09-28 概览页下线回归**：删除概览页与侧边栏「概览」菜单项，index/* 兜底与页面级权限重定向改指 `/apps`，`/dashboard` 保留重定向兜底；浏览器实测登录落地 `/apps`、侧边栏自「应用广场」起、旧地址重定向正常；消费方与相关重定向用例随全量测试通过（S11 随菜单项全部实现作废）。
- **2026-12-07 工作标签栏回归**：浏览器实测（dev :4000，1440×900）——标签增删/跨团队前缀/点标签回最后地址/刷新恢复；标签栏 43px 吸顶、`DataTable` 吸顶表头 `top:43px`、组织用户等页面无多余滚动、对话页 857px/设计器画布 808px 满屏无溢出；保活上限 3：Vditor 编辑器切走销毁、切回重建且内容保留可继续编辑，弹窗无残留（内部临时输入会丢）；对话页流式开始后切走→隐藏期间跑完、标记消失、未被拽回、切回仍是原会话；发送后立刻切走→地址停在首页、会话地址记到标签；设计器未保存拦截 取消/仍要离开 全流程、已发布流程未改动。实测中发现并修复 4 个缺陷（标签栏高度变量测不到、团队名前缀丢失、全屏判定正则漏了结尾斜杠、隐藏页面的会话导航把用户拽回）。
- **2026-12-07 吸顶表头回归修复**：用户反馈知识库文件列表布局错乱。根因是 `DataTable` 卡片的 `overflow: hidden` 使卡片成为吸顶参照容器，给表头加的标签栏吸顶偏移被按卡片计算，页面未滚动时表头被往下推 43px、盖住首行 41px（约 24 个开启 `sticky` 的页面同受影响，首轮实测只核对了偏移值、没核对遮挡，漏检）。修复：卡片改 `overflow: clip` + 挂载后检测最近的滚动容器是否为窗口（否则不加偏移）；顺带修掉无图标标签把标签栏撑高 3px 的问题。复测见 [TDD](./tdd.md) @FE-LR-S41/S42 行。
- **2026-12-07 团队标签分组**：用户反馈「团队所有菜单只占一个标签不好用」，改为团队下每个分区各成一个标签并按团队自动分组。实测（dev :4000，1440×900）见 [TDD](./tdd.md) @FE-LR-S43~S48 行，浅色/深色主题各看一次。过程中修掉的问题：① antd `Tabs` 的 `items[].style` 对标签节点不生效，分组色挂不上去 → 标签外观改为由标签内容自绘；② 重写标签 store 时直接进入首页会插入两个首页标签（单测发现）；③ 右键菜单项的点击冒泡到标签节点，分组头「收起」后立即被当成点击展开（顺带修掉右键后台标签会切过去的旧问题）；④ 热更新期间带缺陷的中间态把重复首页写进了会话存储 → 会话恢复按身份去重。

## 5. 变更记录

| 日期 | 变更 |
|---|---|
| 2026-09-01 | 初版（轮 16，as-built）；同日按 [DOC-STANDARD](../../../docs/DOC-STANDARD.md) 重构：场景编号化（FE-LR-S1~S18）、四件互链、职责瘦身 |
| 2026-09-28 | 概览页下线：首页改 `/apps`，S6/S7/S8/S9/S18/S23 按现状修订、S11 作废，Sider 与路由表描述同步 as-built |
| 2026-12-07 | 工作标签栏：S25~S40；导航项收敛到 navItems.tsx（SOP 第 1 节第 3 步改写）、新增「标签栏适配」第 5 步与排障行 |
| 2026-12-07 | 吸顶表头回归修复：S41/S42；`DataTable` 卡片改 overflow clip 并按最近滚动容器决定吸顶偏移 |
| 2026-12-07 | 团队标签分组：S43~S51，S26/S27/S30/S31 按分组修订；团队分区收敛到 router/teamSections.tsx，标签外观改由标签内容自绘，上限 15→30；新增验收步骤与排障行 |
