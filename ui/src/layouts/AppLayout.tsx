import { useEffect, useLayoutEffect, useRef } from 'react'
import { Layout, theme as antdTheme } from 'antd'
import { useLocation, useNavigate } from 'react-router'
import { AppSider } from './components/AppSider'
import { TabBar } from './components/TabBar'
import { TabOutlet } from './TabOutlet'
import { useEventPush } from './useEventPush'
import { useSystemName } from './useSystemLogo'
import { isFullscreenPath, isSecondaryNavPath } from './shellRoutes'
import { useShellStore } from '@/store/shell'
import { useTabStore } from '@/store/tabs'

const { Content } = Layout

export function AppLayout() {
  const location = useLocation()
  const navigate = useNavigate()
  const { token } = antdTheme.useToken()
  const shellFullscreen = useShellStore((s) => s.fullscreen)
  const setTabBarHeight = useShellStore((s) => s.setTabBarHeight)
  // 标签条首次出现的这一帧要同步测量（它比外壳晚一拍渲染），不能只靠 ResizeObserver 的事后回调
  const hasTabs = useTabStore((s) => s.tabs.length > 0)
  const systemName = useSystemName()
  const tabBarRef = useRef<HTMLDivElement>(null)
  // 团队二级页不渲染一级侧边栏；设计器/对话分区为真全屏（内容区去掉全局内边距），其余由页面经外壳状态标记
  const hideSider = isSecondaryNavPath(location.pathname)
  const fullscreen = isFullscreenPath(location.pathname) || shellFullscreen

  // 站内信/事件推送：登录期间维持 /hub/moai 连接，message.new 事件驱动角标与右上角通知
  useEventPush(navigate)

  // 浏览器标签页标题跟随系统设置中的网站名称（侧边栏隐藏的二级页面也保持生效）
  useEffect(() => {
    document.title = systemName
  }, [systemName])

  // 标签栏实际高度同步为全局 CSS 变量 --moai-tabbar-h，并写入外壳状态：
  // 页面内按视口高度计算的面板、吸顶元素据此让出标签栏（标签栏吸顶在内容区上方）
  const measureTabBar = useRef<() => void>(() => undefined)
  measureTabBar.current = () => {
    const node = tabBarRef.current
    if (!node) return
    const height = node.offsetHeight
    document.documentElement.style.setProperty('--moai-tabbar-h', `${height}px`)
    setTabBarHeight(height)
  }
  useLayoutEffect(() => measureTabBar.current(), [hasTabs])
  useLayoutEffect(() => {
    measureTabBar.current()
    const node = tabBarRef.current
    const root = document.documentElement
    if (!node || typeof ResizeObserver === 'undefined') return
    // 字号缩放等导致的后续尺寸变化由观察者兜底
    const observer = new ResizeObserver(() => measureTabBar.current())
    observer.observe(node)
    return () => {
      observer.disconnect()
      root.style.removeProperty('--moai-tabbar-h')
    }
  }, [])

  return (
    <Layout style={{ minHeight: '100vh' }}>
      {!hideSider && <AppSider />}
      <Layout style={{ minWidth: 0 }}>
        {/* 工作标签栏：吸顶在右侧内容区顶部（压住页面内的吸顶表头，但仍低于弹层），团队二级页与全屏页下同样保留 */}
        <div
          ref={tabBarRef}
          className="moai-tabbar-sticky"
          style={{ zIndex: token.zIndexPopupBase - 200, borderBottom: `1px solid ${token.colorSplit}` }}
        >
          <TabBar />
        </div>
        <Content style={{ padding: fullscreen ? 0 : 24 }}>
          <TabOutlet />
        </Content>
      </Layout>
    </Layout>
  )
}
