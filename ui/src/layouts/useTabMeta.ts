import { useCallback, useEffect } from 'react'
import { useTabKey } from '@/layouts/tabContext'
import { isTabResident, useTabStore, type TabFlag } from '@/store/tabs'

/**
 * 页面回写自身标签的状态标记（未保存 / 进行中）；页面真正卸载即清零。
 * 保活期间被隐藏时副作用的清理同样会执行，但页面还挂着，标记保留（标签条上照常可见）；
 * 隐藏期间被挤出保活名额不会再触发清理，由 TabOutlet 回收页面时清零。
 */
function useTabFlag(flag: TabFlag, value: boolean) {
  const tabKey = useTabKey()
  useEffect(() => {
    if (!tabKey) return
    useTabStore.getState().setFlag(tabKey, flag, value)
    return () => {
      if (isTabResident(useTabStore.getState(), tabKey)) return
      useTabStore.getState().setFlag(tabKey, flag, false)
    }
  }, [tabKey, flag, value])
}

/** 资源页回写标签标题（团队名/应用名/知识库名/图谱名）；名称未就绪时不覆盖已有标题 */
export function useTabTitle(title?: string | null) {
  const tabKey = useTabKey()
  useEffect(() => {
    if (tabKey && title) useTabStore.getState().setTitle(tabKey, title)
  }, [tabKey, title])
}

/** 页面有未保存修改：标签上显示圆点 */
export function useTabDirty(dirty: boolean) {
  useTabFlag('dirty', dirty)
}

/**
 * 「进行中」标记的写入函数：页面有后台任务（如对话生成）时置 true，任务结束置 false。
 * 不做成随渲染声明的钩子：保活隐藏期间副作用被挂起、而后台任务恰恰在隐藏期间继续，
 * 标记必须跟着任务实时变化，所以由任务的发起与收尾直接调用（事件回调 / 异步流程里均可）。
 */
export function useSetTabBusy(): (busy: boolean) => void {
  const tabKey = useTabKey()
  return useCallback((busy: boolean) => {
    if (tabKey) useTabStore.getState().setFlag(tabKey, 'busy', busy)
  }, [tabKey])
}
