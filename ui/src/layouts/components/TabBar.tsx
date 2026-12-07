import {
  AppstoreOutlined,
  BookOutlined,
  CloseCircleOutlined,
  CloseOutlined,
  ClusterOutlined,
  DownOutlined,
  FolderOpenOutlined,
  FolderOutlined,
  MessageOutlined,
  MinusOutlined,
  ReloadOutlined,
  TeamOutlined,
  UserOutlined,
  VerticalLeftOutlined,
  VerticalRightOutlined,
} from '@ant-design/icons'
import { App, Button, Dropdown, Tabs, Tooltip, theme as antdTheme } from 'antd'
import type { MenuProps, TabsProps } from 'antd'
import type { TFunction } from 'i18next'
import { useEffect, useRef, type CSSProperties, type MouseEvent as ReactMouseEvent, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { useNavigate } from 'react-router'
import { TabLeaveGuard } from '@/layouts/TabLeaveGuard'
import { menuIcon } from '@/layouts/navItems'
import { teamSectionIcon } from '@/router/teamSections'
import { tabUrl } from '@/router/tabIdentity'
import { getMyTeams } from '@/api/team'
import { useAppStore } from '@/store/app'
import { useTabStore, type GroupSwitch, type TabItem } from '@/store/tabs'
import './TabBar.css'

type CloseAction = 'closeOthers' | 'closeLeft' | 'closeRight' | 'closeAll'
type MenuClickInfo = Parameters<NonNullable<MenuProps['onClick']>>[0]

/** 保活上限的可选项 */
const KEEP_ALIVE_OPTIONS = [0, 3, 5, 8]

/** 资源类标签的类别图标（菜单类沿用侧栏图标，团队分区类取分区登记里的图标） */
const KIND_ICONS: Record<string, ReactNode> = {
  account: <UserOutlined />,
  app: <AppstoreOutlined />,
  chat: <MessageOutlined />,
  wiki: <BookOutlined />,
  kg: <ClusterOutlined />,
}

/** 分组头在标签条上的 key 前缀：它不是标签，只占一个位置，用来标识一组标签并提供整组的收起/关闭 */
const GROUP_KEY_PREFIX = 'group:'
const isGroupChip = (key: string) => key.startsWith(GROUP_KEY_PREFIX)

/** 分组可选色相（主题预设色板）：按分组 key 散列取色，同一分组始终同色 */
const GROUP_HUES = ['blue', 'purple', 'cyan', 'magenta', 'gold', 'green', 'geekblue', 'orange', 'lime', 'volcano'] as const
type ThemeToken = ReturnType<typeof antdTheme.useToken>['token']

function groupColor(groupKey: string, token: ThemeToken): string {
  let hash = 0
  for (const char of groupKey) hash = (hash * 31 + char.charCodeAt(0)) % 1000003
  return token[`${GROUP_HUES[hash % GROUP_HUES.length]}6`]
}

/** 某关闭动作会移除的可关闭标签（与 store 的移除规则一致，供确认与菜单禁用态使用） */
function closingTargets(action: CloseAction, anchorKey: string, tabs: TabItem[]): TabItem[] {
  const anchorIndex = tabs.findIndex((tab) => tab.key === anchorKey)
  return tabs.filter((tab, index) => {
    if (tab.fixed) return false
    if (action === 'closeOthers') return tab.key !== anchorKey
    if (action === 'closeLeft') return index < anchorIndex
    if (action === 'closeRight') return index > anchorIndex
    return true
  })
}

/** 标签显示标题：菜单/团队分区取文案；资源页取页面回写的名称，未就绪时用占位 */
function displayTitle(tab: TabItem, t: TFunction): string {
  if (tab.labelKey) return t(tab.labelKey)
  if (tab.title) {
    return tab.kind === 'chat' ? `${tab.title} · ${t('tabs.suffixChat')}` : tab.title
  }
  const lastSegment = tab.key.split(':').pop() ?? ''
  return t(`tabs.placeholder.${tab.kind}`, { id: lastSegment.slice(0, 12) })
}

/** 标签内容自带的关闭按钮：卡片外观由标签内容自己画，关闭按钮要落在卡片里（antd 自带的在卡片之外，已隐藏） */
function TabCloseButton({ label, onClick }: { label: string; onClick: () => void }) {
  return (
    <button
      type="button"
      className="moai-tab-close"
      aria-label={label}
      onClick={(event) => {
        // 点击不冒泡到标签本身（会被当成点了标签）
        event.stopPropagation()
        onClick()
      }}
    >
      <CloseOutlined />
    </button>
  )
}

/**
 * 工作标签栏：右侧内容区顶部的页面标签条。
 * antd Tabs 只提供行为（激活、溢出滚动、键盘与溢出下拉）；卡片外观由标签内容自己画（见 TabBar.css）——
 * antd 不支持给单个标签挂样式，而分组色需要逐标签指定。
 * - 一个菜单一个标签、一个团队分区一个标签、一个资源一个标签，同一身份重复打开只激活（归并规则见 router/tabIdentity）；
 * - 团队范围的标签自动归入该团队的标签组：组前是分组头（团队名），组内标签连续排列并带分组色；
 *   点分组头进入/收起该组，分组头的 × 关闭整组；
 * - 点标签回到该标签最后访问的地址；关闭当前标签后激活右侧相邻标签并 replace 过去；
 * - 右键菜单：刷新 / 关闭 / 关闭左侧 / 关闭右侧 / 关闭其他 / 全部关闭（分组内另有关闭标签组）；
 * - 标签条本身只是一份元数据，内存占用与标签数无关（页面实例由 TabOutlet 按保活名额管理）。
 */
export function TabBar() {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const { modal } = App.useApp()
  const { token } = antdTheme.useToken()
  const tabs = useTabStore((state) => state.tabs)
  const activeKey = useTabStore((state) => state.activeKey)
  const collapsedGroups = useTabStore((state) => state.collapsedGroups)
  const keepAliveLimit = useTabStore((state) => state.keepAliveLimit)

  const myTeams = useAppStore((state) => state.myTeams)
  const setMyTeams = useAppStore((state) => state.setMyTeams)
  // 分组头显示团队名：取「我的团队」列表，为空时拉一次。
  // 「已请求」用 ref 记：若用 state 会让本副作用的清理函数在请求返回前执行，结果被丢弃
  const teamsRequestedRef = useRef(false)
  const needTeamNames = tabs.some((tab) => tab.groupKey !== '')
  useEffect(() => {
    if (!needTeamNames || teamsRequestedRef.current || myTeams.length > 0) return
    teamsRequestedRef.current = true
    getMyTeams()
      .then((list) => setMyTeams(list))
      .catch(() => {
        // 拉不到团队名时分组头只显示占位，不作为错误提示
      })
  }, [needTeamNames, myTeams.length, setMyTeams])
  const teamNameOf = (teamId: string) => (teamId ? myTeams.find((team) => String(team.teamId) === teamId)?.name ?? undefined : undefined)

  const tabByKey = (key: string) => useTabStore.getState().tabs.find((item) => item.key === key)

  const activate = (key: string) => {
    if (key === activeKey) return
    const tab = tabByKey(key)
    if (tab) navigate(tabUrl(tab))
  }

  /** 关闭后若激活标签发生变化则 replace 过去，避免历史里留下已关闭标签的死条目 */
  const applyCloseResult = (nextKey: string | null) => {
    if (!nextKey) return
    const next = tabByKey(nextKey)
    if (next) navigate(tabUrl(next), { replace: true })
  }

  /** 分组头的点击结果：进入分组按普通导航入历史，收起离开按替换 */
  const applyGroupSwitch = (result: GroupSwitch | null) => {
    if (!result) return
    const tab = tabByKey(result.key)
    if (tab) navigate(tabUrl(tab), { replace: result.replace })
  }

  /**
   * 关闭类动作前的确认：有未保存修改 → 确认。
   * 整组/批量关闭时还有对话在生成 → 也确认（会被中断）；直接关某一个标签视为明确意图，不拦。
   */
  const confirmClose = (targets: TabItem[], action: () => void, options: { interrupting: boolean }) => {
    const warning = targets.some((tab) => tab.dirty)
      ? { title: t('tabs.dirtyCloseTitle'), content: t('tabs.dirtyCloseContent') }
      : options.interrupting && targets.some((tab) => tab.busy)
        ? { title: t('tabs.busyCloseTitle'), content: t('tabs.busyCloseContent') }
        : undefined
    if (!warning) {
      action()
      return
    }
    modal.confirm({
      ...warning,
      okText: t('common.ok'),
      cancelText: t('common.cancel'),
      okButtonProps: { danger: true },
      maskClosable: false,
      onOk: action,
    })
  }

  const closeTab = (key: string) => {
    const tab = tabs.find((item) => item.key === key)
    if (!tab || tab.fixed) return
    confirmClose([tab], () => applyCloseResult(useTabStore.getState().close(key)), { interrupting: false })
  }

  const closeGroup = (groupKey: string) => {
    confirmClose(
      tabs.filter((tab) => tab.groupKey === groupKey),
      () => applyCloseResult(useTabStore.getState().closeGroup(groupKey)),
      { interrupting: true },
    )
  }

  const runCloseAction = (action: CloseAction, anchorKey: string) => {
    confirmClose(closingTargets(action, anchorKey, tabs), () => applyCloseResult(useTabStore.getState()[action](anchorKey)), {
      interrupting: true,
    })
  }

  const contextMenuItems = (tab: TabItem): MenuProps['items'] => [
    { key: 'reload', icon: <ReloadOutlined />, label: t('tabs.reload') },
    { key: 'close', icon: <CloseOutlined />, label: t('tabs.close'), disabled: tab.fixed },
    ...(tab.groupKey ? [{ key: 'closeGroup', icon: <FolderOutlined />, label: t('tabs.closeGroup') }] : []),
    { type: 'divider' },
    { key: 'closeLeft', icon: <VerticalRightOutlined />, label: t('tabs.closeLeft'), disabled: closingTargets('closeLeft', tab.key, tabs).length === 0 },
    { key: 'closeRight', icon: <VerticalLeftOutlined />, label: t('tabs.closeRight'), disabled: closingTargets('closeRight', tab.key, tabs).length === 0 },
    { key: 'closeOthers', icon: <MinusOutlined />, label: t('tabs.closeOthers'), disabled: closingTargets('closeOthers', tab.key, tabs).length === 0 },
    { key: 'closeAll', icon: <CloseCircleOutlined />, label: t('tabs.closeAll'), disabled: tabs.every((item) => item.fixed) },
  ]

  // 右键菜单在 React 树上挂在标签节点内部：菜单项的点击会冒泡到标签的 onClick（被当成点了标签/分组头），这里截断
  const onContextMenu = (tab: TabItem) => ({ key, domEvent }: MenuClickInfo) => {
    domEvent.stopPropagation()
    if (key === 'reload') confirmClose([tab], () => useTabStore.getState().reload(tab.key), { interrupting: false })
    else if (key === 'close') closeTab(tab.key)
    else if (key === 'closeGroup') closeGroup(tab.groupKey)
    else runCloseAction(key as CloseAction, tab.key)
  }

  const groupMenuItems = (groupKey: string, collapsed: boolean): MenuProps['items'] => [
    collapsed
      ? { key: 'expand', icon: <FolderOpenOutlined />, label: t('tabs.groupExpand') }
      : { key: 'collapse', icon: <FolderOutlined />, label: t('tabs.groupCollapse') },
    { key: 'closeGroup', icon: <CloseOutlined />, label: t('tabs.closeGroup') },
    {
      key: 'closeOtherGroups',
      icon: <MinusOutlined />,
      label: t('tabs.closeOtherGroups'),
      disabled: !tabs.some((tab) => tab.groupKey !== '' && tab.groupKey !== groupKey),
    },
  ]

  const onGroupContextMenu = (groupKey: string) => ({ key, domEvent }: MenuClickInfo) => {
    domEvent.stopPropagation()
    if (key === 'collapse') applyCloseResult(useTabStore.getState().collapseGroup(groupKey))
    else if (key === 'expand') useTabStore.getState().expandGroup(groupKey)
    else if (key === 'closeGroup') closeGroup(groupKey)
    else
      confirmClose(
        tabs.filter((tab) => tab.groupKey !== '' && tab.groupKey !== groupKey),
        () => applyCloseResult(useTabStore.getState().closeOtherGroups(groupKey)),
        { interrupting: true },
      )
  }

  // 右侧「更多」下拉：快捷关闭 + 保活上限（内存取舍：数值越大切换越省事、占用越多）
  const moreMenu: MenuProps = {
    items: [
      { key: 'closeOthers', icon: <MinusOutlined />, label: t('tabs.closeOthers') },
      { key: 'closeAll', icon: <CloseCircleOutlined />, label: t('tabs.closeAll') },
      { type: 'divider' },
      {
        key: 'keepAlive',
        label: t('tabs.keepAlive'),
        children: KEEP_ALIVE_OPTIONS.map((value) => ({
          key: `keepAlive:${value}`,
          label: value === 0 ? t('tabs.keepAliveNone') : t('tabs.keepAliveN', { n: value }),
        })),
      },
    ],
    selectable: true,
    selectedKeys: [`keepAlive:${keepAliveLimit}`],
    onClick: ({ key }) => {
      if (key.startsWith('keepAlive:')) useTabStore.getState().setKeepAliveLimit(Number(key.slice('keepAlive:'.length)))
      else if (activeKey) runCloseAction(key as CloseAction, activeKey)
    },
  }

  if (tabs.length === 0) return null

  // 颜色全部取 token 经 CSS 变量注入（见 TabBar.css），随各套主题预设自适应
  const barStyle = {
    '--moai-tabbar-bg': token.colorBgLayout,
    '--moai-tabbar-ink': token.colorText,
    '--moai-tabbar-border': token.colorSplit,
    '--moai-tabbar-icon': token.colorTextTertiary,
    '--moai-tabbar-tab-bg': token.colorFillAlter,
    '--moai-tabbar-tab-active-bg': token.colorBgContainer,
    '--moai-tabbar-close': token.colorIcon,
    '--moai-tabbar-close-hover': token.colorTextHeading,
    '--moai-tabbar-focus': token.colorPrimaryBorder,
    '--moai-tabbar-busy': token.colorPrimary,
    '--moai-tabbar-dirty': token.colorWarning,
  } as CSSProperties

  /** 分组色以 CSS 变量挂在分组头与组内标签的内容节点上（antd 不支持给单个标签挂样式） */
  const groupStyle = (groupKey: string) => ({ '--moai-tab-group-color': groupColor(groupKey, token) }) as CSSProperties

  const groupName = (groupKey: string) => {
    const teamId = tabs.find((tab) => tab.groupKey === groupKey)?.teamId ?? ''
    return teamNameOf(teamId) || t('tabs.placeholder.teamGroup', { id: teamId })
  }

  const groupChipItem = (groupKey: string): NonNullable<TabsProps['items']>[number] => {
    const groupTabs = tabs.filter((tab) => tab.groupKey === groupKey)
    const collapsed = collapsedGroups.includes(groupKey)
    const name = groupName(groupKey)
    return {
      key: `${GROUP_KEY_PREFIX}${groupKey}`,
      // 可关闭是为了保留键盘删除与溢出下拉里的关闭入口；卡片外观里的关闭按钮由内容自带
      closable: true,
      children: null,
      label: (
        <Dropdown trigger={['contextMenu']} menu={{ items: groupMenuItems(groupKey, collapsed), onClick: onGroupContextMenu(groupKey) }}>
          <Tooltip title={collapsed ? t('tabs.groupCollapsedTip', { name, n: groupTabs.length }) : name} mouseEnterDelay={0.5}>
            {/* 中键点击关闭整组（与标签一致） */}
            <span
              className="moai-tab-group-label"
              style={groupStyle(groupKey)}
              onMouseUp={(event: ReactMouseEvent<HTMLSpanElement>) => {
                if (event.button === 1) {
                  event.preventDefault()
                  closeGroup(groupKey)
                }
              }}
            >
              <span className="moai-tab-group-dot" />
              <span className="moai-tab-group-name">{name}</span>
              {collapsed && <span className="moai-tab-group-count">{groupTabs.length}</span>}
              {/* 收起后组内标签不可见：进行中/未保存标记提到分组头上 */}
              {groupTabs.some((tab) => tab.busy) && <span className="moai-tab-dot moai-tab-dot-busy" />}
              {groupTabs.some((tab) => tab.dirty) && <span className="moai-tab-dot moai-tab-dot-dirty" />}
              <TabCloseButton label={t('tabs.closeGroup')} onClick={() => closeGroup(groupKey)} />
            </span>
          </Tooltip>
        </Dropdown>
      ),
    }
  }

  const tabItem = (tab: TabItem): NonNullable<TabsProps['items']>[number] => {
    const title = displayTitle(tab, t)
    // 资源标签所在团队由分组头标识，悬浮提示里仍带团队名
    const teamName = tab.labelKey ? undefined : teamNameOf(tab.teamId)
    const fullTitle = teamName ? `${teamName} / ${title}` : title
    const icon = tab.kind === 'menu' ? menuIcon(tab.key) : tab.kind === 'team' ? teamSectionIcon(tab.labelKey) ?? <TeamOutlined /> : KIND_ICONS[tab.kind]
    return {
      key: tab.key,
      closable: !tab.fixed,
      children: null,
      label: (
        <Dropdown trigger={['contextMenu']} menu={{ items: contextMenuItems(tab), onClick: onContextMenu(tab) }}>
          <Tooltip title={fullTitle} mouseEnterDelay={0.5}>
            {/* 中键点击关闭（浏览器标签页习惯） */}
            <span
              className={tab.groupKey ? 'moai-tab-label moai-tab-label-in-group' : 'moai-tab-label'}
              style={tab.groupKey ? groupStyle(tab.groupKey) : undefined}
              onMouseUp={(event: ReactMouseEvent<HTMLSpanElement>) => {
                if (event.button === 1) {
                  event.preventDefault()
                  closeTab(tab.key)
                }
              }}
            >
              <span className="moai-tab-icon">{icon}</span>
              <span className="moai-tab-title">{title}</span>
              {tab.busy && <span className="moai-tab-dot moai-tab-dot-busy" />}
              {tab.dirty && <span className="moai-tab-dot moai-tab-dot-dirty" />}
              {!tab.fixed && <TabCloseButton label={t('tabs.close')} onClick={() => closeTab(tab.key)} />}
            </span>
          </Tooltip>
        </Dropdown>
      ),
    }
  }

  // 分组头排在组内第一个标签前；同一分组的标签在 store 里保证连续。已收起的分组只保留分组头
  const items: TabsProps['items'] = []
  let renderedGroup: string | null = null
  for (const tab of tabs) {
    if (tab.groupKey !== renderedGroup) {
      renderedGroup = tab.groupKey
      if (tab.groupKey) items.push(groupChipItem(tab.groupKey))
    }
    if (tab.groupKey && collapsedGroups.includes(tab.groupKey)) continue
    items.push(tabItem(tab))
  }

  return (
    <>
      <TabLeaveGuard />
      <Tabs
        className="moai-tabbar"
        style={barStyle}
        type="editable-card"
        size="small"
        hideAdd
        activeKey={activeKey}
        items={items}
        onChange={(key) => {
          if (isGroupChip(key)) applyGroupSwitch(useTabStore.getState().clickGroup(key.slice(GROUP_KEY_PREFIX.length)))
          else activate(key)
        }}
        onEdit={(targetKey, action) => {
          if (action !== 'remove') return
          const key = String(targetKey)
          if (isGroupChip(key)) closeGroup(key.slice(GROUP_KEY_PREFIX.length))
          else closeTab(key)
        }}
        tabBarExtraContent={{
          right: (
            <Dropdown menu={moreMenu} trigger={['click']}>
              <Tooltip title={t('tabs.more')}>
                <Button type="text" size="small" icon={<DownOutlined />} aria-label={t('tabs.more')} />
              </Tooltip>
            </Dropdown>
          ),
        }}
      />
    </>
  )
}
