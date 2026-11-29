import { getApiClient } from '@/api/kiota'
import type { IntegrationNotificationChannel } from '@/api/client/models'

export async function getSubsystemNotificationChannels(id: string): Promise<IntegrationNotificationChannel[]> {
  const result = await getApiClient().api.subsystem.byId(id).notificationChannels.get()
  if (!result) throw new Error('Missing notification channel response')
  return result
}
export async function setSubsystemNotificationChannels(id: string, channelIds: string[]): Promise<void> {
  const result = await getApiClient().api.subsystem.byId(id).notificationChannels.put({ channelIds })
  if (result !== true) throw new Error('Notification grants were not saved')
}
