<script setup lang="ts">
defineOptions({ inheritAttrs: false })

const props = withDefaults(defineProps<{
  icon: string
  ariaLabel?: string
  'aria-label'?: string
  tooltip?: string
  size?: 'x-small' | 'small' | 'default' | 'large'
  color?: string
  variant?: 'text' | 'tonal' | 'outlined' | 'flat' | 'elevated' | 'plain'
  disabled?: boolean
  loading?: boolean
}>(), {
  ariaLabel: undefined,
  'aria-label': undefined,
  tooltip: undefined,
  size: 'small',
  color: undefined,
  variant: 'text',
  disabled: false,
  loading: false,
})

const emit = defineEmits<{ click: [event: MouseEvent] }>()
const resolvedLabel = computed(() => props.ariaLabel ?? props['aria-label'] ?? props.tooltip ?? '')
const tip = computed(() => props.tooltip ?? resolvedLabel.value)
</script>

<template>
  <VTooltip
    :text="tip"
    location="top"
  >
    <template #activator="{ props: tipProps }">
      <VBtn
        v-bind="{ ...tipProps, ...$attrs }"
        :icon="props.icon"
        :size="props.size"
        :color="props.color"
        :variant="props.variant"
        :disabled="props.disabled"
        :loading="props.loading"
        :aria-label="resolvedLabel"
        :title="tip"
        @click="emit('click', $event)"
      />
    </template>
  </VTooltip>
</template>
