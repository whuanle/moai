import { Activity, useLayoutEffect, useMemo, useRef, type ReactElement } from 'react'
import { useLocation, useNavigationType, useOutlet } from 'react-router'
import { disposeAllTabs, disposeTab, TabInfoContext, type TabInfo } from '@/layouts/tabContext'
import { resolveTab } from '@/router/tabIdentity'
import { selectWarmKeys, useTabStore } from '@/store/tabs'

/** 冷标签重新挂载时，等待数据撑开文档以恢复滚动位置的最长时间 */
const SCROLL_RESTORE_TIMEOUT_MS = 1500
/** 中断滚动恢复的用户输入 */
const SCROLL_RESTORE_INTERRUPTS = ['wheel', 'touchstart', 'keydown', 'mousedown'] as const

/**
 * 恢复页面滚动位置（目标为 0 即回到页顶）。
 * 冷标签刚挂载时数据未回来、文档不够高，位置会被浏览器截断，因此逐帧重试直到到位或超时；
 * 用户一旦操作立即停止，不与用户抢滚动条。
 */
function restoreScroll(top: number) {
  if (typeof window.scrollTo !== 'function') return
  if (!(top > 0)) {
    window.scrollTo(0, 0)
    return
  }
  window.scrollTo(0, top)
  if (typeof window.requestAnimationFrame !== 'function') return
  const start = performance.now()
  let frame = 0
  const finish = () => {
    window.cancelAnimationFrame(frame)
    SCROLL_RESTORE_INTERRUPTS.forEach((name) => window.removeEventListener(name, finish))
  }
  SCROLL_RESTORE_INTERRUPTS.forEach((name) => window.addEventListener(name, finish, { passive: true, once: true }))
  const tick = () => {
    window.scrollTo(0, top)
    if (Math.abs(window.scrollY - top) < 2 || performance.now() - start > SCROLL_RESTORE_TIMEOUT_MS) {
      finish()
      return
    }
    frame = window.requestAnimationFrame(tick)
  }
  tick()
}

/**
 * 工作标签出口：替换 AppLayout 里直接渲染的 <Outlet/>。
 * - 地址 → 标签身份：每个标签缓存自己的页面元素，按标签 key 分隔挂载；
 * - 保活：在保活名额内的非激活标签用 <Activity mode="hidden"> 保持挂载（状态与 DOM 保留、副作用挂起），
 *   其余标签切走即卸载，切回重新挂载；
 * - 滚动位置：切走前记下、切回恢复一次；后退/前进交给浏览器原生的历史滚动恢复。
 */
export function TabOutlet() {
  const location = useLocation()
  const navigationType = useNavigationType()
  const outlet = useOutlet()
  const tabs = useTabStore((state) => state.tabs)
  const keepAliveLimit = useTabStore((state) => state.keepAliveLimit)
  const activeKey = useMemo(() => resolveTab(location.pathname).key, [location.pathname])

  // 每个标签缓存自己的页面元素（保活标签隐藏期间靠它保持挂载）
  const outletCache = useRef(new Map<string, ReactElement>())
  if (outlet) outletCache.current.set(activeKey, outlet)
  // 注入页面的标签信息（key + 刷新序号）
  const tabInfoCache = useRef(new Map<string, TabInfo>())

  // 切走前（DOM 变更前）记下当前标签的滚动位置
  useLayoutEffect(() => {
    return () => {
      useTabStore.getState().setScrollTop(activeKey, window.scrollY)
    }
  }, [activeKey])

  const previousPathname = useRef(location.pathname)
  useLayoutEffect(() => {
    const store = useTabStore.getState()
    store.open(resolveTab(location.pathname), { pathname: location.pathname, search: location.search })

    const pathnameChanged = previousPathname.current !== location.pathname
    previousPathname.current = location.pathname
    // 后退/前进由浏览器按历史条目恢复滚动；前进/替换导航（点标签、点菜单、标签内切分区）回到该标签记住的位置
    // （标签内继续跳转时记的位置已清零，即回到页顶）
    if (!pathnameChanged || navigationType === 'POP') return
    const target = useTabStore.getState().tabs.find((tab) => tab.key === activeKey)?.scrollTop ?? 0
    // 只恢复一次：标签内继续跳转（切分区等）回到页顶
    store.setScrollTop(activeKey, 0)
    restoreScroll(target)
  }, [location.key, location.pathname, location.search, navigationType, activeKey])

  const warmKeys = useMemo(() => selectWarmKeys(tabs, activeKey, keepAliveLimit), [tabs, activeKey, keepAliveLimit])
  const tabByKey = useMemo(() => new Map(tabs.map((tab) => [tab.key, tab])), [tabs])
  const residentKeys = useMemo(() => [activeKey, ...warmKeys], [activeKey, warmKeys])

  // 已关闭或被淘汰出保活名额的标签释放缓存的页面元素。
  // 被淘汰的页面是在隐藏状态下卸载的，React 不会再触发其副作用的清理：
  // 后台任务的收尾走 useTabDisposed 的回收通知，状态标记（未保存/进行中）在这里一并清零
  useLayoutEffect(() => {
    for (const key of outletCache.current.keys()) {
      if (residentKeys.includes(key)) continue
      outletCache.current.delete(key)
      disposeTab(key)
      useTabStore.getState().clearFlags(key)
    }
  }, [residentKeys])

  // 出口卸载（离开外壳布局）：隐藏的保活页面同样不会收到副作用的清理，统一通知回收
  useLayoutEffect(() => disposeAllTabs, [])

  return residentKeys.map((key) => {
    const tab = tabByKey.get(key)
    const element = outletCache.current.get(key)
    if (!tab || !element) return null
    // 同一标签同一刷新序号内保持同一个对象，避免每次渲染都让页面内的标签上下文消费者重渲染
    let info = tabInfoCache.current.get(key)
    if (!info || info.reloadSeq !== tab.reloadSeq) {
      info = { key, reloadSeq: tab.reloadSeq }
      tabInfoCache.current.set(key, info)
    }
    return (
      <Activity key={key} mode={key === activeKey ? 'visible' : 'hidden'}>
        {/* 刷新序号作为 key：自增即整页重挂载 */}
        <TabInfoContext.Provider key={tab.reloadSeq} value={info}>
          {element}
        </TabInfoContext.Provider>
      </Activity>
    )
  })
}
