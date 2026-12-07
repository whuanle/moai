import { App } from 'antd'
import { useEffect, useRef } from 'react'
import { useTranslation } from 'react-i18next'
import { useBlocker, type BlockerFunction } from 'react-router'
import { resolveTab } from '@/router/tabIdentity'
import { useTabStore } from '@/store/tabs'

/** 切换到其它标签是否需要先确认：激活标签有未保存修改，且离开后页面不保活（修改会丢） */
const shouldConfirmLeave: BlockerFunction = ({ nextLocation }) => {
  const state = useTabStore.getState()
  const tab = state.tabs.find((item) => item.key === state.activeKey)
  if (!tab?.dirty || (tab.keepAlive && state.keepAliveLimit > 0)) return false
  return resolveTab(nextLocation.pathname).key !== state.activeKey
}

/**
 * 离开拦截：激活页面有未保存修改时，切到其它标签（点标签 / 点菜单 / 前进后退）先确认。
 * 关闭与刷新标签的确认在 TabBar；这里兜住一切会让页面卸载的站内导航。
 * 保活名额内离开后页面仍挂着（修改不丢），不拦截。
 */
export function TabLeaveGuard() {
  const { modal } = App.useApp()
  const { t } = useTranslation()
  const blocker = useBlocker(shouldConfirmLeave)
  const dialog = useRef<ReturnType<typeof modal.confirm> | null>(null)

  useEffect(() => {
    if (blocker.state !== 'blocked') return
    const actions = { onOk: () => blocker.proceed(), onCancel: () => blocker.reset() }
    // 确认框开着时用户又点了别的目标：导航会再次被拦下，把确认框的动作更新为最新的目标
    if (dialog.current) {
      dialog.current.update(actions)
      return
    }
    dialog.current = modal.confirm({
      title: t('tabs.dirtyLeaveTitle'),
      content: t('tabs.dirtyLeaveContent'),
      okText: t('tabs.dirtyLeaveOk'),
      cancelText: t('common.cancel'),
      okButtonProps: { danger: true },
      maskClosable: false,
      ...actions,
    })
  })

  useEffect(() => {
    // 拦截结束（已离开 / 已取消）后确认框随之关闭
    if (blocker.state === 'blocked' || !dialog.current) return
    dialog.current.destroy()
    dialog.current = null
  }, [blocker.state])

  useEffect(() => () => dialog.current?.destroy(), [])

  return null
}
