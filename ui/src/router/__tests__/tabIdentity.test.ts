import { describe, expect, it } from 'vitest'
import { resolveTab } from '../tabIdentity'
import { adminNav, mainNav, resolveMenuKey, subsystemsNavItem } from '@/layouts/navItems'
import { teamSectionKeys } from '@/router/teamSections'

describe('resolveTab：地址 → 标签身份', () => {
  it('首页 /apps 是固定标签，不可关闭', () => {
    const tab = resolveTab('/apps')
    expect(tab.key).toBe('apps')
    expect(tab.fixed).toBe(true)
    expect(tab.kind).toBe('menu')
    expect(tab.labelKey).toBe('nav.apps')
  })

  it('一个菜单一个标签：菜单下的子路径归入所属菜单', () => {
    expect(resolveTab('/prompt-market').key).toBe('promptMarket')
    expect(resolveTab('/prompts').key).toBe('promptMarket')
    expect(resolveTab('/prompts/new').key).toBe('promptMarket')
    expect(resolveTab('/prompts/55/edit').key).toBe('promptMarket')
    expect(resolveTab('/skill-market').key).toBe('skillMarket')
    expect(resolveTab('/skills').key).toBe('skillMarket')
    expect(resolveTab('/plugin/templates').key).toBe('plugin')
    expect(resolveTab('/admin/subsystems').key).toBe('adminIntegrations')
  })

  it('每个侧栏菜单的入口地址都解析为该菜单自己的标签与文案', () => {
    for (const item of [...mainNav, ...adminNav, subsystemsNavItem]) {
      const tab = resolveTab(item.path)
      expect(tab.key, item.path).toBe(item.key)
      expect(tab.labelKey, item.path).toBe(item.labelKey)
      expect(tab.kind, item.path).toBe('menu')
    }
  })

  it('资源页一个资源一个标签，其下所有分区共用', () => {
    const app = resolveTab('/team/12/app/01924F5E-0000-7000-8000-0000000000FF')
    expect(app.key).toBe('team:12:app:01924f5e-0000-7000-8000-0000000000ff')
    expect(app.kind).toBe('app')
    expect(resolveTab('/team/12/app/01924F5E-0000-7000-8000-0000000000FF/logs').key).toBe(app.key)

    const chat = resolveTab('/team/12/app/abc/chat')
    expect(chat.key).toBe('team:12:app:abc:chat')
    expect(chat.kind).toBe('chat')
    expect(resolveTab('/team/12/app/abc/chat/sess-1').key).toBe(chat.key)
    // 对话独立于应用工作台：同一应用的配置页与对话页是两个标签
    expect(chat.key).not.toBe(resolveTab('/team/12/app/abc').key)

    const wiki = resolveTab('/team/12/wiki/7')
    expect(wiki.key).toBe('team:12:wiki:7')
    expect(wiki.kind).toBe('wiki')
    expect(resolveTab('/team/12/wiki/7/document/9').key).toBe(wiki.key)

    const kg = resolveTab('/team/12/kg/3')
    expect(kg.key).toBe('team:12:kg:3')
    expect(kg.kind).toBe('kg')
    expect(resolveTab('/team/12/kg/3/schema').key).toBe(kg.key)
  })

  it('团队按分区各成一个标签，分区下的下级页面归入该分区', () => {
    const apps = resolveTab('/team/12')
    expect(apps).toMatchObject({ key: 'team:12:apps', kind: 'team', teamId: '12', labelKey: 'team.apps', groupKey: 'team:12', fixed: false })
    // 缺省分区、结尾斜杠与默认分区地址是同一个标签
    expect(resolveTab('/team/12/').key).toBe('team:12:apps')
    expect(resolveTab('/team/12/apps').key).toBe('team:12:apps')
    expect(resolveTab('/team/12/knowledge').key).toBe('team:12:knowledge')
    expect(resolveTab('/team/12/knowledge').labelKey).toBe('team.knowledge')
    expect(resolveTab('/team/12/members').key).toBe('team:12:members')
    expect(resolveTab('/team/12/members').labelKey).toBe('team.membersTitle')
    // 登记的每个分区地址都解析到自己的标签
    for (const section of teamSectionKeys) {
      expect(resolveTab(`/team/12/${section}`).key, section).toBe(`team:12:${section}`)
    }
    // 分区下的下级页面（编辑器、模板库）不单独成标签
    expect(resolveTab('/team/12/prompt/new').key).toBe('team:12:prompts')
    expect(resolveTab('/team/12/prompt/55/edit').key).toBe('team:12:prompts')
    expect(resolveTab('/team/12/agent/new').key).toBe('team:12:agents')
    expect(resolveTab('/team/12/plugin/templates').key).toBe('team:12:plugins')
    // 未登记的地址段回落到默认分区（与团队页的行为一致）
    expect(resolveTab('/team/12/whatever').key).toBe('team:12:apps')
  })

  it('团队范围的标签都归入该团队的分组；一级菜单与个人中心不分组', () => {
    for (const path of ['/team/12', '/team/12/knowledge', '/team/12/members', '/team/12/app/abc', '/team/12/app/abc/chat', '/team/12/wiki/7', '/team/12/kg/3']) {
      expect(resolveTab(path).groupKey, path).toBe('team:12')
      expect(resolveTab(path).teamId, path).toBe('12')
    }
    for (const path of ['/apps', '/prompt-market', '/settings', '/account/profile', '/some-standalone-page']) {
      expect(resolveTab(path).groupKey, path).toBe('')
      expect(resolveTab(path).teamId, path).toBe('')
    }
    expect(resolveTab('/team/34/app/abc').groupKey).toBe('team:34')
  })

  it('不同团队的同名资源是不同标签', () => {
    expect(resolveTab('/team/12/app/same').key).not.toBe(resolveTab('/team/34/app/same').key)
    expect(resolveTab('/team/12').key).not.toBe(resolveTab('/team/34').key)
  })

  it('画布/设计器类重页面不保活，其余资源页可保活', () => {
    expect(resolveTab('/team/12/app/abc/design').keepAlive).toBe(false)
    expect(resolveTab('/team/12/app/abc/config').keepAlive).toBe(true)
    expect(resolveTab('/team/12/kg/3/canvas').keepAlive).toBe(false)
    expect(resolveTab('/team/12/kg/3/schema').keepAlive).toBe(true)
    expect(resolveTab('/team/12').keepAlive).toBe(true)
    expect(resolveTab('/apps').keepAlive).toBe(true)
  })

  it('结尾斜杠与资源 id 大小写不影响身份', () => {
    expect(resolveTab('/apps/').key).toBe('apps')
    expect(resolveTab('/team/12/app/ABC').key).toBe(resolveTab('/team/12/app/abc').key)
  })

  it('个人中心单独成标签；未归入任何菜单的页面按地址各自成标签', () => {
    expect(resolveTab('/account/profile').key).toBe('account')
    expect(resolveTab('/account/twofa').key).toBe('account')
    expect(resolveTab('/account/profile').labelKey).toBe('account.title')
    expect(resolveTab('/some-standalone-page').key).toBe('path:/some-standalone-page')
    expect(resolveTab('/some-standalone-page').fixed).toBe(false)
  })
})

describe('resolveMenuKey：侧栏高亮归组', () => {
  it('精确映射优先，其次前缀归组', () => {
    expect(resolveMenuKey('/apps')).toBe('apps')
    expect(resolveMenuKey('/admin/teams')).toBe('adminTeams')
    expect(resolveMenuKey('/admin/loginsafety')).toBe('logEvents')
    expect(resolveMenuKey('/admin/notifications')).toBe('notificationCenter')
    expect(resolveMenuKey('/models')).toBe('models')
    expect(resolveMenuKey('/oauthconnect')).toBe('oauthconnect')
    expect(resolveMenuKey('/settings')).toBe('settings')
    expect(resolveMenuKey('/memory')).toBe('memory')
    expect(resolveMenuKey('/classify')).toBe('classify')
    expect(resolveMenuKey('/publications')).toBe('publications')
    expect(resolveMenuKey('/admin/integrations')).toBe('adminIntegrations')
    expect(resolveMenuKey('/prompts/new')).toBe('promptMarket')
    expect(resolveMenuKey('/skill-market')).toBe('skillMarket')
    expect(resolveMenuKey('/plugin/templates')).toBe('plugin')
  })

  it('未归入任何菜单的地址不高亮', () => {
    expect(resolveMenuKey('/account/profile')).toBe('')
    expect(resolveMenuKey('/some-standalone-page')).toBe('')
  })
})
