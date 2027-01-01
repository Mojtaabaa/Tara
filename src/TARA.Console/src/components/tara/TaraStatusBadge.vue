<script setup lang="ts">
import { resolveStatus } from '@/design-system/status'

const props = withDefaults(defineProps<{
  status?: string | null
  label?: string
  size?: 'x-small' | 'small' | 'default' | 'large'
  showIcon?: boolean
}>(), {
  status: undefined,
  label: undefined,
  size: 'small',
  showIcon: true,
})

const { t } = useI18n()
const spec = computed(() => resolveStatus(props.status))
const text = computed(() => props.label ?? t(spec.value.labelKey))
</script>

<template>
  <VChip
    variant="tonal"
    :color="spec.color"
    :prepend-icon="props.showIcon ? spec.icon : undefined"
    :size="props.size"
  >
    {{ text }}
  </VChip>
</template>
