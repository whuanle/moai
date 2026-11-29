import { useEffect, useState } from 'react'
import { App, Checkbox, Empty, Modal, Spin } from 'antd'
import { useTranslation } from 'react-i18next'
import { getSubsystemNotificationChannels, setSubsystemNotificationChannels } from '@/api/subsystemNotifications'
import type { IntegrationNotificationChannel } from '@/api/client/models'

export function SubsystemNotificationGrants({ id, onClose }: { id: string | null; onClose: () => void }) {
  const { t } = useTranslation()
  const { message } = App.useApp()
  const [items, setItems] = useState<IntegrationNotificationChannel[]>([])
  const [selected, setSelected] = useState<string[]>([])
  const [loadedId, setLoadedId] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)
  useEffect(() => {
    if (!id) return
    let active = true
    setLoadedId(null)
    getSubsystemNotificationChannels(id).then(result => {
      if (!active) return
      setItems(result)
      setSelected(result.filter(x => x.authorized).map(x => String(x.id)))
      setLoadedId(id)
    }).catch(() => { /* Global API feedback handles failure; saving stays disabled. */ })
    return () => { active = false }
  }, [id])
  return <Modal open={!!id} title={t('adminAccessApps.notificationChannels')} maskClosable={false}
    onCancel={onClose} confirmLoading={saving} okButtonProps={{ disabled: loadedId !== id || !id }}
    onOk={async () => {
      if (!id || loadedId !== id) return
      setSaving(true)
      try {
        await setSubsystemNotificationChannels(id, selected)
        void message.success(t('common.saveSuccess'))
        onClose()
      } finally { setSaving(false) }
    }}>
    <p>{t('adminAccessApps.notificationGrantHint')}</p>
    {loadedId !== id ? <Spin /> : items.length === 0 ? <Empty /> : <Checkbox.Group value={selected}
      onChange={value => setSelected(value.map(String))}
      options={items.map(x => ({ value: String(x.id), label: x.name + (x.enabled ? '' : ' · ' + t('adminAccessApps.statusDisabled')) }))} />}
  </Modal>
}
