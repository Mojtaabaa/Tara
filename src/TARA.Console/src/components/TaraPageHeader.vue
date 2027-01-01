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
        <nav
          v-if="items.length"
          class="tara-breadcrumb-nav"
          :aria-label="$t('a11y.breadcrumb')"
        >
          <ol class="tara-breadcrumb-list d-flex flex-wrap align-center gap-1 ma-0 pa-0">
            <li
              v-for="(item, index) in items"
              :key="`${item.title}-${index}`"
              class="d-inline-flex align-center"
            >
              <VBtn
                v-if="item.to && !item.disabled"
                :to="item.to"
                variant="text"
                size="small"
                class="text-none px-1 tara-breadcrumb-link"
              >
                <VIcon
                  v-if="item.icon"
                  :icon="item.icon"
                  size="18"
                  class="me-1"
                  aria-hidden="true"
                />
                {{ item.title }}
              </VBtn>
              <span
                v-else
                class="text-body-2 d-inline-flex align-center gap-1 tara-breadcrumb-current"
                :class="item.disabled ? 'font-weight-medium' : ''"
                :aria-current="index === items.length - 1 ? 'page' : undefined"
              >
                <VIcon
                  v-if="item.icon"
                  :icon="item.icon"
                  size="18"
                  aria-hidden="true"
                />
                {{ item.title }}
              </span>
              <VIcon
                v-if="index < items.length - 1"
                icon="ri-arrow-left-s-line"
                size="18"
                class="text-medium-emphasis mx-1 tara-breadcrumb-separator"
                aria-hidden="true"
              />
            </li>
          </ol>
        </nav>
        <h1
          v-if="items.length && currentPageTitle"
          class="tara-sr-only"
        >
          {{ currentPageTitle }}
        </h1>
        <h1
          v-else-if="currentPageTitle"
          class="text-h5 font-weight-medium mb-0 d-inline-flex align-center gap-2"
        >
          <VIcon
            v-if="currentPageIcon"
            :icon="currentPageIcon"
            size="24"
            aria-hidden="true"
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
.tara-breadcrumb-list {
  list-style: none;
}

.tara-breadcrumb-link {
  min-block-size: 32px;
}

.tara-breadcrumb-separator {
  flex-shrink: 0;
}

[dir="rtl"] .tara-breadcrumb-separator {
  transform: scaleX(-1);
}

.tara-breadcrumb-current {
  color: rgba(var(--v-theme-on-surface), var(--v-high-emphasis-opacity));
}
</style>
