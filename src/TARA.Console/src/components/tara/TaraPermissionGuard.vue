<script setup lang="ts">
const props = withDefaults(defineProps<{
  allowed: boolean
  loading?: boolean
  message?: string
  testId?: string
}>(), {
  loading: false,
  message: undefined,
  testId: undefined,
})

const { t } = useI18n()
</script>

<template>
  <TaraLoadingState
    v-if="props.loading"
    variant="inline"
  />
  <slot v-else-if="props.allowed" />
  <slot
    v-else
    name="forbidden"
  >
    <VAlert
      type="warning"
      variant="tonal"
      role="alert"
      :data-testid="props.testId"
    >
      {{ props.message ?? t('common.forbidden') }}
    </VAlert>
  </slot>
</template>
