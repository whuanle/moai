# 前端布局导航与路由（layout-routing）验证映射（TDD）

> 关联：[SDD](./sdd.md) ｜ [BDD](./bdd.md)（场景定义） ｜ [TDD](./tdd.md) ｜ [SOP](./sop.md)
> 本文只做「场景 → 验证物 → 结果」映射；场景语义见 BDD 编号，设计依据见 SDD。AppLayout/AppSider/RequireAuth/router 无直接单测，验证 = 代码走查 + 消费方单测 + dev server 实测；工作标签栏（tabIdentity / teamSections / tabs store / TabOutlet+TabBar / shellRoutes）有直接单测。

## 场景映射表

| 场景 | 验证物 | 结果（日期） |
|---|---|---|
| @FE-LR-S18 | [ui/src/pages/users/__tests__/Users.test.tsx](../../src/pages/users/__tests__/Users.test.tsx)（消费方，含「非管理员访问重定向到应用市场」用例） | PASS（2026-09-28；2026-09-01 基线 3/3） |
| @FE-LR-S25、@FE-LR-S26、@FE-LR-S28、@FE-LR-S29、@FE-LR-S32、@FE-LR-S34 ~ @FE-LR-S37、@FE-LR-S43、@FE-LR-S46 ~ @FE-LR-S50 | [ui/src/layouts/__tests__/WorkTabs.test.tsx](../../src/layouts/__tests__/WorkTabs.test.tsx)（数据路由下 TabBar + TabOutlet 集成，20 用例：标签增删/团队分组与分组头/回最后地址/滚动恢复/进行中标记/保活挂载与回收/离开·关闭·刷新确认/分组头进入·收起·展开·关闭整组/批量关闭确认/右键后台标签不切换） | PASS 20/20（2026-12-07） |
| @FE-LR-S25、@FE-LR-S30、@FE-LR-S31、@FE-LR-S44、@FE-LR-S45、@FE-LR-S48 | [ui/src/store/__tests__/tabs.test.ts](../../src/store/__tests__/tabs.test.ts)（标签 store 27 用例：归并、分组排列与收起/关闭、上限 LRU 与未保存保护、会话读写与恢复、保活名额）+ [ui/src/router/__tests__/tabIdentity.test.ts](../../src/router/__tests__/tabIdentity.test.ts)（地址 → 身份 12 用例，含分区归并与分组归属） | PASS 39/39（2026-12-07） |
| @FE-LR-S27 | WorkTabs.test.tsx「分组头显示团队名（团队列表为空时自动拉取一次）；资源标签只显示资源名」 | PASS（2026-12-07） |
| @FE-LR-S38、@FE-LR-S39 | [ui/src/pages/teams/apps/__tests__/AppChat.test.tsx](../../src/pages/teams/apps/__tests__/AppChat.test.tsx) 末两条（`<Activity>` 隐藏/显示：不断流、不重置、回收才中止；后台新建会话不导航只记地址） | PASS（2026-12-07） |
| @FE-LR-S40 | [ui/src/layouts/__tests__/shellRoutes.test.ts](../../src/layouts/__tests__/shellRoutes.test.ts)（二级页/全屏分区判定 3 用例） | PASS 3/3（2026-12-07） |
| @FE-LR-S41 | [ui/src/design-system/components/DataTable/__tests__/index.test.tsx](../../src/design-system/components/DataTable/__tests__/index.test.tsx)（10 用例，其中「吸顶表头让出工作标签栏」5 条：窗口滚动表格带偏移并随高度更新 / 卡片不构成滚动容器 / 内部滚动容器不加偏移 / flat 与显式偏移 / 未开启时透传） | PASS 10/10（2026-12-07） |
| @FE-LR-S42、@FE-LR-S51、@FE-LR-S43、@FE-LR-S44、@FE-LR-S46 ~ @FE-LR-S48 | @manual 浏览器实测（dev :4000，1440×900，浅色与深色主题）：两个团队（55 绿色组、98 青色组）各带分组头、组内标签连续且顶边为分组色，一级标签在前；应用页「BI智能分析」归入所属团队分组且标题由页面回写；点分组头 进入分组最近使用的标签 → 再点收起并切到组外相邻标签 → 再点展开回到组内；右键分组头 收起/展开/关闭 标签组；分组头 × 关闭后台分组时激活标签不变、关闭当前分组时落到组外相邻标签；收起后刷新，标签与收起状态（分组头带标签数）原样恢复；窄屏溢出下拉每项只留文字与下拉自带的关闭按钮；分组内表格页吸顶表头 `top:43px` 不遮挡首行；含收起的分组头时标签栏仍为 43px | PASS（2026-12-07） |
| @FE-LR-S41、@FE-LR-S42 | @manual 浏览器实测（dev :4000）：知识库文件列表、组织用户、日志事件三段、通知中心三段、模型渠道、审批上架、记忆管理、团队成员、环境变量的吸顶表头位移均为 0（修复前知识库文件列表表头被推开 43px、首行被盖 41px）；模型渠道页滚动后表头停在标签栏下方且命中可见；含无图标标签且溢出时标签栏仍为 43px | PASS（2026-12-07） |
| @FE-LR-S33 | @manual 浏览器实测（dev :4000，1440×900）：标签栏 43px 吸顶（z-index 800）；`DataTable` 吸顶表头 `top:43px`；组织用户/模型渠道等按视口定高的页面无多余滚动；对话页 857px、设计器画布 1440×808 满屏 | PASS（2026-12-07） |
| @FE-LR-S38、@FE-LR-S39 | @manual 浏览器实测补充（真实模型流式）：流式开始后切走 → 隐藏期间跑完、「生成中」标记消失、未被拽回、切回仍是原会话；发送后立刻切走 → 地址停在首页、点回对话标签直达会话地址 | PASS（2026-12-07） |
| @FE-LR-S36 | @manual 浏览器实测：流程设计器改动不保存 → 切标签弹确认 → 取消留在原页 → 仍要离开 → 切回后草稿已丢弃、已发布版本未变 | PASS（2026-12-07） |
| @FE-LR-S6 兜底 | @manual 浏览器实测（dev :4000）：`/`、`/dashboard`（旧概览地址）、未知路径均 Navigate /apps，侧栏高亮「应用广场」 | PASS（2026-09-28；历史走查 2026-09-01） |
| @FE-LR-S8、@FE-LR-S11 | @manual 浏览器实测（dev :4000）：主导航为 应用广场/提示词市场/技能市场/团队，无「概览」项；S11 随菜单项全部实现作废 | PASS（2026-09-28） |
| @FE-LR-S5 ~ @FE-LR-S7 | curl 路由 HTTP 200（dev server :5199，Vite SPA 回退 index.html）：/login /register /oauth_login /design-system /dashboard /account /users /settings /oauthconnect /app 共 10 路由 | PASS 10/10（2026-09-01） |
| @FE-LR-S1 ~ @FE-LR-S4 | @manual 代码走查：RequireAuth.tsx（无 token 同步 Navigate / mount 一次 + 60s 周期 / 失败清态跳转 / Spin）+ api/kiota.ts 401 拦截；认证语义见 [../../docs/auth-flow/](../../docs/auth-flow/tdd.md) | PASS（2026-09-01） |
| @FE-LR-S8 ~ @FE-LR-S17 | @manual 浏览器走查（[SOP 第 3 节](./sop.md)） | PASS（2026-09-01，见 SOP 存档） |
| @FE-LR-S22 | @manual 浏览器实测（dev :4000）：/team/1、/team/1/apps、/team/1/knowledge、/team/1/app/:id（应用设计）、/team/1/app/:id/chat（应用对话）均无一级侧边栏（展开/收起按钮 0 个），页面二级导航与返回入口正常 | PASS 5/5（2026-09-17）；2026-10-05 复核 /chat 命中 FULLSCREEN_PATH 真全屏（Content padding 0），对话页满屏无四周留白 |
| @FE-LR-S23 | @manual 浏览器实测：/team 列表与一级菜单页下一级侧边栏恢复展开（收起菜单按钮存在） | PASS（2026-09-17；2026-09-28 复核） |
| @FE-LR-S15、@FE-LR-S24 | @manual 浏览器走查 + [ui/src/design-system/theme/\_\_tests\_\_/config.test.ts](../../src/design-system/theme/__tests__/config.test.ts)（8 套预设结构/亮暗算法/默认预设/非法 key 回退） | 单测 PASS 6/6（2026-10-26）；预设切换走查待 dev server 复核 |

## 回归命令

```bash
cd ui && npx vitest run src/pages/users     # 消费方
cd ui && npx vitest run src/layouts src/store src/router src/design-system/components/DataTable src/pages/teams/apps/__tests__/AppChat.test.tsx   # 工作标签栏（6 files / 100 tests，其中 AppChat 仅末两条与标签栏相关）
cd ui && npm run test -- --run              # 全量基线：116 files / 942 tests（2026-12-07；并行满负载时偶发与本模块无关的单条用例 5s 超时，单独复跑通过）
cd ui && npm run lint && npm run typecheck  # 0 error；19 warning 为既有基线
# 路由实测：npm run dev -- --port 5199 后
# for p in /login /register /oauth_login /design-system /dashboard /apps /account /users /settings /oauthconnect; do curl -s -o /dev/null -w "%{http_code} $p\n" http://localhost:5199$p; done
```

## 覆盖率说明

- 51 个场景（S11 作废）：S18 由消费方单测自动化；S25~S32、S34~S41、S43~S50（25 个）由工作标签栏单测自动化（6 个测试文件 100 用例，其中 AppChat 文件里只有末两条、DataTable 文件里只有 5 条与标签栏相关）；S6 由 curl 实测覆盖；S22/S23/S33/S42/S51 由浏览器实测覆盖（S33、S36、S38、S39、S41、S43、S44、S46~S48 另有浏览器实测补充记录）；其余为走查型（布局/守卫组件无直接单测）。
- 标签栏单测跑在 jsdom：确认框离场动画不会结束（DOM 驻留），用例以「导航是否被撤销」断言，不断言弹窗消失；真实浏览器里弹窗正常关闭。
- SPA 回退返回 200 只证明路由可达，登录态行为仍需按 SOP 手工走查（未登录跳 /login、非管理员回 /apps；登录后落地 /apps）。
