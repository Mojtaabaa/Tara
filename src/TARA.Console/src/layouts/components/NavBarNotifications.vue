<script lang="ts" setup>
import type { Notification } from '@layouts/types'
import { useTaraInboxStore } from '@/stores/inbox'

const router = useRouter()
const inbox = useTaraInboxStore()

onMounted(() => inbox.hydrate())

const notificationList = computed<Notification[]>(() => inbox.notifications)

function removeNotification(notificationId: number) {
  inbox.remove(notificationId)
}

function markRead(notificationId: number[]) {
  inbox.markRead(notificationId)
}

function markUnRead(notificationId: number[]) {
  inbox.markUnread(notificationId)
}

function handleNotificationClick(notification: Notification) {
  const full = inbox.notifications.find(n => n.id === notification.id)
  if (!notification.isSeen)
    inbox.markRead([notification.id])

  if (full?.href) {
    window.open(full.href, '_blank', 'noopener,noreferrer')
    return
  }
  if (full?.routeName)
    router.push({ name: full.routeName as 'root' })
}
</script>

<template>
  <Notifications
    :notifications="notificationList"
    @remove="removeNotification"
    @read="markRead"
    @unread="markUnRead"
    @click:notification="handleNotificationClick"
  />
</template>