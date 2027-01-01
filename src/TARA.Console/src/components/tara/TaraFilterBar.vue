<script setup lang="ts">
const props = withDefaults(defineProps<{
  activeFilters?: string[]
  showReset?: boolean
}>(), {
  activeFilters: () => [],
  showReset: true,
})

const emit = defineEmits<{ clear: [] }>()
const { t } = useI18n()
</script>

<template>
  <div class="tara-filter-bar d-flex flex-wrap align-center gap-2 mb-3">
    <slot />
    <VSpacer />
    <VChip
      v-for="filter in props.activeFilters"
      :key="filter"
      size="small"
      variant="tonal"
      color="primary"
    >
      {{ filter }}
    </VChip>
    <TaraActionButton
      v-if="props.showReset && (props.activeFilters.length > 0 || $slots.reset)"
      action="reset"
      size="small"
      variant="text"
      @click="emit('clear')"
    >
      <slot name="reset">{{ t('actions.reset') }}</slot>
    </TaraActionButton>
  </div>
</template>
