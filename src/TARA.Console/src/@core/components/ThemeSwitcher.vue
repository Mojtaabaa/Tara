<script setup lang="ts">
import { useConfigStore } from '@core/stores/config'
import type { ThemeSwitcherTheme } from '@layouts/types'

const props = defineProps<{
  themes: ThemeSwitcherTheme[]
}>()

const { t } = useI18n()
const configStore = useConfigStore()

const selectedItem = ref([configStore.theme])

// Update icon if theme is changed from other sources
watch(
  () => configStore.theme,
  () => {
    selectedItem.value = [configStore.theme]
  },
  { deep: true },
)

function themeLabel(name: string) {
  return t(`theme.${name}`)
}
</script>

<template>
  <IconBtn :aria-label="t('theme.switch')" :title="t('theme.switch')">
    <VIcon :icon="props.themes.find(t => t.name === configStore.theme)?.icon" />

    <VTooltip
      activator="parent"
      open-delay="600"
      scroll-strategy="close"
    >
      <span>{{ t('theme.switch') }}: {{ themeLabel(configStore.theme) }}</span>
    </VTooltip>
    <VMenu
      activator="parent"
      offset="15px"
      width="190"
    >
      <VList
        v-model:selected="selectedItem"
        mandatory
        :aria-label="t('theme.switch')"
      >
        <VListItem
          v-for="{ name, icon } in props.themes"
          :key="name"
          :value="name"
          :prepend-icon="icon"
          :append-icon="configStore.theme === name ? 'ri-check-line' : undefined"
          color="primary"
          class="px-4"
          role="menuitemradio"
          :aria-checked="configStore.theme === name"
          @click="() => { configStore.theme = name }"
        >
          <VListItemTitle>{{ themeLabel(name) }}</VListItemTitle>
        </VListItem>
      </VList>
    </VMenu>
  </IconBtn>
</template>
