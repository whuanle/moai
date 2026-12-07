import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { act, fireEvent, render, screen } from '@testing-library/react'
import type { ReactElement } from 'react'
import '@/i18n'
import { useShellStore } from '@/store/shell'
import { DataTable } from '../'

interface Row {
  id: number
  name: string
}

describe('DataTable', () => {
  it('renders columns and rows', () => {
    render(
      <DataTable<Row>
        rowKey="id"
        columns={[{ title: '名称', dataIndex: 'name' }]}
        dataSource={[{ id: 1, name: 'MoAI' }]}
        pagination={false}
      />,
    )
    expect(screen.getByText('名称')).toBeInTheDocument()
    expect(screen.getByText('MoAI')).toBeInTheDocument()
  })
  it('renders refresh action when onRefresh provided', () => {
    const onRefresh = vi.fn()
    render(
      <DataTable
        dataSource={[]}
        columns={[{ title: 'c', dataIndex: 'x' }]}
        onRefresh={onRefresh}
        pagination={false}
      />,
    )
    expect(screen.getByText('刷新')).toBeInTheDocument()
    fireEvent.click(screen.getByText('刷新'))
    expect(onRefresh).toHaveBeenCalled()
  })
  it('does not render refresh action when onRefresh is absent', () => {
    render(<DataTable dataSource={[]} columns={[{ title: 'c', dataIndex: 'x' }]} pagination={false} />)
    expect(screen.queryByText('刷新')).not.toBeInTheDocument()
  })
  it('renders toolbar when provided', () => {
    render(
      <DataTable
        dataSource={[]}
        columns={[{ title: 'c', dataIndex: 'x' }]}
        toolbar={<button>自定义工具</button>}
        pagination={false}
      />,
    )
    expect(screen.getByText('自定义工具')).toBeInTheDocument()
  })
  it('renders as a container-colored card to separate from bare toolbar row', () => {
    // 测试环境无应用 ConfigProvider，断言取 antd 默认主题 token 值（colorBgContainer/colorBorderSecondary/borderRadiusLG）
    const { container } = render(
      <DataTable dataSource={[]} columns={[{ title: 'c', dataIndex: 'x' }]} pagination={false} />,
    )
    const card = container.firstElementChild as HTMLElement
    expect(card).toHaveStyle({ background: '#ffffff' })
    expect(card).toHaveStyle({ border: '1px solid #f0f0f0' })
    expect(card).toHaveStyle({ 'border-radius': '8px' })
    // 用 clip 而非 hidden：hidden 会让卡片成为滚动容器，吸顶表头的偏移被按卡片计算（表头下移盖住表体）
    expect(card).toHaveStyle({ overflow: 'clip' })
  })
})

describe('DataTable 吸顶表头让出工作标签栏', () => {
  const header = (container: HTMLElement) =>
    container.querySelector('.ant-table-container > .ant-table-sticky-holder') as HTMLElement | null
  const renderSticky = (ui: ReactElement) => render(ui)

  beforeEach(() => {
    useShellStore.getState().setTabBarHeight(43)
  })

  afterEach(() => {
    useShellStore.getState().setTabBarHeight(0)
  })

  it('随窗口滚动的表格：表头吸顶偏移 = 标签栏高度，并随之更新', () => {
    const { container } = renderSticky(
      <DataTable sticky dataSource={[]} columns={[{ title: 'c', dataIndex: 'x' }]} pagination={false} />,
    )
    expect(header(container)?.style.top).toBe('43px')
    act(() => {
      useShellStore.getState().setTabBarHeight(50)
    })
    expect(header(container)?.style.top).toBe('50px')
  })

  it('卡片不构成滚动容器（否则表头相对卡片吸顶，未滚动时就被推开盖住表体）', () => {
    const { container } = renderSticky(
      <DataTable sticky dataSource={[{ id: 1, x: 'row' }]} columns={[{ title: 'c', dataIndex: 'x' }]} pagination={false} />,
    )
    const card = container.firstElementChild as HTMLElement
    expect(getComputedStyle(card).overflow).not.toBe('hidden')
    // 随窗口滚动 → 偏移生效
    expect(header(container)?.style.top).toBe('43px')
  })

  it('处在页面内部滚动容器里的表格：不加标签栏偏移（表头相对该容器吸顶）', () => {
    const { container } = renderSticky(
      <div style={{ height: 300, overflowY: 'auto' }}>
        <DataTable sticky dataSource={[]} columns={[{ title: 'c', dataIndex: 'x' }]} pagination={false} />
      </div>,
    )
    expect(header(container)?.style.top).toBe('0px')
  })

  it('flat 模式不加偏移；页面显式传入 offsetHeader 时以页面为准', () => {
    const { container, unmount } = renderSticky(
      <DataTable sticky flat dataSource={[]} columns={[{ title: 'c', dataIndex: 'x' }]} pagination={false} />,
    )
    expect(header(container)?.style.top).toBe('0px')
    unmount()
    const explicit = renderSticky(
      <DataTable sticky={{ offsetHeader: 10 }} dataSource={[]} columns={[{ title: 'c', dataIndex: 'x' }]} pagination={false} />,
    )
    expect(header(explicit.container)?.style.top).toBe('10px')
  })

  it('未开启 sticky 时原样透传', () => {
    const { container } = renderSticky(
      <DataTable dataSource={[]} columns={[{ title: 'c', dataIndex: 'x' }]} pagination={false} />,
    )
    expect(header(container)).toBeNull()
  })
})
