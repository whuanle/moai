import { create } from 'zustand'
import { useAppStore } from '@/store/app'
import { HOME_TAB_KEY, resolveTab, type TabIdentity, type TabKind } from '@/router/tabIdentity'

/**
 * 标签条最多保留的标签数（含首页）；超出挤掉最久未激活的可关闭标签。
 * 团队按分组展开后一个团队就可能有十余个分区标签，所以上限给得较宽；未保存/进行中的标签不会被静默挤掉。
 */
export const MAX_TABS = 30
/** 保活上限的可调范围：0 = 纯导航（仅激活页挂载），最大 8 */
export const MAX_KEEP_ALIVE_LIMIT = 8
/** 标签条偏好（保活上限）的本地存储键 */
const PREFS_STORAGE_KEY = 'moai-web-tab-prefs'
/** 标签会话（标签列表）的 sessionStorage 键前缀，按用户 id 隔离 */
const SESSION_STORAGE_PREFIX = 'moai-web-tabs:'
/** 会话结构版本：解析规则变更后旧会话整体丢弃 */
const SESSION_VERSION = 2

export interface TabLocation {
  pathname: string
  search: string
}

export interface TabItem {
  key: string
  kind: TabKind
  /** 菜单/团队分区/个人中心类标签的文案键；资源类标签为空串 */
  labelKey: string
  /** 资源名（应用名/知识库名/图谱名），由页面回写 */
  title: string
  /** 固定标签（首页）：不可关闭 */
  fixed: boolean
  /** 当前地址是否允许保活（随标签内地址更新） */
  keepAlive: boolean
  teamId: string
  /** 所属标签组（team:<id>）；空串 = 不分组的一级标签。同一分组的标签在标签条上连续排列、前面带分组头 */
  groupKey: string
  /** 标签最后访问的地址：点标签回到这里 */
  pathname: string
  search: string
  createdAt: number
  lastActiveAt: number
  /** 页面回写的状态标记（未保存 / 进行中），页面卸载即清零 */
  dirty: boolean
  busy: boolean
  /** 切走时的页面滚动位置，切回恢复一次后清零 */
  scrollTop: number
  /** 刷新序号：自增即强制页面重挂载 */
  reloadSeq: number
}

/** 页面可回写的标签状态标记：dirty = 未保存，busy = 进行中 */
export type TabFlag = 'dirty' | 'busy'

/** 让激活标签发生变化的动作的返回值：需要激活的标签 key；null 表示激活标签不变 */
type ActivateResult = string | null
/** 分组头的点击结果：要切换到的标签与导航方式（展开并进入分组按普通导航入历史，收起/关闭按替换） */
export interface GroupSwitch {
  key: string
  replace: boolean
}

interface TabsState {
  tabs: TabItem[]
  activeKey: string
  /** 已收起的分组：组内标签不在标签条上展开，只保留分组头；导航到组内标签时自动展开 */
  collapsedGroups: string[]
  /** 保活上限：切走的页面保留状态与 DOM 的个数上限 */
  keepAliveLimit: number
  /** 地址进入标签：已有则更新地址并激活，没有则插入所属分组（新分组追加在末尾）并激活 */
  open: (identity: TabIdentity, location: TabLocation) => void
  /** 关闭类动作返回需要激活的标签 key；返回 null 表示激活标签不变 */
  close: (key: string) => ActivateResult
  closeOthers: (key: string) => ActivateResult
  closeLeft: (key: string) => ActivateResult
  closeRight: (key: string) => ActivateResult
  closeAll: () => ActivateResult
  /** 关闭整个分组 */
  closeGroup: (groupKey: string) => ActivateResult
  /** 关闭除指定分组外的其它分组 */
  closeOtherGroups: (groupKey: string) => ActivateResult
  /** 点击分组头：已收起或不是当前所在的组 → 展开并进入该组最近使用的标签；当前所在的组 → 收起并切到组外相邻标签 */
  clickGroup: (groupKey: string) => GroupSwitch | null
  /** 收起分组（当前所在的组被收起时切到组外相邻标签） */
  collapseGroup: (groupKey: string) => ActivateResult
  /** 原地展开分组：只让组内标签重新出现在标签条上，不改变激活标签 */
  expandGroup: (groupKey: string) => void
  setTitle: (key: string, title: string) => void
  /** 页面在后台更新自己的地址（如隐藏期间新建了会话）：只记录不导航，点回标签时到这里 */
  setPath: (key: string, pathname: string) => void
  setFlag: (key: string, flag: TabFlag, value: boolean) => void
  /** 清零标签的状态标记（页面已被回收、副作用清理不会再触发时由出口调用） */
  clearFlags: (key: string) => void
  setScrollTop: (key: string, scrollTop: number) => void
  reload: (key: string) => void
  setKeepAliveLimit: (limit: number) => void
  /** 清空全部标签（登出 / 切换账号） */
  reset: () => void
}

function createTab(identity: TabIdentity, location: TabLocation, now: number): TabItem {
  return {
    key: identity.key,
    kind: identity.kind,
    labelKey: identity.labelKey,
    title: '',
    fixed: identity.fixed,
    keepAlive: identity.keepAlive,
    teamId: identity.teamId,
    groupKey: identity.groupKey,
    pathname: location.pathname,
    search: location.search,
    createdAt: now,
    lastActiveAt: now,
    dirty: false,
    busy: false,
    scrollTop: 0,
    reloadSeq: 0,
  }
}

/** 首页固定在第一位：进入任何非首页地址时自动补上（未激活） */
function ensureHome(tabs: TabItem[], now: number): TabItem[] {
  if (tabs.some((tab) => tab.fixed)) return tabs
  const home = resolveTab(`/${HOME_TAB_KEY}`)
  return [createTab(home, { pathname: `/${HOME_TAB_KEY}`, search: '' }, now), ...tabs]
}

/**
 * 新标签的插入位置：与当前激活标签同组 → 紧跟其后；否则接在该组已有标签的末尾（新分组则追加在标签条末尾）。
 * 一级标签总在最前、各分组按首次打开的先后依次排列，组内标签保持连续。
 */
function insertIndex(tabs: TabItem[], activeKey: string, groupKey: string): number {
  const activeIndex = tabs.findIndex((tab) => tab.key === activeKey)
  if (activeIndex >= 0 && tabs[activeIndex].groupKey === groupKey) return activeIndex + 1
  for (let index = tabs.length - 1; index >= 0; index -= 1) {
    if (tabs[index].groupKey === groupKey) return index + 1
  }
  return tabs.length
}

/** 超出上限时挤掉最久未激活的可关闭标签（首页、当前激活、未保存、进行中的受保护） */
function enforceLimit(tabs: TabItem[], activeKey: string): TabItem[] {
  const next = tabs.slice()
  while (next.length > MAX_TABS) {
    let victimIndex = -1
    next.forEach((tab, index) => {
      if (tab.fixed || tab.key === activeKey || tab.dirty || tab.busy) return
      if (victimIndex < 0 || tab.lastActiveAt < next[victimIndex].lastActiveAt) victimIndex = index
    })
    if (victimIndex < 0) break
    next.splice(victimIndex, 1)
  }
  return next
}

function readKeepAliveLimit(): number {
  try {
    const raw = window.localStorage.getItem(PREFS_STORAGE_KEY)
    if (!raw) return 0
    const parsed = JSON.parse(raw) as { keepAliveLimit?: unknown }
    const value = Number(parsed.keepAliveLimit)
    if (!Number.isInteger(value) || value < 0 || value > MAX_KEEP_ALIVE_LIMIT) return 0
    return value
  } catch {
    return 0
  }
}

function writeKeepAliveLimit(limit: number) {
  try {
    window.localStorage.setItem(PREFS_STORAGE_KEY, JSON.stringify({ keepAliveLimit: limit }))
  } catch {
    // 存储不可用（隐私模式/配额）时仅保留内存态
  }
}

/** 会话内只保存「身份 + 地址 + 标题 + 时间 + 收起的分组」，页面状态不落盘 */
function toSessionTab(tab: TabItem) {
  return {
    key: tab.key,
    title: tab.title,
    pathname: tab.pathname,
    search: tab.search,
    createdAt: tab.createdAt,
    lastActiveAt: tab.lastActiveAt,
  }
}

/** 仅接受站内路径，杜绝协议相对地址等异常值进入导航 */
function isSafePathname(value: unknown): value is string {
  return typeof value === 'string' && value.startsWith('/') && !value.startsWith('//')
}

function readSession(userId: string): { tabs: TabItem[]; activeKey: string; collapsedGroups: string[] } | null {
  if (!userId) return null
  try {
    const raw = window.sessionStorage.getItem(`${SESSION_STORAGE_PREFIX}${userId}`)
    if (!raw) return null
    const parsed = JSON.parse(raw) as { version?: unknown; tabs?: unknown; activeKey?: unknown; collapsedGroups?: unknown }
    if (parsed.version !== SESSION_VERSION || !Array.isArray(parsed.tabs)) return null
    const now = Date.now()
    const tabs: TabItem[] = []
    // 同一身份只保留最先出现的一条（身份 = 标签条上的唯一位置）
    const seenKeys = new Set<string>()
    for (const item of parsed.tabs) {
      if (!item || typeof item !== 'object') continue
      const saved = item as Record<string, unknown>
      if (!isSafePathname(saved.pathname)) continue
      // 解析规则变更后身份对不上的旧条目直接丢弃；类别/文案/分组/保活策略等以当前规则为准
      const identity = resolveTab(saved.pathname)
      if (identity.key !== saved.key || seenKeys.has(identity.key)) continue
      seenKeys.add(identity.key)
      const search = typeof saved.search === 'string' && saved.search.startsWith('?') ? saved.search : ''
      const tab = createTab(identity, { pathname: saved.pathname, search }, now)
      tab.title = typeof saved.title === 'string' ? saved.title : ''
      tab.createdAt = typeof saved.createdAt === 'number' ? saved.createdAt : now
      tab.lastActiveAt = typeof saved.lastActiveAt === 'number' ? saved.lastActiveAt : now
      tabs.push(tab)
    }
    if (tabs.length === 0) return null
    // 收起状态只对仍然存在的分组有效
    const collapsedGroups = Array.isArray(parsed.collapsedGroups)
      ? parsed.collapsedGroups.filter(
          (groupKey): groupKey is string => typeof groupKey === 'string' && tabs.some((tab) => tab.groupKey === groupKey),
        )
      : []
    return { tabs, collapsedGroups, activeKey: typeof parsed.activeKey === 'string' ? parsed.activeKey : tabs[0].key }
  } catch {
    return null
  }
}

function writeSession(userId: string, state: TabsState) {
  if (!userId) return
  try {
    window.sessionStorage.setItem(
      `${SESSION_STORAGE_PREFIX}${userId}`,
      JSON.stringify({
        version: SESSION_VERSION,
        tabs: state.tabs.map(toSessionTab),
        activeKey: state.activeKey,
        collapsedGroups: state.collapsedGroups,
      }),
    )
  } catch {
    // 写入失败不影响标签功能，仅刷新后无法恢复
  }
}

function clearSession(userId: string) {
  if (!userId) return
  try {
    window.sessionStorage.removeItem(`${SESSION_STORAGE_PREFIX}${userId}`)
  } catch {
    // 忽略存储异常
  }
}

const initialUserId = useAppStore.getState().userInfo?.userId ?? ''
const initialSession = readSession(initialUserId)

/** 标签会话与当前登录用户绑定：换用户或登出时切换/清空 */
let boundUserId = initialUserId

export const useTabStore = create<TabsState>()((set, get) => {
  /** 改动单个标签；不存在或值未变化时不产生新状态 */
  const patch = (key: string, changes: Partial<TabItem>) => {
    const tabs = get().tabs
    const index = tabs.findIndex((tab) => tab.key === key)
    if (index < 0) return
    const merged = { ...tabs[index], ...changes }
    if (Object.keys(changes).every((field) => merged[field as keyof TabItem] === tabs[index][field as keyof TabItem])) return
    const next = tabs.slice()
    next[index] = merged
    set({ tabs: next })
  }

  /** 已没有标签的分组不再保留收起状态 */
  const existingGroups = (tabs: TabItem[], collapsedGroups: string[]) =>
    collapsedGroups.filter((groupKey) => tabs.some((tab) => tab.groupKey === groupKey))

  /**
   * 按条件移除可关闭标签；激活标签被移除时落到其右侧最近的标签，否则左侧。
   * 分组的标签连续排列，所以整组关闭后落到的正是分组右侧相邻的标签。
   */
  const removeWhere = (shouldRemove: (tab: TabItem, index: number) => boolean): ActivateResult => {
    const { tabs, activeKey, collapsedGroups } = get()
    const next = tabs.filter((tab, index) => tab.fixed || !shouldRemove(tab, index))
    if (next.length === tabs.length) return null
    const collapsed = existingGroups(next, collapsedGroups)
    if (next.some((tab) => tab.key === activeKey)) {
      set({ tabs: next, collapsedGroups: collapsed })
      return null
    }
    const removedIndex = tabs.findIndex((tab) => tab.key === activeKey)
    const successor = next.find((tab) => tabs.indexOf(tab) > removedIndex) ?? next[next.length - 1]
    set({ tabs: next, activeKey: successor?.key ?? '', collapsedGroups: collapsed })
    return successor?.key ?? null
  }

  /** 分组右侧的第一个标签，没有则分组左侧的最后一个；两侧都没有标签时为 undefined */
  const neighborOfGroup = (tabs: TabItem[], groupKey: string): TabItem | undefined => {
    const indexes = tabs.map((tab, index) => (tab.groupKey === groupKey ? index : -1)).filter((index) => index >= 0)
    if (indexes.length === 0) return undefined
    const right = tabs[indexes[indexes.length - 1] + 1]
    return right ?? tabs.slice(0, indexes[0]).at(-1)
  }

  /** 分组里最近使用的标签；分组没有标签时为 undefined */
  const lastUsedOfGroup = (tabs: TabItem[], groupKey: string): TabItem | undefined => {
    const groupTabs = tabs.filter((tab) => tab.groupKey === groupKey)
    return groupTabs.length > 0 ? groupTabs.reduce((latest, tab) => (tab.lastActiveAt > latest.lastActiveAt ? tab : latest)) : undefined
  }

  /** 当前激活标签在分组里时切到组外相邻标签（替换导航），返回需要激活的 key */
  const leaveGroupIfNeeded = (tabs: TabItem[], groupKey: string) => {
    if (!tabs.some((tab) => tab.key === get().activeKey && tab.groupKey === groupKey)) return null
    const successor = neighborOfGroup(tabs, groupKey)
    set({ activeKey: successor?.key ?? '' })
    return successor?.key ?? null
  }

  const indexOf = (key: string) => get().tabs.findIndex((tab) => tab.key === key)

  return {
    tabs: initialSession?.tabs ?? [],
    activeKey: initialSession?.activeKey ?? '',
    collapsedGroups: initialSession?.collapsedGroups ?? [],
    keepAliveLimit: readKeepAliveLimit(),

    open: (identity, location) => {
      const now = Date.now()
      const tabs = get().tabs.slice()
      const index = tabs.findIndex((tab) => tab.key === identity.key)
      // 导航到已收起分组里的标签：自动展开——激活的标签必须在标签条上可见
      const wasCollapsed = identity.groupKey !== '' && get().collapsedGroups.includes(identity.groupKey)
      const collapsedGroups = wasCollapsed ? get().collapsedGroups.filter((groupKey) => groupKey !== identity.groupKey) : get().collapsedGroups
      if (index >= 0) {
        tabs[index] = { ...tabs[index], ...identity, pathname: location.pathname, search: location.search, lastActiveAt: now }
        set({ tabs, activeKey: identity.key, collapsedGroups })
        return
      }
      // 进入的就是首页时不补（否则首页会被插入两次）
      const next = identity.key === HOME_TAB_KEY ? tabs : ensureHome(tabs, now)
      next.splice(insertIndex(next, get().activeKey, identity.groupKey), 0, createTab(identity, location, now))
      set({ tabs: enforceLimit(next, identity.key), activeKey: identity.key, collapsedGroups })
    },

    close: (key) => {
      const tab = get().tabs.find((item) => item.key === key)
      if (!tab || tab.fixed) return null
      return removeWhere((item) => item.key === key)
    },
    closeOthers: (key) => removeWhere((item) => item.key !== key),
    closeLeft: (key) => {
      const index = indexOf(key)
      return index < 0 ? null : removeWhere((_item, i) => i < index)
    },
    closeRight: (key) => {
      const index = indexOf(key)
      return index < 0 ? null : removeWhere((_item, i) => i > index)
    },
    closeAll: () => removeWhere(() => true),
    closeGroup: (groupKey) => (groupKey ? removeWhere((tab) => tab.groupKey === groupKey) : null),
    closeOtherGroups: (groupKey) => removeWhere((tab) => tab.groupKey !== '' && tab.groupKey !== groupKey),

    clickGroup: (groupKey) => {
      const { tabs, collapsedGroups } = get()
      const lastUsed = lastUsedOfGroup(tabs, groupKey)
      if (!lastUsed) return null
      // 当前所在的分组：收起并切到组外相邻标签
      if (!collapsedGroups.includes(groupKey) && tabs.some((tab) => tab.key === get().activeKey && tab.groupKey === groupKey)) {
        set({ collapsedGroups: [...collapsedGroups, groupKey] })
        const successor = leaveGroupIfNeeded(tabs, groupKey)
        return successor ? { key: successor, replace: true } : null
      }
      // 已收起或不是当前所在的分组：展开并进入该组最近使用的标签
      set({ activeKey: lastUsed.key, collapsedGroups: collapsedGroups.filter((item) => item !== groupKey) })
      return { key: lastUsed.key, replace: false }
    },

    collapseGroup: (groupKey) => {
      const { tabs, collapsedGroups } = get()
      if (collapsedGroups.includes(groupKey)) return null
      set({ collapsedGroups: [...collapsedGroups, groupKey] })
      return leaveGroupIfNeeded(tabs, groupKey)
    },

    expandGroup: (groupKey) => {
      const collapsedGroups = get().collapsedGroups
      if (collapsedGroups.includes(groupKey)) set({ collapsedGroups: collapsedGroups.filter((item) => item !== groupKey) })
    },

    setTitle: (key, title) => patch(key, { title }),
    setPath: (key, pathname) => patch(key, { pathname, search: '' }),
    setFlag: (key, flag, value) => patch(key, { [flag]: value }),
    clearFlags: (key) => patch(key, { dirty: false, busy: false }),
    setScrollTop: (key, scrollTop) => patch(key, { scrollTop }),
    reload: (key) => {
      const tab = get().tabs.find((item) => item.key === key)
      if (tab) patch(key, { reloadSeq: tab.reloadSeq + 1, scrollTop: 0 })
    },
    setKeepAliveLimit: (limit) => {
      const clamped = Math.min(MAX_KEEP_ALIVE_LIMIT, Math.max(0, Math.round(limit)))
      writeKeepAliveLimit(clamped)
      set({ keepAliveLimit: clamped })
    },
    reset: () => set({ tabs: [], activeKey: '', collapsedGroups: [] }),
  }
})

// 标签列表或收起状态变化即写会话存储：刷新后标签条原样恢复
useTabStore.subscribe((state, previous) => {
  if (state.tabs === previous.tabs && state.activeKey === previous.activeKey && state.collapsedGroups === previous.collapsedGroups) return
  writeSession(boundUserId, state)
})

// 登录用户变化：登出清空，换账号切到该用户的会话（浏览器标签页内各自独立）
useAppStore.subscribe((state) => {
  const userId = state.userInfo?.userId ?? ''
  if (userId === boundUserId) return
  const previousUserId = boundUserId
  boundUserId = userId
  if (!userId) clearSession(previousUserId)
  const session = readSession(userId)
  if (session) useTabStore.setState({ tabs: session.tabs, activeKey: session.activeKey, collapsedGroups: session.collapsedGroups })
  else useTabStore.getState().reset()
})

/** 保活标签：除激活标签外，最近使用过且允许保活的至多 limit 个（最久未用的先淘汰） */
export function selectWarmKeys(tabs: TabItem[], activeKey: string, limit: number): string[] {
  if (limit <= 0) return []
  return tabs
    .filter((tab) => tab.key !== activeKey && tab.keepAlive)
    .sort((a, b) => b.lastActiveAt - a.lastActiveAt)
    .slice(0, limit)
    .map((tab) => tab.key)
}

/**
 * 标签页面此刻是否保持挂载：激活中，或在保活名额内被隐藏。
 * 页面据此区分副作用清理的两种触发——「切到其它标签被隐藏」与「真正卸载」（离开 / 关闭 / 被回收 / 刷新）。
 */
export function isTabResident(state: Pick<TabsState, 'tabs' | 'activeKey' | 'keepAliveLimit'>, key: string): boolean {
  if (!key) return false
  if (key === state.activeKey) return true
  return selectWarmKeys(state.tabs, state.activeKey, state.keepAliveLimit).includes(key)
}
