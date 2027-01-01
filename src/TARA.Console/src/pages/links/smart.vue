<script setup lang="ts">
import type { LinkL3Destination, LinkL3RoutingPolicy } from '@/composables/useLinkL3'
import { formatL3Date, useLinkL3Base } from '@/composables/useLinkL3'

interface OverviewExperiment {
  id: string
  name: string
  status: string
}

interface HealthOverview {
  destinationId: string
  healthStatus: string
  lastCheckedUtc?: string | null
}

interface HistoryRow {
  id: string
  action: string
  summary?: string | null
  createdUtc: string
}

const router = useRouter()
const base = useLinkL3Base()
const { t, linkCaps, environmentId, whenReady, watchEnvironment, selectedLinkId, selectedLink, linkItems, error, notice,
  canView, canManage, canPublish, routingEnabled, experimentsEnabled, healthEnabled, showNotice, loadLinks, handleError, linkBase, envBase } = base

const destinations = ref<LinkL3Destination[]>([])
const policy = ref<LinkL3RoutingPolicy | null>(null)
const ruleCount = ref(0)
const activeExperiment = ref<OverviewExperiment | null>(null)
const health = ref<HealthOverview[]>([])
const history = ref<HistoryRow[]>([])
const validation = ref<{ valid: boolean; message?: string | null; linkCount: number } | null>(null)
const loadingData = ref(false)
const busy = ref(false)

async function loadData() {
  if (!environmentId.value) return
  loadingData.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled) return
    await loadLinks()
    if (!selectedLinkId.value) {
      destinations.value = []
      policy.value = null
      ruleCount.value = 0
      return
    }
    const [destList, policyDto, rules, experiments, healthRows, historyRows] = await Promise.all([
      $api<LinkL3Destination[]>(`${linkBase()}/destinations`).catch(() => []),
      $api<LinkL3RoutingPolicy>(`${linkBase()}/routing-policy`).catch(() => null),
      $api<unknown[]>(`${linkBase()}/routing-rules`).catch(() => []),
      experimentsEnabled.value ? $api<OverviewExperiment[]>(`${linkBase()}/experiments`).catch(() => []) : Promise.resolve([]),
      healthEnabled.value ? $api<HealthOverview[]>(`${envBase()}/link-routing/health/overview`).catch(() => []) : Promise.resolve([]),
      $api<HistoryRow[]>(`${envBase()}/link-routing/history`, { query: { linkId: selectedLinkId.value, page: 1, pageSize: 5 } }).catch(() => []),
    ])
    destinations.value = destList ?? []
    policy.value = policyDto
    ruleCount.value = rules?.length ?? 0
    activeExperiment.value = experiments?.find(e => e.status === 'Running') ?? experiments?.[0] ?? null
    health.value = healthRows ?? []
    history.value = historyRows ?? []
  }
  catch (e) { handleError(e) }
  finally { loadingData.value = false }
}

async function validateConfiguration() {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    validation.value = await $api(`${envBase()}/link-routing/validate`, { method: 'POST' })
    showNotice(t('links.l3.dashboard.validated'))
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

function healthFor(destinationId: string) {
  return health.value.find(h => h.destinationId === destinationId)?.healthStatus ?? 'Unknown'
}

function healthColor(status?: string | null) {
  if (status === 'Healthy') return 'success'
  if (status === 'Degraded') return 'warning'
  if (status === 'Unhealthy') return 'error'
  return 'default'
}

function navigate(name: string) {
  router.push({ name: name as never })
}

watch(environmentId, loadData)
watch(selectedLinkId, () => { validation.value = null; if (!loadingData.value) loadData() })
whenReady(loadData)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l3.dashboard.title')" :subtitle="t('links.l3.dashboard.subtitle')" :loading="loadingData">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="loadData">{{ t('links.l3.common.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="smart-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !routingEnabled" type="info" variant="tonal" class="mb-3" data-testid="routing-disabled">{{ t('links.l3.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && routingEnabled && !canView" type="warning" variant="tonal" class="mb-3">{{ t('links.l3.common.forbidden') }}</VAlert>

    <template v-if="canView && routingEnabled">
      <VRow class="mb-3">
        <VCol cols="12" md="7">
          <VSelect v-model="selectedLinkId" :items="linkItems" :label="t('links.l3.common.selectLink')" data-testid="smart-link-select" />
        </VCol>
        <VCol cols="12" md="5" class="d-flex align-center justify-md-end ga-2">
          <VBtn color="primary" :loading="busy" :disabled="!canPublish" prepend-icon="ri-check-double-line" data-testid="smart-validate" @click="validateConfiguration">
            {{ t('links.l3.dashboard.validate') }}
          </VBtn>
        </VCol>
      </VRow>
      <VAlert v-if="validation" :type="validation.valid ? 'success' : 'error'" variant="tonal" class="mb-3" data-testid="smart-validation-result">
        {{ validation.message ?? (validation.valid ? t('links.l3.dashboard.valid') : t('links.l3.dashboard.invalid')) }} ({{ validation.linkCount }})
      </VAlert>

      <VRow>
        <VCol cols="6" md="3">
          <VCard variant="tonal" class="pa-4 h-100">
            <div class="text-caption">{{ t('links.l3.dashboard.destinations') }}</div>
            <div class="text-h4" data-testid="smart-destination-count">{{ destinations.length }}</div>
            <VBtn size="small" variant="text" class="mt-1 px-0" @click="navigate('links-destinations')">{{ t('links.l3.dashboard.manageDestinations') }}</VBtn>
          </VCard>
        </VCol>
        <VCol cols="6" md="3">
          <VCard variant="tonal" class="pa-4 h-100">
            <div class="text-caption">{{ t('links.l3.dashboard.rules') }}</div>
            <div class="text-h4" data-testid="smart-rule-count">{{ ruleCount }}</div>
            <VBtn size="small" variant="text" class="mt-1 px-0" @click="navigate('links-rules')">{{ t('links.l3.dashboard.manageRules') }}</VBtn>
          </VCard>
        </VCol>
        <VCol cols="6" md="3">
          <VCard variant="tonal" class="pa-4 h-100">
            <div class="text-caption">{{ t('links.l3.dashboard.algorithm') }}</div>
            <div class="text-h6" data-testid="smart-algorithm">{{ policy?.algorithm ?? 'Priority' }}</div>
            <div class="text-caption mt-1">
              {{ policy?.healthAware ? t('links.l3.destinations.healthAware') : t('links.l3.dashboard.healthAwareOff') }}
            </div>
          </VCard>
        </VCol>
        <VCol cols="6" md="3">
          <VCard variant="tonal" class="pa-4 h-100">
            <div class="text-caption">{{ t('links.l3.dashboard.experiment') }}</div>
            <div class="text-h6" data-testid="smart-experiment">{{ activeExperiment?.name ?? '—' }}</div>
            <div class="text-caption mt-1">{{ activeExperiment?.status ?? t('links.l3.dashboard.noExperiment') }}</div>
          </VCard>
        </VCol>
      </VRow>

      <VRow class="mt-1">
        <VCol cols="12" md="7">
          <TaraPageCard :title="t('links.l3.dashboard.destinationSummary')">
            <div class="tara-table-responsive">
              <VTable density="compact" data-testid="smart-destinations-table">
                <thead>
                  <tr>
                    <th scope="col">{{ t('links.l3.destinations.name') }}</th>
                    <th scope="col">{{ t('links.l3.rules.priority') }}</th>
                    <th scope="col">{{ t('links.l3.destinations.weight') }}</th>
                    <th scope="col">{{ t('links.l3.common.status') }}</th>
                    <th scope="col">{{ t('links.l3.destinations.health') }}</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="destination in destinations" :key="destination.id">
                    <td>
                      {{ destination.name }}
                      <VChip v-if="destination.isDefault" size="x-small" color="primary" variant="tonal">{{ t('links.l3.destinations.default') }}</VChip>
                      <VChip v-if="destination.isFallback" size="x-small" color="warning" variant="tonal">{{ t('links.l3.destinations.fallback') }}</VChip>
                    </td>
                    <td>{{ destination.priority }}</td>
                    <td>{{ destination.weight }}</td>
                    <td><VChip size="small" :color="destination.isEnabled ? 'success' : 'default'" variant="tonal">{{ destination.isEnabled ? t('links.l3.common.enabled') : t('links.l3.common.disabledState') }}</VChip></td>
                    <td><VChip size="small" :color="healthColor(healthFor(destination.id))" variant="tonal">{{ healthFor(destination.id) }}</VChip></td>
                  </tr>
                  <tr v-if="!destinations.length"><td colspan="5" class="text-center text-medium-emphasis">{{ t('links.l3.destinations.empty') }}</td></tr>
                </tbody>
              </VTable>
            </div>
          </TaraPageCard>
        </VCol>
        <VCol cols="12" md="5">
          <TaraPageCard :title="t('links.l3.dashboard.quickActions')">
            <div class="d-flex flex-column ga-2">
              <VBtn variant="tonal" prepend-icon="ri-shuffle-line" @click="navigate('links-destinations')">{{ t('links.l3.menu.destinations') }}</VBtn>
              <VBtn variant="tonal" prepend-icon="ri-git-branch-line" @click="navigate('links-rules')">{{ t('links.l3.menu.rules') }}</VBtn>
              <VBtn variant="tonal" prepend-icon="ri-play-circle-line" @click="navigate('links-simulator')">{{ t('links.l3.menu.simulator') }}</VBtn>
              <VBtn v-if="experimentsEnabled" variant="tonal" prepend-icon="ri-flask-line" @click="navigate('links-experiments')">{{ t('links.l3.menu.experiments') }}</VBtn>
              <VBtn v-if="healthEnabled" variant="tonal" prepend-icon="ri-heart-pulse-line" @click="navigate('links-health')">{{ t('links.l3.menu.health') }}</VBtn>
              <VBtn variant="tonal" prepend-icon="ri-history-line" @click="navigate('links-routing-history')">{{ t('links.l3.menu.history') }}</VBtn>
            </div>
          </TaraPageCard>
          <TaraPageCard class="mt-4" :title="t('links.l3.dashboard.recentHistory')">
            <div v-for="row in history" :key="row.id" class="mb-2">
              <div class="text-body-2">{{ row.summary ?? row.action }}</div>
              <div class="text-caption text-medium-emphasis">{{ formatL3Date(row.createdUtc) }}</div>
            </div>
            <div v-if="!history.length" class="text-medium-emphasis">{{ t('links.l3.common.empty') }}</div>
          </TaraPageCard>
        </VCol>
      </VRow>
    </template>
  </TaraPageCard>
</template>
