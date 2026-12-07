// 团队详情及其下属二级页面（团队分区/应用设计/应用对话/知识库/知识图谱/团队提示词编辑）
// 不渲染一级侧边栏：这些页面自带二级导航与返回入口，内容区占满全宽
const SECONDARY_NAV_PATH = /^\/team\/[^/]+/
// 流程设计器 design 分区：URL 即可判定真全屏（去掉全局内边距），与 FastGPT 等编排器一致；
// 应用对话 chat 分区同为整页沉浸式布局（可带会话段 /chat/:sessionId）；流程应用的调试/配置/运行历史分区
// 与 Agent 应用分区同路径、URL 无法区分，由页面经 useShellStore 标记
const FULLSCREEN_PATH = /\/app\/[^/]+\/(design|chat)(\/[^/]+)?\/?$/

/** 是否为团队二级页面（隐藏一级侧边栏） */
export function isSecondaryNavPath(pathname: string): boolean {
  return SECONDARY_NAV_PATH.test(pathname)
}

/** 是否由地址即可判定的全屏分区（流程设计器 / 应用对话，内容区去掉全局内边距） */
export function isFullscreenPath(pathname: string): boolean {
  return FULLSCREEN_PATH.test(pathname)
}
