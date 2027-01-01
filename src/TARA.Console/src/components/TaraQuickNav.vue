<script setup lang="ts">
const route = useRoute()

const defaultLinks = [
  { name: 'clusters', icon: 'ri-server-line', label: 'clusters.title' },
  { name: 'routes', icon: 'ri-route-line', label: 'routes.title' },
  { name: 'nodes', icon: 'ri-radar-line', label: 'nodes.title' },
  { name: 'configuration', icon: 'ri-git-commit-line', label: 'config.title' },
  { name: 'gateway', icon: 'ri-shield-keyhole-line', label: 'gateway.title' },
]

const operationsLinks = [
  { name: 'analytics', icon: 'ri-bar-chart-line', label: 'analytics.title' },
  { name: 'activities', icon: 'ri-history-line', label: 'activities.title' },
  { name: 'errors', icon: 'ri-error-warning-line', label: 'errors.title' },
]

const releaseLinks = [
  { name: 'releases', icon: 'ri-percent-line', label: 'releases.title' },
  { name: 'maintenance', icon: 'ri-tools-line', label: 'maintenance.title' },
  { name: 'intelligence', icon: 'ri-brain-line', label: 'intelligence.title' },
]

const { t } = useI18n()

const links = computed(() => {
  const name = route.name?.toString() ?? ''
  const routing = new Set(['clusters', 'routes', 'configuration', 'nodes', 'gateway'])
  const operations = new Set(['analytics', 'activities', 'errors', 'health', 'errors-index'])
  const release = new Set(['releases', 'intelligence', 'maintenance'])

  if (operations.has(name))
    return operationsLinks
  if (release.has(name))
    return releaseLinks
  if (routing.has(name))
    return defaultLinks
  if (name === 'root')
    return [
      { name: 'nodes', icon: 'ri-radar-line', label: 'nodes.title' },
      { name: 'analytics', icon: 'ri-bar-chart-line', label: 'analytics.title' },
      { name: 'clusters', icon: 'ri-server-line', label: 'clusters.title' },
    ]

  return defaultLinks
})

function linkLabel(key: string) {
  return key.includes('.') ? t(key) : t(key)
}
</script>

<template>
  <div class="tara-quick-nav d-flex flex-wrap gap-2 py-2">
    <VBtn
      v-for="link in links"
      :key="link.name"
      :to="{ name: link.name }"
      size="small"
      :variant="route.name === link.name ? 'flat' : 'tonal'"
      :color="route.name === link.name ? 'primary' : undefined"
      :prepend-icon="link.icon"
      :aria-current="route.name === link.name ? 'page' : undefined"
    >
      {{ linkLabel(link.label) }}
    </VBtn>
  </div>
</template>