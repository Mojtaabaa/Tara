<script setup lang="ts">
const props = withDefaults(defineProps<{
  title?: string
  message: string
  retryLabel?: string
  showRetry?: boolean
  compact?: boolean
}>(), {
  title: undefined,
  retryLabel: undefined,
  showRetry: true,
  compact: false,
})

const emit = defineEmits<{ retry: [] }>()
const { t } = useI18n()
const resolvedTitle = computed(() => props.title ?? t('notification.errorTitle'))
</script>

<template>
  <VAlert
    type="error"
    variant="tonal"
    :density="props.compact ? 'compact' : 'comfortable'"
    role="alert"
    aria-live="assertive"
  >
    <div class="d-flex flex-wrap align-center justify-space-between gap-2">
      <div>
        <strong class="d-block">{{ resolvedTitle }}</strong>
        <span>{{ props.message }}</span>
      </div>
      <VBtn
        v-if="props.showRetry"
        variant="outlined"
        color="error"
        size="small"
        prepend-icon="ri-refresh-line"
        @click="emit('retry')"
      >
        {{ props.retryLabel ?? t('common.retry') }}
      </VBtn>
    </div>
  </VAlert>
</template>
