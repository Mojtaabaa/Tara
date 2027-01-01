<script setup lang="ts">
import type { TaraDashboardSnapshot } from '@/composables/useTaraDashboard'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useConsoleSiteSettings, resolveDashboardSla } from '@/composables/useConsoleSiteSettings'
import { USER_GUIDE_SCENARIO_CUSTOMER_URL } from '@/constants/userGuide'

const props = defineProps<{
  snapshot: TaraDashboardSnapshot | null
}>()

const { t } = useI18n()
const siteSettings = useConsoleSiteSettings()
const { envStore, environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

const OPEN_KEY = 'tara-golive-open-v1'
const open = ref(localStorage.getItem(OPEN_KEY) !== '0')
watch(open, value => localStorage.setItem(OPEN_KEY, value ? '1' : '0'))

const hidden = ref(false)
const clusterCount = ref(0)
const routeCount = ref(0)
const hasPublished = ref(false)
const loading = ref(false)

const selectedEnv = computed(() =>
  envStore.environments.find(e => e.id === environmentId.value),
)

const slaConfigured = computed(() => {
  if (localStorage.getItem('tara-sla-reviewed-v1') === '1')
    return true
  const s = resolveDashboardSla(siteSettings.settings.value, environmentId.value)
  return s.availabilityWarnPercent !== 99
    || s.availabilityCritPercent !== 95
    || s.latencyP95WarnMs !== 800
    || s.latencyP95CritMs !== 2000
})

const steps = computed(() => [
  {
    key: 'production',
    done: selectedEnv.value?.isProduction === true,
    label: t('goLive.stepProduction'),
    to: { name: 'root' },
    guide: '#scenario-step-login',
  },
  {
    key: 'clusters',
    done: clusterCount.value >= 1,
    label: t('goLive.stepClusters', { n: clusterCount.value }),
    to: { name: 'clusters' },
    guide: '#scenario-step-clusters',
  },
  {
    key: 'routes',
    done: routeCount.value >= 1,
    label: t('goLive.stepRoutes', { n: routeCount.value }),
    to: { name: 'routes' },
    guide: '#scenario-step-routes',
  },
  {
    key: 'publish',
    done: hasPublished.value,
    label: t('goLive.stepPublish'),
    to: { name: 'configuration' },
    guide: '#scenario-step-publish',
  },
  {
    key: 'nodes',
    done: (props.snapshot?.nodeCount ?? 0) > 0
      && props.snapshot?.nodesOnline === props.snapshot?.nodeCount,
    label: t('goLive.stepNodes', {
      online: props.snapshot?.nodesOnline ?? 0,
      total: props.snapshot?.nodeCount ?? 0,
    }),
    to: { name: 'nodes' },
    guide: '#scenario-step-nodes',
  },
  {
    key: 'sla',
    done: slaConfigured.value,
    label: t('goLive.stepSlaSettings'),
    to: { name: 'settings' },
    guide: '#scenario-step-sla-settings',
  },
])

const completedCount = computed(() => steps.value.filter(s => s.done).length)
const allDone = computed(() => steps.value.length > 0 && completedCount.value === steps.value.length)

function storageKey() {
  return `tara-golive-dismiss-v1:${environmentId.value ?? 'none'}`
}

function readHidden() {
  hidden.value = localStorage.getItem(storageKey()) === '1'
}

function dismiss() {
  localStorage.setItem(storageKey(), '1')
  hidden.value = true
}

async function loadProgress() {
  const id = environmentId.value
  if (!id)
    return
  readHidden()
  if (hidden.value) {
    clusterCount.value = 0
    routeCount.value = 0
    hasPublished.value = false
    return
  }
  loading.value = true
  try {
    const [clustersResult, routesResult, activeResult] = await Promise.allSettled([
      $api<unknown[]>(`/environments/${id}/clusters`),
      $api<unknown[]>(`/environments/${id}/routes`),
      $api<{ version?: number }>(`/environments/${id}/publish/active`),
    ])
    clusterCount.value = clustersResult.status === 'fulfilled' ? clustersResult.value.length : 0
    routeCount.value = routesResult.status === 'fulfilled' ? routesResult.value.length : 0
    const active = activeResult.status === 'fulfilled' ? activeResult.value : null
    hasPublished.value = active?.version != null && active.version > 0
  }
  finally {
    loading.value = false
  }
}

whenReady(async () => {
  await Promise.allSettled([siteSettings.load(), loadProgress()])
})
watchEnvironment(async () => {
  await Promise.allSettled([siteSettings.load(true), loadProgress()])
})
watch(environmentId, readHidden)
</script>

<template>
  <VCard
    v-if="!hidden"
    v-show="environmentId"
    class="mb-4"
    :loading="loading"
  >
    <VCardTitle
      class="d-flex flex-wrap align-center justify-space-between gap-2 cursor-pointer"
      role="button"
      tabindex="0"
      :aria-expanded="open"
      @click="open = !open"
      @keydown.enter.prevent="open = !open"
      @keydown.space.prevent="open = !open"
    >
      <span>
        <VIcon
          icon="ri-checkbox-multiple-line"
          class="me-2"
          aria-hidden="true"
        />
        {{ t('goLive.title') }}
        <VChip
          size="x-small"
          class="ms-2"
          :color="allDone ? 'success' : undefined"
        >
          {{ completedCount }}/{{ steps.length }}
        </VChip>
      </span>
      <VIcon
        :icon="open ? 'ri-arrow-up-s-line' : 'ri-arrow-down-s-line'"
        aria-hidden="true"
      />
    </VCardTitle>
    <VExpandTransition>
      <VCardText v-show="open">
        <p class="text-body-2 text-medium-emphasis mb-3">
          {{ t('goLive.subtitle') }}
        </p>
        <VAlert
          v-if="allDone"
          type="success"
          variant="tonal"
          density="compact"
          class="mb-3"
        >
          {{ t('goLive.allDone') }}
        </VAlert>
        <VList density="compact">
          <VListItem
            v-for="step in steps"
            :key="step.key"
            :to="step.to"
          >
            <template #prepend>
              <VIcon
                :icon="step.done ? 'ri-checkbox-circle-fill' : 'ri-checkbox-blank-circle-line'"
                :color="step.done ? 'success' : undefined"
              />
            </template>
            <VListItemTitle>{{ step.label }}</VListItemTitle>
          </VListItem>
        </VList>
        <div class="d-flex flex-wrap gap-2 mt-2">
          <VBtn
            size="small"
            variant="tonal"
            :href="USER_GUIDE_SCENARIO_CUSTOMER_URL"
            target="_blank"
            rel="noopener"
          >
            {{ t('goLive.openScenario') }}
          </VBtn>
          <VBtn
            size="small"
            variant="text"
            @click.stop="loadProgress"
          >
            {{ t('goLive.refresh') }}
          </VBtn>
          <VBtn
            v-if="allDone"
            size="small"
            variant="outlined"
            @click.stop="dismiss"
          >
            {{ t('goLive.dismiss') }}
          </VBtn>
        </div>
      </VCardText>
    </VExpandTransition>
  </VCard>
</template>