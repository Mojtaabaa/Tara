<script setup lang="ts">
const props = withDefaults(defineProps<{
  icon?: string
  title?: string
  description?: string
  variant?: 'empty' | 'no-results' | 'filtered' | 'forbidden' | 'unavailable'
}>(), {
  icon: undefined,
  variant: 'empty',
})

const { t } = useI18n()

const variantIcon = computed(() => {
  switch (props.variant) {
    case 'no-results':
    case 'filtered':
      return 'ri-search-line'
    case 'forbidden':
      return 'ri-lock-line'
    case 'unavailable':
      return 'ri-cloud-off-line'
    default:
      return 'ri-inbox-line'
  }
})

const resolvedIcon = computed(() => props.icon ?? variantIcon.value)
const resolvedTitle = computed(() => props.title ?? (props.variant === 'no-results' || props.variant === 'filtered' ? t('common.noResults') : undefined))
</script>

<template>
  <div
    class="tara-empty-state text-center pa-8"
    role="status"
    :data-variant="props.variant"
  >
    <VIcon
      :icon="resolvedIcon"
      size="48"
      class="text-disabled mb-3"
      aria-hidden="true"
    />
    <p
      v-if="resolvedTitle"
      class="text-subtitle-1 font-weight-medium mb-2"
    >
      {{ resolvedTitle }}
    </p>
    <p
      v-if="props.description"
      class="text-body-2 text-medium-emphasis mb-4 mx-auto"
      style="max-width: 28rem;"
    >
      {{ props.description }}
    </p>
    <div
      v-if="$slots.action"
      class="d-flex justify-center flex-wrap gap-2"
    >
      <slot name="action" />
    </div>
  </div>
</template>
