<script setup lang="ts">
import { USER_GUIDE_VIEWER_URL } from '@/constants/userGuide'

const { t } = useI18n()
const open = ref(true)

const items = computed(() => [
  { icon: 'ri-home-smile-2-line', text: t('viewerChecklist.itemHome'), to: { name: 'root' } },
  { icon: 'ri-radar-line', text: t('viewerChecklist.itemNodes'), to: { name: 'nodes' } },
  { icon: 'ri-bar-chart-line', text: t('viewerChecklist.itemAnalytics'), to: { name: 'analytics' } },
  { icon: 'ri-history-line', text: t('viewerChecklist.itemActivities'), to: { name: 'activities' } },
  { icon: 'ri-error-warning-line', text: t('viewerChecklist.itemErrors'), to: { name: 'errors' } },
])
</script>

<template>
  <VCard class="mb-4">
    <VCardTitle
      class="d-flex align-center justify-space-between cursor-pointer"
      role="button"
      tabindex="0"
      :aria-expanded="open"
      @click="open = !open"
      @keydown.enter.prevent="open = !open"
      @keydown.space.prevent="open = !open"
    >
      <span>{{ t('viewerChecklist.title') }}</span>
      <VIcon
        :icon="open ? 'ri-arrow-up-s-line' : 'ri-arrow-down-s-line'"
        aria-hidden="true"
      />
    </VCardTitle>
    <VExpandTransition>
      <VCardText v-show="open">
        <p class="text-body-2 text-medium-emphasis mb-3">
          {{ t('viewerChecklist.subtitle') }}
        </p>
        <VList density="compact">
          <VListItem
            v-for="(item, i) in items"
            :key="i"
            :prepend-icon="item.icon"
            :title="item.text"
            :to="item.to"
          />
        </VList>
        <VBtn
          size="small"
          variant="tonal"
          class="mt-2"
          :href="USER_GUIDE_VIEWER_URL"
          target="_blank"
          rel="noopener"
        >
          {{ t('dashboard.viewerGuide') }}
        </VBtn>
      </VCardText>
    </VExpandTransition>
  </VCard>
</template>