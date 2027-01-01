<script setup lang="ts">
import { useTaraNotify } from '@/composables/useTaraNotify'

const { notifications, dismiss } = useTaraNotify()
const { t } = useI18n()

function alertType(type: string): 'success' | 'error' | 'warning' | 'info' {
  if (type === 'progress')
    return 'info'
  return type as 'success' | 'error' | 'warning' | 'info'
}

function titleFor(item: { type: string; title?: string }) {
  if (item.title)
    return item.title
  return t(`notification.${item.type}Title`)
}

async function runAction(item: { action?: { label: string; onClick: () => void | Promise<void> }; id: number }) {
  if (!item.action)
    return
  await item.action.onClick()
  dismiss(item.id)
}
</script>

<template>
  <div
    class="tara-notify-host"
    aria-live="polite"
    aria-atomic="false"
  >
    <VAlert
      v-for="item in notifications"
      :key="item.id"
      :type="alertType(item.type)"
      variant="elevated"
      density="comfortable"
      border="start"
      :closable="item.dismissible"
      :close-label="t('notification.close')"
      :role="item.type === 'error' ? 'alert' : 'status'"
      :aria-live="item.type === 'error' ? 'assertive' : 'polite'"
      @click:close="dismiss(item.id)"
    >
      <div class="d-flex flex-wrap align-center justify-space-between gap-2">
        <span>
          <strong class="d-block text-body-2">{{ titleFor(item) }}</strong>
          <span>{{ item.message }}</span>
        </span>
        <VBtn
          v-if="item.action"
          size="small"
          variant="tonal"
          @click="runAction(item)"
        >
          {{ item.action.label }}
        </VBtn>
      </div>
    </VAlert>
  </div>
</template>
