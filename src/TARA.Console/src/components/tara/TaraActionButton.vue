<script setup lang="ts">
import { actionMap, type TaraAction, type TaraButtonVariant } from '@/design-system/actions'

defineOptions({ inheritAttrs: false })

const props = withDefaults(defineProps<{
  action?: TaraAction
  variant?: TaraButtonVariant
  color?: string
  icon?: string
  label?: string
  noIcon?: boolean
  hideLabel?: boolean
  tooltip?: string
  size?: 'x-small' | 'small' | 'default' | 'large'
  loading?: boolean
  disabled?: boolean
  block?: boolean
}>(), {
  action: undefined,
  variant: undefined,
  color: undefined,
  icon: undefined,
  label: undefined,
  noIcon: false,
  hideLabel: false,
  tooltip: undefined,
  size: 'default',
  loading: false,
  disabled: false,
  block: false,
})

const { t } = useI18n()
const spec = computed(() => props.action ? actionMap[props.action] : undefined)
const resolvedVariant = computed<TaraButtonVariant>(() => props.variant ?? spec.value?.variant ?? 'tonal')
const resolvedColor = computed(() => props.color ?? spec.value?.color ?? 'primary')
const resolvedIcon = computed(() => props.noIcon ? undefined : (props.icon ?? spec.value?.icon))
const resolvedLabel = computed(() => props.label ?? (spec.value ? t(spec.value.labelKey) : ''))
const accessibleLabel = computed(() => props.tooltip ?? resolvedLabel.value)
</script>

<template>
  <VTooltip
    v-if="hideLabel"
    :text="accessibleLabel"
    location="top"
  >
    <template #activator="{ props: tipProps }">
      <VBtn
        v-bind="{ ...tipProps, ...$attrs }"
        class="tara-action-button"
        :variant="resolvedVariant"
        :color="resolvedColor"
        :size="props.size"
        :icon="resolvedIcon"
        :loading="props.loading"
        :disabled="props.disabled"
        :block="props.block"
        :aria-label="accessibleLabel"
      />
    </template>
  </VTooltip>
  <VBtn
    v-else
    v-bind="$attrs"
    class="tara-action-button"
    :variant="resolvedVariant"
    :color="resolvedColor"
    :size="props.size"
    :prepend-icon="resolvedIcon"
    :loading="props.loading"
    :disabled="props.disabled"
    :block="props.block"
  >
    <slot>{{ resolvedLabel }}</slot>
  </VBtn>
</template>
