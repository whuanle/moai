import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { resolveTab } from '@/router/tabIdentity'
import { MAX_KEEP_ALIVE_LIMIT, MAX_TABS, selectWarmKeys, useTabStore, type TabItem } from '@/store/tabs'
import { useAppStore } from '@/store/app'

const openAt = (pathname: string, search = '') =>
  useTabStore.getState().open(resolveTab(pathname), { pathname, search })
const keys = () => useTabStore.getState().tabs.map((tab) => tab.key)
const state = () => useTabStore.getState()

beforeEach(() => {
  window.sessionStorage.clear()
  window.localStorage.clear()
  useAppStore.setState({ userInfo: null })
  useTabStore.getState().reset()
  vi.useFakeTimers()
  vi.setSystemTime(new Date('2026-12-07T00:00:00Z'))
})

afterEach(() => {
  vi.useRealTimers()
})

describe('标签仓库：打开与激活', () => {
  it('首次进入首页只有一个固定标签', () => {
    openAt('/apps')
    expect(keys()).toEqual(['apps'])
    expect(state().activeKey).toBe('apps')
    expect(state().tabs[0].fixed).toBe(true)
  })

  it('直接进入非首页地址时自动补上未激活的首页标签', () => {
    openAt('/team/12')
    expect(keys()).toEqual(['apps', 'team:12:apps'])
    expect(state().activeKey).toBe('team:12:apps')
  })

  it('同一身份重复打开只激活并更新地址，不新增标签', () => {
    openAt('/apps')
    vi.advanceTimersByTime(1000)
    openAt('/team/12/members')
    vi.advanceTimersByTime(1000)
    openAt('/team/12/members', '?x=1')
    expect(keys()).toEqual(['apps', 'team:12:members'])
    const members = state().tabs[1]
    expect(members.pathname).toBe('/team/12/members')
    expect(members.search).toBe('?x=1')
    expect(members.lastActiveAt).toBeGreaterThan(members.createdAt)
  })

  it('新标签插在当前激活标签右侧', () => {
    openAt('/apps')
    openAt('/prompt-market')
    openAt('/team/12')
    openAt('/prompt-market')
    openAt('/settings')
    expect(keys()).toEqual(['apps', 'promptMarket', 'settings', 'team:12:apps'])
  })

  it('标签内地址变化时保活策略跟随新地址', () => {
    openAt('/team/12/app/abc')
    expect(state().tabs[1].keepAlive).toBe(true)
    openAt('/team/12/app/abc/design')
    expect(state().tabs[1].keepAlive).toBe(false)
    openAt('/team/12/app/abc/config')
    expect(state().tabs[1].keepAlive).toBe(true)
  })

  it('超出上限时挤掉最久未激活的可关闭标签，首页与当前标签保留', () => {
    openAt('/apps')
    for (let i = 1; i <= MAX_TABS + 5; i += 1) {
      vi.advanceTimersByTime(1000)
      openAt(`/team/${i}`)
    }
    expect(state().tabs).toHaveLength(MAX_TABS)
    expect(keys()[0]).toBe('apps')
    expect(state().activeKey).toBe(`team:${MAX_TABS + 5}:apps`)
    // 最早打开的团队标签被淘汰，最近的保留
    expect(keys()).not.toContain('team:1:apps')
    expect(keys()).toContain(`team:${MAX_TABS + 5}:apps`)
  })

  it('超出上限时不挤掉未保存与进行中的标签', () => {
    openAt('/apps')
    openAt('/team/12/knowledge')
    state().setFlag('team:12:knowledge', 'dirty', true)
    openAt('/team/34')
    state().setFlag('team:34:apps', 'busy', true)
    for (let i = 3; i <= MAX_TABS + 5; i += 1) {
      vi.advanceTimersByTime(1000)
      openAt(`/team/${i}`)
    }
    expect(state().tabs).toHaveLength(MAX_TABS)
    expect(keys()).toContain('team:12:knowledge')
    expect(keys()).toContain('team:34:apps')
    expect(keys()).not.toContain('team:3:apps')
    expect(state().activeKey).toBe(`team:${MAX_TABS + 5}:apps`)
  })
})

describe('标签仓库：团队分组', () => {
  it('团队范围的标签都带所属分组；同一分组的标签连续，新标签接在该组末尾，新分组追加在标签条末尾', () => {
    openAt('/apps')
    openAt('/team/12/knowledge')
    openAt('/team/34')
    openAt('/team/12/members')
    openAt('/team/12/app/abc/chat')
    openAt('/settings')
    expect(keys()).toEqual([
      'apps',
      'settings',
      'team:12:knowledge',
      'team:12:members',
      'team:12:app:abc:chat',
      'team:34:apps',
    ])
    expect(state().tabs.map((tab) => tab.groupKey)).toEqual(['', '', 'team:12', 'team:12', 'team:12', 'team:34'])
  })

  it('与当前激活标签同组的新标签紧跟其后', () => {
    openAt('/apps')
    openAt('/team/12/knowledge')
    openAt('/team/12/app/abc')
    expect(keys()).toEqual(['apps', 'team:12:knowledge', 'team:12:app:abc'])
  })

  it('点击分组头：当前所在的分组收起并切到组外相邻标签，其它分组进入其最近使用的标签', () => {
    openAt('/apps')
    vi.advanceTimersByTime(1000)
    openAt('/team/12/knowledge')
    vi.advanceTimersByTime(1000)
    openAt('/team/12/members')
    vi.advanceTimersByTime(1000)
    openAt('/team/34')
    vi.advanceTimersByTime(1000)
    openAt('/team/12/knowledge')

    // 当前所在的分组：收起，切到分组右侧相邻的标签（替换导航）
    expect(state().clickGroup('team:12')).toEqual({ key: 'team:34:apps', replace: true })
    expect(state().collapsedGroups).toEqual(['team:12'])
    expect(state().activeKey).toBe('team:34:apps')

    // 已收起的分组：展开并进入该组最近使用的标签（普通导航）
    expect(state().clickGroup('team:12')).toEqual({ key: 'team:12:knowledge', replace: false })
    expect(state().collapsedGroups).toEqual([])
    expect(state().activeKey).toBe('team:12:knowledge')

    // 不是当前所在的分组：进入该组最近使用的标签
    expect(state().clickGroup('team:34')).toEqual({ key: 'team:34:apps', replace: false })
    expect(state().clickGroup('team:404')).toBeNull()
  })

  it('收起分组：当前所在的分组切到组外相邻标签（右侧优先，否则左侧）；原地展开不改激活标签', () => {
    openAt('/apps')
    openAt('/team/12/knowledge')
    openAt('/team/34')
    // 收起其它分组不影响当前标签
    expect(state().collapseGroup('team:12')).toBeNull()
    expect(state().collapsedGroups).toEqual(['team:12'])
    expect(state().activeKey).toBe('team:34:apps')
    expect(state().collapseGroup('team:12')).toBeNull()

    // 导航到已收起分组里的标签：自动展开
    openAt('/team/12/members')
    expect(state().collapsedGroups).toEqual([])
    expect(state().activeKey).toBe('team:12:members')

    // 收起当前所在的分组：右侧是 team:34
    expect(state().collapseGroup('team:12')).toBe('team:34:apps')
    // 原地展开不改激活标签
    state().expandGroup('team:12')
    expect(state().collapsedGroups).toEqual([])
    expect(state().activeKey).toBe('team:34:apps')
    expect(state().collapseGroup('team:404')).toBeNull()

    // 右侧没有标签：取左侧的首页
    state().reset()
    openAt('/apps')
    openAt('/team/77/knowledge')
    expect(state().collapseGroup('team:77')).toBe('apps')
    expect(state().activeKey).toBe('apps')
  })

  it('关闭整个分组：激活标签在组内时落到分组右侧相邻标签，否则激活不变', () => {
    openAt('/apps')
    openAt('/prompt-market')
    openAt('/team/12/knowledge')
    openAt('/team/12/members')
    openAt('/team/34')
    openAt('/settings')
    expect(state().closeGroup('team:12')).toBeNull()
    expect(keys()).toEqual(['apps', 'promptMarket', 'settings', 'team:34:apps'])

    openAt('/team/34')
    openAt('/team/12/knowledge')
    expect(keys()).toEqual(['apps', 'promptMarket', 'settings', 'team:34:apps', 'team:12:knowledge'])
    // 激活标签在 team:34 组内：落到分组右侧相邻的标签
    openAt('/team/34')
    expect(state().closeGroup('team:34')).toBe('team:12:knowledge')
    expect(state().activeKey).toBe('team:12:knowledge')
    expect(state().closeGroup('team:404')).toBeNull()
  })

  it('关闭其它分组：只关其它团队的标签，一级标签与当前分组保留；分组清空后收起状态一并清除', () => {
    openAt('/apps')
    openAt('/prompt-market')
    openAt('/team/12/knowledge')
    openAt('/team/34')
    openAt('/account')
    state().collapseGroup('team:34')
    expect(state().collapsedGroups).toEqual(['team:34'])

    expect(state().closeOtherGroups('team:12')).toBeNull()
    expect(keys()).toEqual(['apps', 'promptMarket', 'account', 'team:12:knowledge'])
    expect(state().activeKey).toBe('account')
    expect(state().collapsedGroups).toEqual([])

    openAt('/team/34/knowledge')
    expect(state().closeOtherGroups('team:34')).toBeNull()
    expect(keys()).toEqual(['apps', 'promptMarket', 'account', 'team:34:knowledge'])
    expect(state().activeKey).toBe('team:34:knowledge')
  })
})

describe('标签仓库：关闭', () => {
  beforeEach(() => {
    openAt('/apps')
    openAt('/prompt-market')
    openAt('/team/12')
    openAt('/settings')
    openAt('/team/12')
  })

  it('固定标签不可关闭：关闭全部后只剩首页并激活首页', () => {
    expect(state().close('apps')).toBeNull()
    // 一级标签在前（设置页接在首页之后），团队分组在后
    expect(keys()).toEqual(['apps', 'promptMarket', 'settings', 'team:12:apps'])
    expect(state().activeKey).toBe('team:12:apps')
    expect(state().closeAll()).toBe('apps')
    expect(keys()).toEqual(['apps'])
    expect(state().activeKey).toBe('apps')
  })

  it('关闭非激活标签不改变激活标签', () => {
    expect(state().close('settings')).toBeNull()
    expect(keys()).toEqual(['apps', 'promptMarket', 'team:12:apps'])
    expect(state().activeKey).toBe('team:12:apps')
  })

  it('关闭激活标签后落到右侧相邻标签，没有右侧则取左侧', () => {
    expect(state().close('team:12:apps')).toBe('settings')
    expect(state().activeKey).toBe('settings')
    openAt('/team/12')
    expect(state().close('team:12:apps')).toBe('settings')
    expect(state().close('settings')).toBe('promptMarket')
    expect(state().activeKey).toBe('promptMarket')
  })

  it('关闭其他 / 左侧 / 右侧 / 全部', () => {
    expect(state().closeLeft('team:12:apps')).toBeNull()
    expect(keys()).toEqual(['apps', 'team:12:apps'])

    expect(state().closeRight('team:12:apps')).toBeNull()
    expect(keys()).toEqual(['apps', 'team:12:apps'])

    openAt('/settings')
    openAt('/models')
    // 激活标签 models 也被关闭：落到保留的标签
    expect(state().closeOthers('settings')).toBe('settings')
    expect(state().activeKey).toBe('settings')
    expect(keys()).toEqual(['apps', 'settings'])

    openAt('/models')
    expect(state().closeAll()).toBe('apps')
    expect(state().activeKey).toBe('apps')
    expect(keys()).toEqual(['apps'])
  })

  it('批量关闭波及激活标签时，落到被关闭位置右侧最近保留的标签', () => {
    openAt('/settings')
    expect(state().closeOthers('promptMarket')).toBe('promptMarket')
    expect(state().activeKey).toBe('promptMarket')
  })
})

describe('标签仓库：页面回写与保活名额', () => {
  it('标题 / 状态标记 / 滚动位置 / 刷新序号', () => {
    openAt('/team/12')
    state().setTitle('team:12:apps', '内部应用')
    state().setFlag('team:12:apps', 'busy', true)
    state().setScrollTop('team:12:apps', 640)
    state().reload('team:12:apps')
    const team = state().tabs[1]
    expect(team.title).toBe('内部应用')
    expect(team.busy).toBe(true)
    expect(team.dirty).toBe(false)
    expect(team.scrollTop).toBe(0)
    expect(team.reloadSeq).toBe(1)
  })

  it('改动不存在的标签或值未变化时不产生新状态', () => {
    openAt('/apps')
    const before = state().tabs
    state().setTitle('missing', 'x')
    state().setTitle('apps', '')
    expect(state().tabs).toBe(before)
  })

  it('保活名额：最近使用过且允许保活的标签优先，激活标签与重页面除外', () => {
    // 依次打开并各停留 1 秒，形成明确的「最近使用」顺序
    openAt('/apps')
    vi.advanceTimersByTime(1000)
    openAt('/team/12/app/abc/design')
    vi.advanceTimersByTime(1000)
    openAt('/team/12/app/def')
    vi.advanceTimersByTime(1000)
    openAt('/team/12/wiki/7')
    vi.advanceTimersByTime(1000)
    openAt('/apps')
    const tabs = state().tabs
    // 最近使用顺序：wiki:7 > app:def > app:abc(design，不保活) > apps(激活)
    expect(selectWarmKeys(tabs, 'apps', 0)).toEqual([])
    expect(selectWarmKeys(tabs, 'apps', 1)).toEqual(['team:12:wiki:7'])
    expect(selectWarmKeys(tabs, 'apps', 5)).toEqual(['team:12:wiki:7', 'team:12:app:def'])
  })

  it('保活上限落在 0~8 并持久化', () => {
    state().setKeepAliveLimit(5)
    expect(state().keepAliveLimit).toBe(5)
    expect(JSON.parse(window.localStorage.getItem('moai-web-tab-prefs') ?? '{}')).toEqual({ keepAliveLimit: 5 })
    state().setKeepAliveLimit(99)
    expect(state().keepAliveLimit).toBe(MAX_KEEP_ALIVE_LIMIT)
    state().setKeepAliveLimit(-3)
    expect(state().keepAliveLimit).toBe(0)
  })
})

describe('标签仓库：会话存储', () => {
  it('标签列表按用户写入 sessionStorage，登出即清空', () => {
    useAppStore.setState({ userInfo: { userId: 'u1' } })
    openAt('/team/12')
    state().setTitle('team:12:apps', '内部应用')
    state().collapseGroup('team:12')
    const raw = window.sessionStorage.getItem('moai-web-tabs:u1')
    expect(raw).toBeTruthy()
    const saved = JSON.parse(raw ?? '{}')
    expect(saved.tabs.map((tab: TabItem) => tab.key)).toEqual(['apps', 'team:12:apps'])
    expect(saved.tabs[1].title).toBe('内部应用')
    // 唯一的团队标签被收起后，激活标签切到组外的首页
    expect(saved.activeKey).toBe('apps')
    expect(saved.collapsedGroups).toEqual(['team:12'])

    useAppStore.setState({ userInfo: null })
    expect(state().tabs).toEqual([])
    expect(state().activeKey).toBe('')
    expect(state().collapsedGroups).toEqual([])
    expect(window.sessionStorage.getItem('moai-web-tabs:u1')).toBeNull()
  })

  it('切换账号时不继承上一个用户的标签', () => {
    useAppStore.setState({ userInfo: { userId: 'u1' } })
    openAt('/team/12')
    useAppStore.setState({ userInfo: { userId: 'u2' } })
    expect(state().tabs).toEqual([])
    openAt('/settings')
    expect(window.sessionStorage.getItem('moai-web-tabs:u2')).toContain('settings')
  })

  it('刷新后按会话恢复标签列表（含标题与地址），非法与过期条目丢弃，收起状态只对仍存在的分组有效', async () => {
    window.sessionStorage.setItem(
      'moai-web-tabs:u9',
      JSON.stringify({
        version: 2,
        activeKey: 'team:12:wiki:7',
        collapsedGroups: ['team:12', 'team:99'],
        tabs: [
          { key: 'apps', pathname: '/apps', search: '', title: '', createdAt: 1, lastActiveAt: 5 },
          { key: 'team:12:members', pathname: '/team/12/members', search: '', title: '', createdAt: 1, lastActiveAt: 8 },
          { key: 'team:12:wiki:7', pathname: '/team/12/wiki/7', search: '', title: '产品手册', createdAt: 1, lastActiveAt: 9 },
          // 身份与当前解析规则对不上（规则已变更：团队页旧身份是整个团队一个标签）
          { key: 'team:34', pathname: '/team/34/members', search: '', title: '', createdAt: 1, lastActiveAt: 8 },
          // 非站内路径
          { key: 'path://evil', pathname: '//evil.example', search: '', title: '', createdAt: 1, lastActiveAt: 8 },
        ],
      }),
    )
    vi.resetModules()
    const appStore = await import('@/store/app')
    appStore.useAppStore.setState({ userInfo: { userId: 'u9' } })
    const tabsStore = await import('@/store/tabs')
    const restored = tabsStore.useTabStore.getState()
    expect(restored.tabs.map((tab) => tab.key)).toEqual(['apps', 'team:12:members', 'team:12:wiki:7'])
    expect(restored.activeKey).toBe('team:12:wiki:7')
    expect(restored.collapsedGroups).toEqual(['team:12'])
    expect(restored.tabs[2].title).toBe('产品手册')
    expect(restored.tabs[2].pathname).toBe('/team/12/wiki/7')
    expect(restored.tabs[2].groupKey).toBe('team:12')
    // 类别 / 文案 / 分组以当前解析规则为准
    expect(restored.tabs[1]).toMatchObject({ kind: 'team', labelKey: 'team.membersTitle', groupKey: 'team:12' })
    expect(restored.tabs[0].fixed).toBe(true)
    useAppStore.setState({ userInfo: null })
  })

  it('保活上限重新加载时读回本地偏好，非法值归零', async () => {
    window.localStorage.setItem('moai-web-tab-prefs', JSON.stringify({ keepAliveLimit: 5 }))
    vi.resetModules()
    const first = await import('@/store/tabs')
    expect(first.useTabStore.getState().keepAliveLimit).toBe(5)

    window.localStorage.setItem('moai-web-tab-prefs', JSON.stringify({ keepAliveLimit: 'abc' }))
    vi.resetModules()
    const second = await import('@/store/tabs')
    expect(second.useTabStore.getState().keepAliveLimit).toBe(0)
  })

  it('会话结构版本不符时整体丢弃', async () => {
    window.sessionStorage.setItem('moai-web-tabs:u8', JSON.stringify({ version: 1, tabs: [{ key: 'apps', pathname: '/apps' }] }))
    vi.resetModules()
    const appStore = await import('@/store/app')
    appStore.useAppStore.setState({ userInfo: { userId: 'u8' } })
    const tabsStore = await import('@/store/tabs')
    expect(tabsStore.useTabStore.getState().tabs).toEqual([])
    useAppStore.setState({ userInfo: null })
  })
})
