<script setup lang="ts">
const props = withDefaults(defineProps<{
  variant?: 'spinner' | 'skeleton' | 'inline'
  label?: string
  rows?: number
  height?: string | number
  skeletonType?: string
}>(), {
  variant: 'spinner',
  label: undefined,
  rows: 3,
  height: undefined,
  skeletonType: 'list-item-two-line, list-item-two-line, list-item-two-line',
})

const { t } = useI18n()
const resolvedLabel = computed(() => props.label ?? t('common.loading'))
</script>

<template>
  <div
    v-if="props.variant === 'skeleton'"
    class="tara-loading-state"
    role="status"
    :aria-label="resolvedLabel"
    :aria-busy="true"
  >
    <VSkeletonLoader
      type="card-avatar, article, article"
      :style="props.height ? { minHeight: typeof props.height === 'number' ? `${props.height}px` : props.height } : undefined"
    />
  </div>
  <div
    v-else-if="props.variant === 'inline'"
    class="tara-loading-state d-inline-flex align-center gap-2 text-body-2 text-medium-emphasis"
    role="status"
    :aria-busy="true"
  >
    <VProgressCircular
      indeterminate
      size="16"
      width="2"
      aria-hidden="true"
    />
    <span>{{ resolvedLabel }}</span>
  </div>
  <div
    v-else
    class="tara-loading-state text-center py-8"
    role="status"
    :aria-label="resolvedLabel"
    :aria-busy="true"
  >
    <VProgressCircular
      indeterminate
      color="primary"
      :aria-label="resolvedLabel"
    />
  </div>
</template>
