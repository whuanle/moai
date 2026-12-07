import { createContext, useContext, useEffect, useRef } from 'react'
import { isTabResident, useTabStore } from '@/store/tabs'

/**
 * 当前页面所属的工作标签，由 TabOutlet 按标签注入。
 * 页面回写标签状态（标题/未保存/进行中）时用它定位标签——不能用地址反推：保活的隐藏页面读到的地址是激活标签的。
 */
export interface TabInfo {
  /** 标签 key；空串 = 页面不在标签出口内（如独立渲染、测试） */
  key: string
  /** 页面挂载时的标签刷新序号：标签被刷新后序号变化，旧页面实例据此知道自己已被替换 */
  reloadSeq: number
}

const NO_TAB: TabInfo = { key: '', reloadSeq: 0 }

export const TabInfoContext = createContext<TabInfo>(NO_TAB)

export function useTabInfo(): TabInfo {
  return useContext(TabInfoContext)
}

export function useTabKey(): string {
  return useContext(TabInfoContext).key
}

/** 登记在册的页面回收回调：一个标签只保留当前刷新序号的那一份 */
interface TabDisposer {
  reloadSeq: number
  run: () => void
}

const tabDisposers = new Map<string, TabDisposer>()

/**
 * 页面真正卸载时执行 dispose，用来结束不随副作用自动收尾的后台任务（如进行中的对话流）。
 *
 * 工作标签保活下「切到其它标签」只是隐藏页面：副作用会被清理（再切回时重新执行），页面并没有卸载；
 * 而隐藏状态下被回收时 React 又不会再触发清理。副作用自己分不清这两种情况，所以统一到这里：
 * - 可见状态下卸载：本钩子的清理直接执行 dispose；
 * - 隐藏状态下回收（关闭 / 刷新 / 挤出保活名额 / 出口卸载）：由 TabOutlet 经 disposeTab / disposeAllTabs 通知。
 * - 只是隐藏：不执行，登记保留。
 */
export function useTabDisposed(dispose: () => void) {
  const { key, reloadSeq } = useTabInfo()
  const disposeRef = useRef(dispose)
  disposeRef.current = dispose
  useEffect(() => {
    // 每次挂载只执行一次（可见卸载与回收通知可能先后都到达）
    let disposed = false
    const run = () => {
      if (disposed) return
      disposed = true
      disposeRef.current()
    }
    // 不在标签出口内：卸载即回收
    if (!key) return run
    // 同一标签的旧页面实例已被刷新替换（隐藏状态下替换不会再触发旧实例的清理）：先通知它回收
    const previous = tabDisposers.get(key)
    if (previous && previous.reloadSeq !== reloadSeq) previous.run()
    tabDisposers.set(key, { reloadSeq, run })
    return () => {
      const state = useTabStore.getState()
      const tab = state.tabs.find((item) => item.key === key)
      // 仍驻留（激活 / 保活隐藏中）且未被刷新：只是被隐藏，登记保留待回收通知
      if (tab && tab.reloadSeq === reloadSeq && isTabResident(state, key)) return
      const entry = tabDisposers.get(key)
      if (entry?.reloadSeq === reloadSeq) tabDisposers.delete(key)
      run()
    }
  }, [key, reloadSeq])
}

/** 回收指定标签的页面（页面已被挤出保活名额、不再挂载时由 TabOutlet 调用） */
export function disposeTab(key: string) {
  const entry = tabDisposers.get(key)
  if (!entry) return
  tabDisposers.delete(key)
  entry.run()
}

/** 标签出口卸载：回收全部仍登记在册的页面 */
export function disposeAllTabs() {
  for (const key of Array.from(tabDisposers.keys())) disposeTab(key)
}
