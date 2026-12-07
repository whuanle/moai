import { menuLabelKey, resolveMenuKey } from '@/layouts/navItems'
import { resolveTeamSection, type TeamSectionKey } from '@/router/teamSections'

/** 标签类别：menu = 一级菜单页；team = 团队分区页（从属于某团队的标签组）；其余为带资源身份的页面 */
export type TabKind = 'menu' | 'account' | 'team' | 'app' | 'chat' | 'wiki' | 'kg'

export interface TabIdentity {
  /** 标签身份：只由地址决定（菜单 key、团队分区 key 或「团队/资源」id 组合），同一身份重复打开只激活不新增 */
  key: string
  kind: TabKind
  /** 菜单/团队分区类标签的文案键；资源类标签为空串，标题由页面回写 */
  labelKey: string
  /** 固定标签（首页）：不可关闭 */
  fixed: boolean
  /** 切走后是否允许保活；画布/设计器类页面为 false（切走即卸载） */
  keepAlive: boolean
  teamId: string
  /** 所属标签组：团队范围的页面归入该团队的分组（team:<id>），其余为空串 */
  groupKey: string
}

/** 首页标签（应用广场）：固定在第一位，不可关闭 */
export const HOME_TAB_KEY = 'apps'

/** 团队分组 key：同一团队下的分区页与资源页共用 */
export const teamGroupKey = (teamId: string) => `team:${teamId}`

const ACCOUNT_LABEL_KEY = 'account.title'

const TEAM_APP_CHAT = /^\/team\/([^/]+)\/app\/([^/]+)\/chat(?:\/|$)/
const TEAM_APP = /^\/team\/([^/]+)\/app\/([^/]+)(?:\/([^/]+))?(?:\/|$)/
const TEAM_WIKI = /^\/team\/([^/]+)\/wiki\/([^/]+)(?:\/|$)/
const TEAM_KG = /^\/team\/([^/]+)\/kg\/([^/]+)(?:\/([^/]+))?(?:\/|$)/
const TEAM = /^\/team\/([^/]+)(?:\/([^/]+))?(?:\/|$)/
const ACCOUNT = /^\/account(?:\/|$)/

/** 从属于某分区的下级页面地址段（编辑器、模板库等）：归到对应分区的标签里，不单独成标签 */
const SECTION_SUB_ROUTES: Record<string, TeamSectionKey> = { prompt: 'prompts', agent: 'agents', plugin: 'plugins' }

/** 资源 id 段统一小写，避免同一资源因大小写不同被拆成两个标签；非法转义按原值处理 */
function normalizeId(value: string): string {
  try {
    return decodeURIComponent(value).toLowerCase()
  } catch {
    return value.toLowerCase()
  }
}

/** 去掉结尾斜杠，保证 /apps 与 /apps/ 解析到同一身份 */
function normalizePath(pathname: string): string {
  const path = pathname.startsWith('/') ? pathname : `/${pathname}`
  return path.length > 1 && path.endsWith('/') ? path.slice(0, -1) : path
}

/**
 * 地址 → 标签身份（纯函数，标签条的唯一归并依据）。
 * 顺序：资源页规则优先于分区/菜单规则——对话 > 应用工作台 > 知识库 > 知识图谱 > 团队分区 > 个人中心 > 菜单。
 * - 一级菜单一个标签（子路径归所属菜单）；
 * - 团队按团队分组：该团队的每个分区各成一个标签，资源页（应用/对话/知识库/图谱）也归入所属团队的分组。
 */
export function resolveTab(pathname: string): TabIdentity {
  const path = normalizePath(pathname)
  const inTeam = (teamId: string) => ({ teamId, groupKey: teamGroupKey(teamId) })

  const chat = path.match(TEAM_APP_CHAT)
  if (chat) {
    const teamId = normalizeId(chat[1])
    return { key: `team:${teamId}:app:${normalizeId(chat[2])}:chat`, kind: 'chat', labelKey: '', fixed: false, keepAlive: true, ...inTeam(teamId) }
  }

  const app = path.match(TEAM_APP)
  if (app) {
    const teamId = normalizeId(app[1])
    const appId = normalizeId(app[2])
    // 流程设计器（flowgram 画布）切走即卸载，不参与保活
    return {
      key: `team:${teamId}:app:${appId}`,
      kind: 'app',
      labelKey: '',
      fixed: false,
      keepAlive: app[3] !== 'design',
      ...inTeam(teamId),
    }
  }

  const wiki = path.match(TEAM_WIKI)
  if (wiki) {
    const teamId = normalizeId(wiki[1])
    return { key: `team:${teamId}:wiki:${normalizeId(wiki[2])}`, kind: 'wiki', labelKey: '', fixed: false, keepAlive: true, ...inTeam(teamId) }
  }

  const kg = path.match(TEAM_KG)
  if (kg) {
    const teamId = normalizeId(kg[1])
    // 图谱画布（G6）切走即卸载，不参与保活
    return {
      key: `team:${teamId}:kg:${normalizeId(kg[2])}`,
      kind: 'kg',
      labelKey: '',
      fixed: false,
      keepAlive: kg[3] !== 'canvas',
      ...inTeam(teamId),
    }
  }

  const team = path.match(TEAM)
  if (team) {
    const teamId = normalizeId(team[1])
    // 分区地址段大小写敏感，缺省或未登记的段回落到默认分区（与团队页的行为一致）
    const section = resolveTeamSection(SECTION_SUB_ROUTES[team[2]] ?? team[2])
    return { key: `team:${teamId}:${section.key}`, kind: 'team', labelKey: section.labelKey, fixed: false, keepAlive: true, ...inTeam(teamId) }
  }

  if (ACCOUNT.test(path)) {
    return { key: 'account', kind: 'account', labelKey: ACCOUNT_LABEL_KEY, fixed: false, keepAlive: true, teamId: '', groupKey: '' }
  }

  const menuKey = resolveMenuKey(path)
  if (menuKey) {
    return { key: menuKey, kind: 'menu', labelKey: menuLabelKey(menuKey), fixed: menuKey === HOME_TAB_KEY, keepAlive: true, teamId: '', groupKey: '' }
  }

  // 未归入任何菜单的受保护页面：按地址各自成标签
  return { key: `path:${path}`, kind: 'menu', labelKey: '', fixed: false, keepAlive: true, teamId: '', groupKey: '' }
}

/** 标签内完整访问地址 */
export function tabUrl(tab: { pathname: string; search: string }): string {
  return `${tab.pathname}${tab.search}`
}
