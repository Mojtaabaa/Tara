<script setup lang="ts">
import TaraQuickNav from '@/components/TaraQuickNav.vue'
import { useTaraBreadcrumbs } from '@/composables/useTaraBreadcrumbs'
import { useTaraEnvironmentStore } from '@/stores/tara-environment'

const route = useRoute()
const envStore = useTaraEnvironmentStore()

onMounted(() => envStore.ensureLoaded())
const { items, currentPageTitle, currentPageIcon, environmentLabel } = useTaraBreadcrumbs(route)

const showQuickNav = computed(() => {
  const name = route.name?.toString() ?? ''
  return name && name !== 'login' && name !== 'login-oidc-callback'
})
</script>

<template>
  <div
    v-if="showQuickNav"
    class="tara-page-header mb-4"
  >
    <div class="d-flex flex-wrap align-center justify-space-between gap-2 mb-1">
      <div class="d-flex flex-wrap align-center gap-2 min-w-0">
        <VBreadcrumbs
          v-if="items.length"
          :items="items"
          class="px-0 tara-breadcrumbs"
        >
          <template #divider>
            <VIcon
              icon="ri-arrow-left-s-line"
              size="18"
              class="text-medium-emphasis"
            />
          </template>
          <template #item="{ item }">
            <VBtn
              v-if="item.to && !item.disabled"
              :to="item.to"
              variant="text"
              size="small"
              class="text-none px-1"
            >
              <VIcon
                v-if="item.icon"
                :icon="item.icon"
                size="18"
                class="me-1"
              />
              {{ item.title }}
            </VBtn>
            <span
              v-else
              class="text-body-2 d-inline-flex align-center gap-1"
              :class="item.disabled ? 'font-weight-medium' : ''"
            >
              <VIcon
                v-if="item.icon"
                :icon="item.icon"
                size="18"
              />
              {{ item.title }}
            </span>
          </template>
        </VBreadcrumbs>
        <h1
          v-else-if="currentPageTitle"
          class="text-h5 font-weight-medium mb-0 d-inline-flex align-center gap-2"
        >
          <VIcon
            v-if="currentPageIcon"
            :icon="currentPageIcon"
            size="24"
          />
          {{ currentPageTitle }}
        </h1>
      </div>
      <VChip
        v-if="environmentLabel"
        size="small"
        variant="tonal"
        color="primary"
        prepend-icon="ri-stack-line"
      >
        {{ environmentLabel }}
      </VChip>
    </div>
    <TaraQuickNav />
  </div>
</template>

<style scoped>
.tara-breadcrumbs :deep(.v-breadcrumbs-divider) {
  padding-inline: 4px;
}
</style>