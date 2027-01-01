<script setup lang="ts">
import type { NavGroup, NavLink, NavSectionTitle, VerticalNavItems } from '@layouts/types'
import type { RouteLocationRaw } from 'vue-router'
import { useTaraNavItems } from '@/composables/useTaraNavItems'

interface PaletteItem {
  id: string
  title: string
  group: string
  icon: string
  to: RouteLocationRaw
}

const { t, te } = useI18n()
const router = useRouter()
const { verticalNavItems } = useTaraNavItems()

const open = ref(false)
const query = ref('')
const activeIndex = ref(0)
const searchInput = ref<{ focus: () => void } | null>(null)

function translateLabel(key: string): string {
  return te(key) ? t(key) : key
}

function flattenItems(items: VerticalNavItems, group = ''): PaletteItem[] {
  const result: PaletteItem[] = []
  for (const item of items) {
    if ('heading' in item)
      continue
    if ('children' in item) {
      const groupItem = item as NavGroup
      const groupLabel = translateLabel(groupItem.title)
      result.push(...flattenItems(groupItem.children as VerticalNavItems, groupLabel))
      continue
    }
    const link = item as NavLink
    if (!link.to)
      continue
    const icon = typeof link.icon === 'object' && link.icon !== null && 'icon' in link.icon
      ? String((link.icon as { icon?: unknown }).icon ?? 'ri-arrow-right-s-line')
      : 'ri-arrow-right-s-line'
    result.push({
      id: `${group}-${link.title}-${String(link.to)}`,
      title: translateLabel(link.title),
      group: group || translateLabel('Home'),
      icon,
      to: link.to,
    })
  }
  return result
}

const allItems = computed(() => {
  const seen = new Set<string>()
  return flattenItems(verticalNavItems.value).filter(item => {
    const key = `${item.title}-${JSON.stringify(item.to)}`
    if (seen.has(key))
      return false
    seen.add(key)
    return true
  })
})

const filteredItems = computed(() => {
  const needle = query.value.trim().toLowerCase()
  if (!needle)
    return allItems.value
  return allItems.value.filter(item =>
    item.title.toLowerCase().includes(needle)
    || item.group.toLowerCase().includes(needle),
  )
})

watch(filteredItems, () => {
  activeIndex.value = 0
})

function openPalette() {
  query.value = ''
  activeIndex.value = 0
  open.value = true
}

function closePalette() {
  open.value = false
  query.value = ''
}

function selectItem(item: PaletteItem) {
  closePalette()
  void router.push(item.to as Parameters<typeof router.push>[0])
}

function moveActive(step: number) {
  const count = filteredItems.value.length
  if (!count)
    return
  activeIndex.value = (activeIndex.value + step + count) % count
}

function onSearchKeydown(event: KeyboardEvent) {
  if (event.key === 'ArrowDown') {
    event.preventDefault()
    moveActive(1)
  }
  else if (event.key === 'ArrowUp') {
    event.preventDefault()
    moveActive(-1)
  }
  else if (event.key === 'Enter') {
    event.preventDefault()
    const item = filteredItems.value[activeIndex.value]
    if (item)
      selectItem(item)
  }
}

function onGlobalKeydown(event: KeyboardEvent) {
  if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
    event.preventDefault()
    if (open.value)
      closePalette()
    else
      openPalette()
  }
}

watch(open, async value => {
  if (value) {
    await nextTick()
    searchInput.value?.focus()
  }
})

onMounted(() => window.addEventListener('keydown', onGlobalKeydown))
onBeforeUnmount(() => window.removeEventListener('keydown', onGlobalKeydown))
</script>

<template>
  <IconBtn
    :aria-label="t('commandPalette.open')"
    :title="`${t('commandPalette.open')} (Ctrl+K)`"
    aria-keyshortcuts="Control+K Meta+K"
    @click="openPalette"
  >
    <VIcon icon="ri-search-line" />
  </IconBtn>

  <VDialog
    v-model="open"
    max-width="640"
    :aria-label="t('commandPalette.title')"
    class="tara-command-dialog"
  >
    <VCard>
      <VCardTitle class="text-subtitle-1 d-flex align-center gap-2 pb-2">
        <VIcon icon="ri-command-line" aria-hidden="true" />
        {{ t('commandPalette.title') }}
      </VCardTitle>
      <VCardText class="pt-0">
        <VTextField
          ref="searchInput"
          v-model="query"
          :placeholder="t('commandPalette.placeholder')"
          :aria-label="t('commandPalette.placeholder')"
          prepend-inner-icon="ri-search-line"
          density="comfortable"
          hide-details
          clearable
          autofocus
          data-testid="command-palette-input"
          @keydown="onSearchKeydown"
        />
      </VCardText>
      <VDivider />
      <VList
        v-if="filteredItems.length"
        class="tara-command-list py-1"
        density="compact"
        role="listbox"
        :aria-label="t('commandPalette.title')"
      >
        <VListItem
          v-for="(item, index) in filteredItems"
          :key="item.id"
          :active="index === activeIndex"
          color="primary"
          rounded="lg"
          role="option"
          :aria-selected="index === activeIndex"
          @mousemove="activeIndex = index"
          @click="selectItem(item)"
        >
          <template #prepend>
            <VIcon :icon="item.icon" size="20" aria-hidden="true" />
          </template>
          <VListItemTitle>{{ item.title }}</VListItemTitle>
          <VListItemSubtitle>{{ item.group }}</VListItemSubtitle>
        </VListItem>
      </VList>
      <VCardText v-else class="text-center text-medium-emphasis py-8">
        <VIcon icon="ri-search-eye-line" size="32" class="mb-2" aria-hidden="true" />
        <div>{{ t('commandPalette.noResults') }}</div>
      </VCardText>
      <VDivider />
      <VCardText class="d-flex flex-wrap align-center gap-3 py-2 text-caption text-medium-emphasis">
        <span><kbd class="tara-kbd">↑</kbd><kbd class="tara-kbd">↓</kbd> {{ t('commandPalette.navigate') }}</span>
        <span><kbd class="tara-kbd">Enter</kbd> {{ t('commandPalette.select') }}</span>
        <span><kbd class="tara-kbd">Esc</kbd> {{ t('commandPalette.close') }}</span>
      </VCardText>
    </VCard>
  </VDialog>
</template>

<style scoped>
.tara-command-list {
  max-block-size: min(50vh, 420px);
  overflow-y: auto;
}

.tara-kbd {
  display: inline-block;
  margin-inline-end: 0.25rem;
  padding: 0 0.35rem;
  border: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
  border-radius: 0.25rem;
  background: rgb(var(--v-theme-surface));
  font-size: 0.72rem;
  line-height: 1.4;
}
</style>
