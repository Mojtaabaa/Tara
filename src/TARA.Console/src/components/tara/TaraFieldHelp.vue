<script setup lang="ts">
/**
 * Field-level help: question icon + VTooltip (hover, focus, tap on touch).
 * i18n: pass full key e.g. `clusters.fieldHints.destId`.
 * Pair with VTextField #label via TaraFieldLabel or append-inner on dense rows.
 */
const props = defineProps<{
  hintKey: string
  /** Tooltip placement; default top. */
  location?: 'top' | 'bottom' | 'start' | 'end'
}>()

const { t } = useI18n()
const text = computed(() => t(props.hintKey))
</script>

<template>
  <VTooltip
    :text="text"
    :location="location ?? 'top'"
    max-width="360"
    open-on-click
    open-on-focus
  >
    <template #activator="{ props: tipProps }">
      <VIcon
        v-bind="tipProps"
        icon="ri-question-line"
        size="16"
        class="text-medium-emphasis"
        style="cursor: help; vertical-align: middle;"
        role="button"
        tabindex="0"
        :aria-label="t('fieldHelp.tooltipAria')"
      />
    </template>
  </VTooltip>
</template>