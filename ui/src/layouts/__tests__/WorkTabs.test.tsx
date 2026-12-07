import { useState } from 'react'
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { App } from 'antd'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryRouter, Link, RouterProvider, useParams } from 'react-router'
import { TabBar } from '../components/TabBar'
import { TabOutlet } from '../TabOutlet'
import { useTabDisposed, useTabKey } from '../tabContext'
import { useSetTabBusy, useTabDirty, useTabTitle } from '../useTabMeta'
import { useAppStore } from '@/store/app'
import { useTabStore } from '@/store/tabs'
import { getMyTeams } from '@/api/team'

vi.mock('@/api/team', () => ({ getMyTeams: vi.fn().mockResolvedValue([]) }))

/** 首页：记录挂载次数（验证「刷新」会重挂载） */
let homeMounts = 0
function HomePage() {
  homeMounts += 1
  return (
    <div data-testid="page-apps">
      <Link to="/prompt-market">to-prompt-market</Link>
      <Link to="/team/12/members">to-team-12</Link>
      <Link to="/team/34">to-team-34</Link>
      <Link to="/keep">to-keep</Link>
    </div>
  )
}

function PromptMarketPage() {
  return (
    <div data-testid="page-prompt-market">
      <Link to="/prompts/new">to-prompt-new</Link>
    </div>
  )
}

/** 团队分区页：标签标题取分区文案键（不再由页面回写团队名） */
function TeamPage() {
  const { teamId, section } = useParams()
  return (
    <div data-testid={`page-team-${teamId}-${section ?? 'apps'}`}>
      <Link to={`/team/${teamId}/knowledge`}>to-knowledge</Link>
      <Link to={`/team/${teamId}/app/abc/chat`}>to-chat</Link>
      <Link to="/apps">team-to-apps</Link>
    </div>
  )
}

/** 对话页：点按钮即有一个「生成中」的后台任务，由 finishStream 结束（模拟流式收尾，不经副作用） */
let finishStream: (() => void) | null = null
function ChatPage() {
  const setTabBusy = useSetTabBusy()
  useTabTitle('公开助手')
  return (
    <div data-testid="page-chat">
      <button
        data-testid="stream-start"
        onClick={() => {
          setTabBusy(true)
          finishStream = () => setTabBusy(false)
        }}
      >
        start-stream
      </button>
      <Link to="/apps">chat-to-apps</Link>
    </div>
  )
}

/** 可保活页：带页面内状态、未保存标记与回收通知（登记收到的标签 key） */
const disposeLog: string[] = []
function KeepPage() {
  const tabKey = useTabKey()
  const [count, setCount] = useState(0)
  useTabDisposed(() => disposeLog.push(tabKey))
  useTabDirty(true)
  return (
    <div data-testid="page-keep">
      <span data-testid="keep-count">{count}</span>
      <button data-testid="keep-inc" onClick={() => setCount((value) => value + 1)}>
        +1
      </button>
      <Link to="/apps">keep-to-apps</Link>
    </div>
  )
}

/** 流程设计器类页面：不参与保活，离开即卸载；有未保存修改 */
let designMounts = 0
function DesignPage() {
  useTabDirty(true)
  designMounts += 1
  return <div data-testid="page-design" />
}

/** 外壳的最小组合：标签条 + 标签出口（AppLayout 里就是这样接的） */
function Shell() {
  return (
    <>
      <TabBar />
      <TabOutlet />
    </>
  )
}

// 离开拦截（useBlocker）只存在于数据路由下，与线上一致
function renderAt(path: string) {
  const router = createMemoryRouter(
    [
      {
        path: '/',
        element: <Shell />,
        children: [
          { path: 'apps', element: <HomePage /> },
          { path: 'prompt-market', element: <PromptMarketPage /> },
          { path: 'prompts/new', element: <div data-testid="page-prompt-new" /> },
          { path: 'team/:teamId/app/:appId/chat', element: <ChatPage /> },
          { path: 'team/:teamId/app/:appId/design', element: <DesignPage /> },
          { path: 'team/:teamId/:section?', element: <TeamPage /> },
          { path: 'keep', element: <KeepPage /> },
        ],
      },
    ],
    { initialEntries: [path] },
  )
  render(
    <App>
      <RouterProvider router={router} />
    </App>,
  )
  return router
}

const tabNamed = (name: RegExp) => screen.getByRole('tab', { name })
const tabNode = (key: string) => document.querySelector(`.ant-tabs-tab[data-node-key="${key}"]`) as HTMLElement
/** 标签条上实际渲染的顺序（分组头的 key 以 group: 开头） */
const barKeys = () => [...document.querySelectorAll('.ant-tabs-tab')].map((node) => node.getAttribute('data-node-key'))
/** 关闭按钮在标签内容里（卡片外观由标签内容自绘），按标签 key 定位 */
const removeButton = (key: string) => tabNode(key).querySelector('.moai-tab-close') as HTMLElement
const confirmDialog = () => document.querySelector('.ant-modal-confirm')
const tabOf = (key: string) => useTabStore.getState().tabs.find((tab) => tab.key === key)
const storeKeys = () => useTabStore.getState().tabs.map((tab) => tab.key)
/** 分组头（团队名未知时显示占位文案键，收起后文案后跟标签数） */
const GROUP_12 = 'group:team:12'
const groupChip = () => tabNamed(/tabs\.placeholder\.teamGroup/)

beforeEach(() => {
  homeMounts = 0
  designMounts = 0
  disposeLog.length = 0
  finishStream = null
  window.sessionStorage.clear()
  useAppStore.setState({ userInfo: null, myTeams: [] })
  vi.mocked(getMyTeams).mockClear()
  vi.mocked(getMyTeams).mockResolvedValue([])
  // jsdom 未实现页面滚动：出口在前进导航时会回到页顶/恢复位置，这里记录调用即可
  vi.spyOn(window, 'scrollTo').mockImplementation(() => undefined)
  useTabStore.getState().reset()
  useTabStore.getState().setKeepAliveLimit(0)
})

afterEach(() => {
  vi.restoreAllMocks()
})

describe('工作标签条', () => {
  it('首次进入首页：只有固定的首页标签，不渲染关闭按钮', async () => {
    renderAt('/apps')
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())
    expect(tabNamed(/nav\.apps/)).toHaveAttribute('aria-selected', 'true')
    expect(document.querySelectorAll('.moai-tab-close')).toHaveLength(0)
    expect(storeKeys()).toEqual(['apps'])
  })

  it('打开菜单页新增标签；菜单内子路径归入同一标签不新增', async () => {
    renderAt('/apps')
    fireEvent.click(await screen.findByText('to-prompt-market'))
    await waitFor(() => expect(screen.getByTestId('page-prompt-market')).toBeInTheDocument())
    expect(storeKeys()).toEqual(['apps', 'promptMarket'])
    expect(tabNamed(/nav\.promptMarket/)).toHaveAttribute('aria-selected', 'true')

    fireEvent.click(screen.getByText('to-prompt-new'))
    await waitFor(() => expect(screen.getByTestId('page-prompt-new')).toBeInTheDocument())
    expect(storeKeys()).toEqual(['apps', 'promptMarket'])
    expect(tabOf('promptMarket')?.pathname).toBe('/prompts/new')
  })

  it('点标签回到该标签最后访问的地址；点过的页面标签保留在标签条上', async () => {
    renderAt('/prompt-market')
    fireEvent.click(await screen.findByText('to-prompt-new'))
    await waitFor(() => expect(screen.getByTestId('page-prompt-new')).toBeInTheDocument())

    fireEvent.click(tabNamed(/nav\.apps/))
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())
    expect(tabNamed(/nav\.promptMarket/)).toHaveAttribute('aria-selected', 'false')

    fireEvent.click(tabNamed(/nav\.promptMarket/))
    await waitFor(() => expect(screen.getByTestId('page-prompt-new')).toBeInTheDocument())
    expect(screen.queryByTestId('page-prompt-market')).not.toBeInTheDocument()
  })

  it('团队标签按团队分组：每个分区各成一个标签，组前是分组头；不同团队各占一组、互不相混', async () => {
    renderAt('/apps')
    fireEvent.click(await screen.findByText('to-team-12'))
    await waitFor(() => expect(screen.getByTestId('page-team-12-members')).toBeInTheDocument())
    fireEvent.click(screen.getByText('to-knowledge'))
    await waitFor(() => expect(screen.getByTestId('page-team-12-knowledge')).toBeInTheDocument())
    fireEvent.click(screen.getByText('team-to-apps'))
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())
    fireEvent.click(screen.getByText('to-team-34'))
    await waitFor(() => expect(screen.getByTestId('page-team-34-apps')).toBeInTheDocument())

    // 一级标签在前；分组按首次打开的先后排列，组内标签连续
    expect(storeKeys()).toEqual(['apps', 'team:12:members', 'team:12:knowledge', 'team:34:apps'])
    expect(barKeys()).toEqual(['apps', GROUP_12, 'team:12:members', 'team:12:knowledge', 'group:team:34', 'team:34:apps'])
    expect(tabOf('team:12:members')?.groupKey).toBe('team:12')
    // 分区标签显示分区文案键
    expect(within(tabNode('team:12:members')).getByText('team.membersTitle')).toBeInTheDocument()

    // 点另一个分组的分组头：进入该组最近使用的标签（团队 12 的知识库）
    fireEvent.click(tabNode(GROUP_12))
    await waitFor(() => expect(screen.getByTestId('page-team-12-knowledge')).toBeInTheDocument())
    expect(useTabStore.getState().activeKey).toBe('team:12:knowledge')
  })

  it('分组头显示团队名（团队列表为空时自动拉取一次）；资源标签只显示资源名', async () => {
    vi.mocked(getMyTeams).mockResolvedValueOnce([{ teamId: '12', name: '研发团队' }])
    renderAt('/team/12/app/abc/chat')
    await waitFor(() => expect(tabNode(GROUP_12).querySelector('.moai-tab-group-name')).toHaveTextContent('研发团队'))
    expect(getMyTeams).toHaveBeenCalledTimes(1)
    // 资源标签不再带团队名前缀：团队由分组头标识
    expect(tabNamed(/公开助手/).querySelector('.moai-tab-team')).toBeNull()
  })

  it('关闭激活标签后激活相邻标签，被关闭的标签与空掉的分组头从标签条移除', async () => {
    renderAt('/team/12')
    fireEvent.click(await screen.findByText('nav.apps'))
    fireEvent.click(screen.getByText('to-team-34'))
    await waitFor(() => expect(screen.getByTestId('page-team-34-apps')).toBeInTheDocument())
    expect(barKeys()).toEqual(['apps', GROUP_12, 'team:12:apps', 'group:team:34', 'team:34:apps'])

    // 关闭按钮与标签按钮是同级节点，按标签 key 定位
    fireEvent.click(removeButton('team:34:apps'))
    await waitFor(() => expect(screen.getByTestId('page-team-12-apps')).toBeInTheDocument())
    expect(storeKeys()).toEqual(['apps', 'team:12:apps'])
    expect(useTabStore.getState().activeKey).toBe('team:12:apps')
    expect(tabNode('team:34:apps')).toBeNull()
    expect(tabNode('group:team:34')).toBeNull()
    expect(barKeys()).toEqual(['apps', GROUP_12, 'team:12:apps'])
  })

  it('分组头的 × 关闭整个标签组并回到组外相邻标签；右键组内标签也可关闭标签组', async () => {
    renderAt('/apps')
    fireEvent.click(await screen.findByText('to-team-12'))
    await waitFor(() => expect(screen.getByTestId('page-team-12-members')).toBeInTheDocument())
    fireEvent.click(screen.getByText('to-knowledge'))
    await waitFor(() => expect(screen.getByTestId('page-team-12-knowledge')).toBeInTheDocument())

    fireEvent.click(removeButton(GROUP_12))
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())
    expect(storeKeys()).toEqual(['apps'])
    expect(barKeys()).toEqual(['apps'])
    expect(useTabStore.getState().activeKey).toBe('apps')

    fireEvent.click(screen.getByText('to-team-12'))
    await waitFor(() => expect(screen.getByTestId('page-team-12-members')).toBeInTheDocument())
    fireEvent.contextMenu(tabNode('team:12:members').querySelector('.moai-tab-label') as HTMLElement)
    fireEvent.click(await screen.findByText('tabs.closeGroup'))
    await waitFor(() => expect(storeKeys()).toEqual(['apps']))
    expect(screen.getByTestId('page-apps')).toBeInTheDocument()
  })

  it('点分组头收起当前分组并切到组外相邻标签；再点分组头展开并回到组内最近使用的标签', async () => {
    renderAt('/apps')
    fireEvent.click(await screen.findByText('to-team-12'))
    await waitFor(() => expect(screen.getByTestId('page-team-12-members')).toBeInTheDocument())
    fireEvent.click(screen.getByText('to-knowledge'))
    await waitFor(() => expect(screen.getByTestId('page-team-12-knowledge')).toBeInTheDocument())
    expect(barKeys()).toEqual(['apps', GROUP_12, 'team:12:members', 'team:12:knowledge'])

    // 当前所在的分组：收起，组内标签不在标签条上，分组头带标签数；切到组外（首页）
    fireEvent.click(groupChip())
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())
    expect(barKeys()).toEqual(['apps', GROUP_12])
    expect(tabNode(GROUP_12)).toHaveTextContent('tabs.placeholder.teamGroup2')
    expect(storeKeys()).toEqual(['apps', 'team:12:members', 'team:12:knowledge'])
    expect(useTabStore.getState().activeKey).toBe('apps')

    // 已收起的分组：展开并回到最近使用的标签（知识库）
    fireEvent.click(groupChip())
    await waitFor(() => expect(screen.getByTestId('page-team-12-knowledge')).toBeInTheDocument())
    expect(barKeys()).toEqual(['apps', GROUP_12, 'team:12:members', 'team:12:knowledge'])
    expect(useTabStore.getState().collapsedGroups).toEqual([])

    // 导航到已收起分组里的标签：自动展开
    fireEvent.click(screen.getByText('team-to-apps'))
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())
    act(() => {
      useTabStore.getState().collapseGroup('team:12')
    })
    expect(barKeys()).toEqual(['apps', GROUP_12])
    fireEvent.click(screen.getByText('to-team-12'))
    await waitFor(() => expect(screen.getByTestId('page-team-12-members')).toBeInTheDocument())
    expect(barKeys()).toEqual(['apps', GROUP_12, 'team:12:members', 'team:12:knowledge'])
  })

  it('右键分组头：收起标签组（当前不在组内时激活标签不变）/ 展开标签组', async () => {
    renderAt('/team/12/members')
    fireEvent.click(await screen.findByText('to-knowledge'))
    await waitFor(() => expect(screen.getByTestId('page-team-12-knowledge')).toBeInTheDocument())
    fireEvent.click(screen.getByText('team-to-apps'))
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())

    fireEvent.contextMenu(tabNode(GROUP_12).querySelector('.moai-tab-group-label') as HTMLElement)
    fireEvent.click(await screen.findByText('tabs.groupCollapse'))
    await waitFor(() => expect(barKeys()).toEqual(['apps', GROUP_12]))
    expect(screen.getByTestId('page-apps')).toBeInTheDocument()
    expect(useTabStore.getState().activeKey).toBe('apps')

    fireEvent.contextMenu(tabNode(GROUP_12).querySelector('.moai-tab-group-label') as HTMLElement)
    fireEvent.click(await screen.findByText('tabs.groupExpand'))
    await waitFor(() => expect(barKeys()).toEqual(['apps', GROUP_12, 'team:12:members', 'team:12:knowledge']))
    expect(screen.getByTestId('page-apps')).toBeInTheDocument()
  })

  it('刷新标签：页面重挂载一次', async () => {
    renderAt('/apps')
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())
    expect(homeMounts).toBe(1)
    act(() => {
      useTabStore.getState().reload('apps')
    })
    await waitFor(() => expect(homeMounts).toBe(2))
  })

  it('切走的滚动位置切回时恢复一次', async () => {
    Object.defineProperty(window, 'scrollY', { value: 640, configurable: true })
    renderAt('/team/12/members')

    // 切到首页：首页记的位置是 0，回到页顶
    fireEvent.click(await screen.findByText('nav.apps'))
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())
    expect(window.scrollTo).toHaveBeenLastCalledWith(0, 0)
    expect(tabOf('team:12:members')?.scrollTop).toBe(640)

    // 切回团队标签：恢复切走前的位置，并且只恢复一次（之后清零）
    fireEvent.click(tabNamed(/team\.membersTitle/))
    await waitFor(() => expect(screen.getByTestId('page-team-12-members')).toBeInTheDocument())
    expect(window.scrollTo).toHaveBeenLastCalledWith(0, 640)
    expect(tabOf('team:12:members')?.scrollTop).toBe(0)
    Object.defineProperty(window, 'scrollY', { value: 0, configurable: true, writable: true })
  })

  it('对话标签显示进行中标记；保活隐藏期间保留，后台任务结束即清除', async () => {
    const CHAT_KEY = 'team:12:app:abc:chat'
    useTabStore.getState().setKeepAliveLimit(3)
    renderAt('/team/12/app/abc/chat')
    fireEvent.click(await screen.findByTestId('stream-start'))
    await waitFor(() => expect(tabNode(CHAT_KEY).querySelector('.moai-tab-dot-busy')).toBeInTheDocument())

    // 切到首页：对话页隐藏但保持挂载，标记仍在
    fireEvent.click(tabNamed(/nav\.apps/))
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())
    expect(screen.getByTestId('page-chat')).not.toBeVisible()
    expect(tabNode(CHAT_KEY).querySelector('.moai-tab-dot-busy')).toBeInTheDocument()

    // 流在隐藏期间结束：标记随之清除（由任务的收尾直接写入，不依赖页面副作用）
    act(() => finishStream?.())
    await waitFor(() => expect(tabNode(CHAT_KEY).querySelector('.moai-tab-dot-busy')).toBeNull())
    expect(screen.getByTestId('page-chat')).toBeInTheDocument()
  })

  it('关闭有对话仍在生成的标签组先确认，取消后标签不变', async () => {
    const CHAT_KEY = 'team:12:app:abc:chat'
    useTabStore.getState().setKeepAliveLimit(3)
    renderAt('/team/12/app/abc/chat')
    fireEvent.click(await screen.findByTestId('stream-start'))
    await waitFor(() => expect(tabNode(CHAT_KEY).querySelector('.moai-tab-dot-busy')).toBeInTheDocument())
    fireEvent.click(screen.getByText('chat-to-apps'))
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())

    fireEvent.click(removeButton(GROUP_12))
    await waitFor(() => expect(screen.getAllByText('tabs.busyCloseTitle').length).toBeGreaterThan(0))
    fireEvent.click(await screen.findByText('common.cancel'))
    expect(storeKeys()).toEqual(['apps', CHAT_KEY])
    expect(tabNode(CHAT_KEY)).not.toBeNull()
  })

  it('直接关闭有对话仍在生成的标签不拦截', async () => {
    const CHAT_KEY = 'team:12:app:abc:chat'
    useTabStore.getState().setKeepAliveLimit(3)
    renderAt('/team/12/app/abc/chat')
    fireEvent.click(await screen.findByTestId('stream-start'))
    await waitFor(() => expect(tabNode(CHAT_KEY).querySelector('.moai-tab-dot-busy')).toBeInTheDocument())
    fireEvent.click(screen.getByText('chat-to-apps'))
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())

    fireEvent.click(removeButton(CHAT_KEY))
    await waitFor(() => expect(storeKeys()).toEqual(['apps']))
    expect(confirmDialog()).toBeNull()
    await waitFor(() => expect(screen.queryByTestId('page-chat')).not.toBeInTheDocument())
  })

  it('右键后台标签选菜单项不会顺带切到该标签', async () => {
    renderAt('/apps')
    fireEvent.click(await screen.findByText('to-prompt-market'))
    await waitFor(() => expect(screen.getByTestId('page-prompt-market')).toBeInTheDocument())
    fireEvent.click(tabNamed(/nav\.apps/))
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())

    fireEvent.contextMenu(tabNode('promptMarket').querySelector('.moai-tab-label') as HTMLElement)
    fireEvent.click(await screen.findByText('tabs.reload'))
    expect(screen.getByTestId('page-apps')).toBeInTheDocument()
    expect(useTabStore.getState().activeKey).toBe('apps')
  })

  it('保活名额内切走的页面保持挂载：状态保留、不回收；关闭标签才回收', async () => {
    const KEEP_KEY = 'path:/keep'
    useTabStore.getState().setKeepAliveLimit(1)
    renderAt('/keep')
    fireEvent.click(await screen.findByTestId('keep-inc'))
    fireEvent.click(screen.getByTestId('keep-inc'))
    expect(screen.getByTestId('keep-count')).toHaveTextContent('2')

    fireEvent.click(screen.getByText('keep-to-apps'))
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())
    expect(screen.getByTestId('page-keep')).not.toBeVisible()
    expect(disposeLog).toEqual([])

    // 切回：页面状态原样保留
    fireEvent.click(tabNamed(/tabs\.placeholder\.menu/))
    await waitFor(() => expect(screen.getByTestId('page-keep')).toBeVisible())
    expect(screen.getByTestId('keep-count')).toHaveTextContent('2')
    expect(disposeLog).toEqual([])

    // 关闭标签：有未保存修改先确认，确认后页面卸载并收到回收通知
    fireEvent.click(removeButton(KEEP_KEY))
    expect(confirmDialog()).not.toBeNull()
    fireEvent.click(await screen.findByText('common.ok'))
    await waitFor(() => expect(screen.queryByTestId('page-keep')).not.toBeInTheDocument())
    expect(disposeLog).toEqual([KEEP_KEY])
  })

  it('保活名额内被挤出的隐藏页面：收到回收通知、未保存标记清零，标签仍在', async () => {
    useTabStore.getState().setKeepAliveLimit(1)
    renderAt('/keep')
    fireEvent.click(await screen.findByText('keep-to-apps'))
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())
    // 隐藏中的页面仍带着未保存标记
    expect(tabNode('path:/keep').querySelector('.moai-tab-dot-dirty')).toBeInTheDocument()

    // 名额只有 1 个：再打开一个保活页面，最久未用的 /keep 被挤出
    fireEvent.click(screen.getByText('to-team-12'))
    await waitFor(() => expect(screen.getByTestId('page-team-12-members')).toBeInTheDocument())
    await waitFor(() => expect(screen.queryByTestId('page-keep')).not.toBeInTheDocument())
    expect(disposeLog).toEqual(['path:/keep'])
    expect(tabOf('path:/keep')?.dirty).toBe(false)
    expect(storeKeys()).toEqual(['apps', 'path:/keep', 'team:12:members'])
  })

  it('未保存页面切到其它标签先确认：取消留在原页，确认后离开', async () => {
    const DESIGN_KEY = 'team:12:app:abc'
    renderAt('/team/12/app/abc/design')
    await waitFor(() => expect(screen.getByTestId('page-design')).toBeInTheDocument())
    expect(tabNode(DESIGN_KEY).querySelector('.moai-tab-dot-dirty')).toBeInTheDocument()

    fireEvent.click(tabNamed(/nav\.apps/))
    fireEvent.click(await screen.findByText('common.cancel'))
    // 取消：导航被撤销，仍停在原页面
    // （jsdom 不触发动画结束事件，确认框的 DOM 会停在离场态；以拦截是否撤销为准）
    expect(screen.getByTestId('page-design')).toBeInTheDocument()
    expect(useTabStore.getState().activeKey).toBe(DESIGN_KEY)

    fireEvent.click(tabNamed(/nav\.apps/))
    const leaveButtons = await screen.findAllByText('tabs.dirtyLeaveOk')
    fireEvent.click(leaveButtons[leaveButtons.length - 1])
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())
    expect(screen.queryByTestId('page-design')).not.toBeInTheDocument()
    // 页面卸载后未保存标记随之清零（标签仍在，切回时重新加载）
    expect(tabOf(DESIGN_KEY)?.dirty).toBe(false)
  })

  it('保活名额内的未保存页面切走不拦截（状态保留），关闭时才确认', async () => {
    useTabStore.getState().setKeepAliveLimit(3)
    renderAt('/keep')
    fireEvent.click(await screen.findByText('keep-to-apps'))
    await waitFor(() => expect(screen.getByTestId('page-apps')).toBeInTheDocument())
    expect(confirmDialog()).toBeNull()
    expect(screen.getByTestId('page-keep')).toBeInTheDocument()
    expect(tabNode('path:/keep').querySelector('.moai-tab-dot-dirty')).toBeInTheDocument()

    // 关闭隐藏中的未保存标签：确认后移除，激活标签不变
    fireEvent.click(removeButton('path:/keep'))
    expect(confirmDialog()).not.toBeNull()
    fireEvent.click(await screen.findByText('common.ok'))
    await waitFor(() => expect(screen.queryByTestId('page-keep')).not.toBeInTheDocument())
    expect(disposeLog).toEqual(['path:/keep'])
    expect(storeKeys()).toEqual(['apps'])
    expect(useTabStore.getState().activeKey).toBe('apps')
  })

  it('刷新未保存的标签先确认', async () => {
    renderAt('/team/12/app/abc/design')
    await waitFor(() => expect(screen.getByTestId('page-design')).toBeInTheDocument())
    expect(designMounts).toBe(1)

    // 右键标签 → 刷新 → 确认
    fireEvent.contextMenu(tabNode('team:12:app:abc').querySelector('.moai-tab-label') as HTMLElement)
    fireEvent.click(await screen.findByText('tabs.reload'))
    fireEvent.click(await screen.findByText('common.ok'))
    await waitFor(() => expect(designMounts).toBe(2))
  })
})
