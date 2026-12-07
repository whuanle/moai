import { useLayoutEffect, useRef, useState } from 'react'
import { Button, ConfigProvider, Table, theme } from 'antd'
import type { TableColumnsType, TableProps } from 'antd'
import type { CSSProperties, ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { spacing } from '@/design-system/theme'
import { useShellStore } from '@/store/shell'

export interface DataTableProps<RecordType extends object>
  extends Omit<TableProps<RecordType>, 'pagination' | 'columns' | 'dataSource'> {
  columns: TableColumnsType<RecordType>
  dataSource: TableProps<RecordType>['dataSource']
  pagination?: TableProps<RecordType>['pagination']
  toolbar?: ReactNode
  onRefresh?: () => void
  refreshLoading?: boolean
  rowKey?: TableProps<RecordType>['rowKey']
  /** 无卡片容器：工具栏与表格平铺在父级底色上，供抽屉/弹窗等小容器内使用. */
  flat?: boolean
}

/**
 * 表格的最近滚动容器是否为窗口：向上找第一个滚动容器（overflow 为 auto / scroll / hidden），找不到即随窗口滚动。
 * overflow: clip 只裁切内容、不构成滚动容器，不计入。
 */
function scrollsInWindow(node: HTMLElement): boolean {
  for (let current = node.parentElement; current; current = current.parentElement) {
    const { overflowY } = getComputedStyle(current)
    if (overflowY === 'auto' || overflowY === 'scroll' || overflowY === 'hidden') return false
  }
  return true
}

export function DataTable<RecordType extends object>({
  toolbar,
  onRefresh,
  refreshLoading,
  pagination,
  rowKey = 'id' as TableProps<RecordType>['rowKey'],
  flat = false,
  sticky,
  ...rest
}: DataTableProps<RecordType>) {
  const { t } = useTranslation()
  const { token } = theme.useToken()
  const showTotal = (total: number) => t('ds.table.total', { total })
  const resolvedPagination =
    pagination === false
      ? false
      : ({ showSizeChanger: true, showTotal, ...pagination } as TableProps<RecordType>['pagination'])

  // 吸顶表头让出顶部工作标签栏（标签栏吸顶在内容区上方）。
  // 表头相对「最近的滚动容器」吸顶：偏移只对随窗口滚动的表格成立；表格若处在页面内部的滚动容器里
  // （面板 overflow auto 等），再按标签栏高度偏移，容器未滚动时表头就会被往下推、盖住表体。
  // flat 供抽屉/弹窗等非页面滚动容器内使用，不加偏移；页面显式传入 offsetHeader 时以页面为准。
  const stickyOn = Boolean(sticky) && !flat
  const cardRef = useRef<HTMLDivElement>(null)
  const [inWindowScroll, setInWindowScroll] = useState(true)
  useLayoutEffect(() => {
    if (stickyOn && cardRef.current) setInWindowScroll(scrollsInWindow(cardRef.current))
  }, [stickyOn])
  const tabBarHeight = useShellStore((state) => state.tabBarHeight)
  const offsetHeader = inWindowScroll ? tabBarHeight : 0
  const resolvedSticky = !stickyOn ? sticky : typeof sticky === 'object' ? { offsetHeader, ...sticky } : { offsetHeader }

  // 容器底色卡片（与 Card 同语言）：灰表头/白表体/分页整体承载在卡片内，
  // 与上方裸工具行（页面底色）拉开层级；overflow clip 让表头随卡片圆角裁切——
  // 用 clip 而不是 hidden：hidden 会让卡片成为滚动容器，表头的吸顶参照系变成卡片自身，偏移被按卡片计算。
  // 纵向额外占位 = tableCardChromeHeight（上下边框），sticky 表格滚动高度计算需计入。
  // flat 模式去掉卡片容器，工具栏与表格直接平铺（抽屉/弹窗等父级已有边界的小容器用）。
  const containerStyle: CSSProperties | undefined = flat
    ? undefined
    : {
        background: token.colorBgContainer,
        border: `1px solid ${token.colorBorderSecondary}`,
        borderRadius: token.borderRadiusLG,
        boxShadow: token.boxShadowTertiary,
        overflow: 'clip',
      }

  return (
    <div ref={cardRef} style={containerStyle}>
      {(toolbar || onRefresh) && (
        <div
          style={{
            display: 'flex',
            alignItems: 'center',
            gap: spacing.md,
            flexWrap: 'wrap',
            margin: flat ? `0 0 ${spacing.md}px` : spacing.md,
          }}
        >
          {toolbar}
          {onRefresh && (
            <ConfigProvider button={{ autoInsertSpace: false }}>
              <Button onClick={onRefresh} loading={refreshLoading}>
                {t('ds.table.refresh')}
              </Button>
            </ConfigProvider>
          )}
        </div>
      )}
      <Table<RecordType> rowKey={rowKey} pagination={resolvedPagination} sticky={resolvedSticky} {...rest} />
    </div>
  )
}
