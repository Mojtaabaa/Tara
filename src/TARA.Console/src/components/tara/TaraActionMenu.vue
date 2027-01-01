<script setup lang="ts">
import type { TaraActionMenuItem } from '@/design-system/actions'

defineOptions({ inheritAttrs: false })

const props = withDefaults(defineProps<{
  items: TaraActionMenuItem[]
  ariaLabel?: string
  icon?: string
  disabled?: boolean
  loading?: boolean
  size?: 'x-small' | 'small' | 'default'
}>(), {
  ariaLabel: undefined,
  icon: 'ri-more-2-line',
  disabled: false,
  loading: false,
  size: 'small',
})

const { t } = useI18n()
const label = computed(() => props.ariaLabel ?? t('actions.more'))

async function select(item: TaraActionMenuItem) {
  if (item.disabled || item.loading)
    return
  await item.onClick?.()
}
</script>

<template>
  <VMenu
    location="bottom end"
    :close-on-content-click="true"
  >
    <template #activator="{ props: menuProps }">
      <VBtn
        v-bind="{ ...menuProps, ...$attrs }"
        :icon="props.icon"
        :size="props.size"
        :disabled="props.disabled"
        :loading="props.loading"
        variant="text"
        :aria-label="label"
        :title="label"
      />
    </template>
    <VList
      density="compact"
      :aria-label="label"
    >
      <template
        v-for="(item, index) in props.items"
        :key="item.key ?? `${item.title}-${index}`"
      >
        <VDivider v-if="item.divider && index > 0" />
        <VListItem
          v-if="item.to"
          :to="item.to"
          :disabled="item.disabled"
          :base-color="item.danger ? 'error' : item.color"
          :prepend-icon="item.icon"
          :title="item.title"
          :data-testid="item.testId"
        />
        <VListItem
          v-else
          :disabled="item.disabled"
          :base-color="item.danger ? 'error' : item.color"
          :prepend-icon="item.icon"
          :title="item.title"
          :data-testid="item.testId"
          @click="select(item)"
        />
      </template>
    </VList>
  </VMenu>
</template>
