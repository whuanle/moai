import {
  AppstoreAddOutlined,
  AppstoreOutlined,
  BookOutlined,
  CloudServerOutlined,
  ClusterOutlined,
  DeploymentUnitOutlined,
  GlobalOutlined,
  KeyOutlined,
  ProfileOutlined,
  RobotOutlined,
  SettingOutlined,
  TeamOutlined,
  ThunderboltOutlined,
} from '@ant-design/icons'
import type { ReactNode } from 'react'

/** 团队分区 key：即地址段 /team/:teamId/:section */
export const teamSectionKeys = [
  'apps',
  'prompts',
  'skills',
  'agents',
  'knowledge',
  'knowledgegraph',
  'externalApps',
  'accessApps',
  'members',
  'channels',
  'plugins',
  'variables',
  'timers',
  'settings',
] as const

export type TeamSectionKey = (typeof teamSectionKeys)[number]

export interface TeamSection {
  key: TeamSectionKey
  icon: ReactNode
  /** team.* 文案键 */
  labelKey: string
  /** 仅团队 Owner/Admin 可见的管理分区 */
  adminOnly?: boolean
}

/**
 * 团队分区登记：团队页二级菜单与工作标签的团队分组共用（顺序、图标、文案、归属只在这里维护）。
 * 分区顺序：成员可见的使用分区在前，Owner/Admin 管理分区在后。
 */
export const teamSections: TeamSection[] = [
  { key: 'apps', icon: <AppstoreOutlined />, labelKey: 'team.apps' },
  { key: 'prompts', icon: <ProfileOutlined />, labelKey: 'team.prompts' },
  { key: 'skills', icon: <ThunderboltOutlined />, labelKey: 'team.skills' },
  { key: 'agents', icon: <DeploymentUnitOutlined />, labelKey: 'team.teamAgents' },
  { key: 'knowledge', icon: <BookOutlined />, labelKey: 'team.knowledge' },
  { key: 'knowledgegraph', icon: <ClusterOutlined />, labelKey: 'team.knowledgeGraph' },
  { key: 'externalApps', icon: <GlobalOutlined />, labelKey: 'team.externalApps', adminOnly: true },
  { key: 'accessApps', icon: <KeyOutlined />, labelKey: 'team.accessApps', adminOnly: true },
  { key: 'members', icon: <TeamOutlined />, labelKey: 'team.membersTitle', adminOnly: true },
  { key: 'channels', icon: <CloudServerOutlined />, labelKey: 'team.channels', adminOnly: true },
  { key: 'plugins', icon: <AppstoreAddOutlined />, labelKey: 'team.managePlugins', adminOnly: true },
  { key: 'variables', icon: <KeyOutlined />, labelKey: 'team.manageVariables', adminOnly: true },
  { key: 'timers', icon: <RobotOutlined />, labelKey: 'team.timers', adminOnly: true },
  { key: 'settings', icon: <SettingOutlined />, labelKey: 'team.settings', adminOnly: true },
]

/** 仅团队 Owner/Admin 可见的管理分区 */
export const adminOnlyTeamSections: TeamSectionKey[] = teamSections.filter((section) => section.adminOnly).map((section) => section.key)

/** 进入团队默认落在内部应用 */
export const DEFAULT_TEAM_SECTION: TeamSectionKey = 'apps'

const teamSectionByKey = new Map<string, TeamSection>(teamSections.map((section) => [section.key, section]))

/** 地址段 → 分区；缺省或未登记的段回落到默认分区 */
export function resolveTeamSection(section: string | undefined): TeamSection {
  return (section ? teamSectionByKey.get(section) : undefined) ?? teamSectionByKey.get(DEFAULT_TEAM_SECTION)!
}

/** 分区图标（供工作标签栏使用）：文案键 → 图标；未登记时返回 undefined，由调用方回落到通用图标 */
export function teamSectionIcon(labelKey: string): ReactNode | undefined {
  return teamSections.find((section) => section.labelKey === labelKey)?.icon
}
