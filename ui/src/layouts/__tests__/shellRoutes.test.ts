import { describe, expect, it } from 'vitest'
import { isFullscreenPath, isSecondaryNavPath } from '../shellRoutes'

describe('外壳地址判定', () => {
  it('团队及其下属页面隐藏一级侧边栏', () => {
    expect(isSecondaryNavPath('/team/1')).toBe(true)
    expect(isSecondaryNavPath('/team/1/app/abc/design')).toBe(true)
    expect(isSecondaryNavPath('/team/1/wiki/7/document/9')).toBe(true)
    // 团队列表本身是一级页面
    expect(isSecondaryNavPath('/team')).toBe(false)
    expect(isSecondaryNavPath('/apps')).toBe(false)
  })

  it('应用对话与流程设计器分区为真全屏（可带会话段、可带结尾斜杠）', () => {
    expect(isFullscreenPath('/team/1/app/abc/chat')).toBe(true)
    expect(isFullscreenPath('/team/1/app/abc/chat/')).toBe(true)
    expect(isFullscreenPath('/team/1/app/abc/chat/sess-1')).toBe(true)
    expect(isFullscreenPath('/team/1/app/abc/design')).toBe(true)
    expect(isFullscreenPath('/team/1/app/abc/design/')).toBe(true)
  })

  it('同名前缀的其它分区与普通页面不是全屏', () => {
    expect(isFullscreenPath('/team/1/app/abc/chatx')).toBe(false)
    expect(isFullscreenPath('/team/1/app/abc/config')).toBe(false)
    expect(isFullscreenPath('/team/1/app/abc')).toBe(false)
    expect(isFullscreenPath('/apps')).toBe(false)
  })
})
