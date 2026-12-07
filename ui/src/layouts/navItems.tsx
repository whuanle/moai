import {
  ApiOutlined,
  ApartmentOutlined,
  AppstoreAddOutlined,
  AppstoreOutlined,
  AuditOutlined,
  BellOutlined,
  CloudServerOutlined,
  ClusterOutlined,
  DatabaseOutlined,
  DeploymentUnitOutlined,
  FileSearchOutlined,
  SettingOutlined,
  ShopOutlined,
  TagsOutlined,
  TeamOutlined,
  ThunderboltOutlined,
} from '@ant-design/icons'

/** 一级侧边栏导航项：key 用于菜单高亮与标签归并，labelKey 为 nav.* 文案键，path 为入口地址 */
export interface NavItem {
  key: string
  icon: React.ReactNode
  labelKey: string
  path: string
}

export const mainNav: NavItem[] = [
  { key: 'apps', icon: <AppstoreOutlined />, labelKey: 'nav.apps', path: '/apps' },
  { key: 'promptMarket', icon: <ShopOutlined />, labelKey: 'nav.promptMarket', path: '/prompt-market' },
  { key: 'skillMarket', icon: <ThunderboltOutlined />, labelKey: 'nav.skillMarket', path: '/skill-market' },
  { key: 'memory', icon: <DatabaseOutlined />, labelKey: 'nav.memory', path: '/memory' },
  { key: 'team', icon: <TeamOutlined />, labelKey: 'nav.team', path: '/team' },
]

export const adminNav: NavItem[] = [
  { key: 'plugin', icon: <AppstoreAddOutlined />, labelKey: 'nav.plugin', path: '/plugin' },
  { key: 'classify', icon: <TagsOutlined />, labelKey: 'nav.classify', path: '/classify' },
  { key: 'adminTeams', icon: <ApartmentOutlined />, labelKey: 'nav.adminTeams', path: '/admin/teams' },
  { key: 'adminIntegrations', icon: <DeploymentUnitOutlined />, labelKey: 'nav.adminIntegrations', path: '/admin/integrations' },
  { key: 'logEvents', icon: <FileSearchOutlined />, labelKey: 'nav.logEvents', path: '/admin/loginsafety' },
  { key: 'notificationCenter', icon: <BellOutlined />, labelKey: 'nav.notificationCenter', path: '/admin/notifications' },
  { key: 'publications', icon: <AuditOutlined />, labelKey: 'nav.publications', path: '/publications' },
  { key: 'models', icon: <CloudServerOutlined />, labelKey: 'nav.channel', path: '/models' },
  { key: 'oauthconnect', icon: <ApiOutlined />, labelKey: 'nav.oauthconnect', path: '/oauthconnect' },
  { key: 'settings', icon: <SettingOutlined />, labelKey: 'nav.settings', path: '/settings' },
]

/** 子系统门户入口：后端下发可进入的子系统非空时才进主导航，不常驻 mainNav */
export const subsystemsNavItem: NavItem = {
  key: 'subsystems',
  icon: <ClusterOutlined />,
  labelKey: 'nav.subsystems',
  path: '/subsystems',
}

/** 地址精确映射到菜单 key（含历史别称地址） */
const exactPathToKey: Record<string, string> = {
  '/apps': 'apps',
  '/subsystems': 'subsystems',
  '/prompts': 'promptMarket',
  '/prompt-market': 'promptMarket',
  '/skills': 'skillMarket',
  '/skill-market': 'skillMarket',
  '/memory': 'memory',
  '/team': 'team',
  '/plugin': 'plugin',
  '/classify': 'classify',
  '/admin/teams': 'adminTeams',
  '/admin/integrations': 'adminIntegrations',
  '/admin/subsystems': 'adminIntegrations',
  '/admin/loginsafety': 'logEvents',
  '/admin/notifications': 'notificationCenter',
  '/publications': 'publications',
  '/models': 'models',
  '/oauthconnect': 'oauthconnect',
  '/settings': 'settings',
}

const allNav: NavItem[] = [...mainNav, ...adminNav, subsystemsNavItem]

const metaByKey: Record<string, NavItem> = Object.fromEntries(allNav.map((item) => [item.key, item]))

/**
 * 地址 → 一级菜单 key（侧栏高亮与标签归并共用）：
 * 精确映射优先；/prompts、/skill 前缀归组到对应市场键；
 * 再按路径段前缀归入所属菜单（如 /plugin/templates 归插件）；都未命中返回空串（不高亮）
 */
export function resolveMenuKey(pathname: string): string {
  const exact = exactPathToKey[pathname]
  if (exact) return exact
  if (pathname.startsWith('/prompts')) return 'promptMarket'
  if (pathname.startsWith('/skill')) return 'skillMarket'
  let matched = ''
  let matchedLength = -1
  for (const item of allNav) {
    if ((pathname === item.path || pathname.startsWith(`${item.path}/`)) && item.path.length > matchedLength) {
      matched = item.key
      matchedLength = item.path.length
    }
  }
  return matched
}

/** 菜单 key → 文案键；未知 key 返回空串 */
export function menuLabelKey(menuKey: string): string {
  return metaByKey[menuKey]?.labelKey ?? ''
}

/** 菜单 key → 侧栏同款图标（标签条复用）；未知 key 返回空节点 */
export function menuIcon(menuKey: string): React.ReactNode {
  return metaByKey[menuKey]?.icon ?? null
}
