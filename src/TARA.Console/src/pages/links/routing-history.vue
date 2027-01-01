<script setup lang="ts">
import { formatL3Date, toL3Iso, useLinkL3Base } from '@/composables/useLinkL3'

interface RoutingTrace {
  eventId: string
  correlationId?: string | null
  linkId?: string | null
  ruleId?: string | null
  destinationId?: string | null
  experimentId?: string | null
  variantId?: string | null
  decisionReason: string
  policyVersion: number
  resolutionMs: number
  occurredUtc: string
  outcome: string
}

interface RoutingHistoryRow {
  id: string
  linkId?: string | null
  entityType: string
  entityId?: string | null
  action: string
  actor: string
  createdUtc: string
  summary?: string | null
}

const base = useLinkL3Base()
const { t, linkCaps, environmentId, whenReady, watchEnvironment, selectedLinkId, linkItems, error,
  canView, routingEnabled, loadLinks, handleError, envBase } = base

const traces = ref<RoutingTrace[]>([])
const history = ref<RoutingHistoryRow[]>([])
const loadingData = ref(false)
const page = ref(1)
const pageSize = ref(25)
const filter = reactive({
  linkId: '',
  fromUtc: '',
  toUtc: '',
  limit: 100,
})
const selectedTrace = ref<RoutingTrace | null>(null)
const traceDialog = ref(false)
const linkFilterItems = computed(() => [{ title: t('links.l3.history.allLinks'), value: '' }, ...linkItems.value])

async function loadTraces() {
  if (!environmentId.value) return
  error.value = null
  try {
    const query: Record<string, unknown> = { limit: Number(filter.limit) || 100 }
    if (filter.linkId) query.linkId = filter.linkId
    if (filter.fromUtc) query.fromUtc = toL3Iso(filter.fromUtc)
    if (filter.toUtc) query.toUtc = toL3Iso(filter.toUtc)
    traces.value = await $api<RoutingTrace[]>(`${envBase()}/link-routing/traces`, { query })
  }
  catch (e) { handleError(e) }
}

async function loadHistory() {
  if (!environmentId.value) return
  error.value = null
  try {
    const query: Record<string, unknown> = { page: page.value, pageSize: pageSize.value }
    if (filter.linkId) query.linkId = filter.linkId
    history.value = await $api<RoutingHistoryRow[]>(`${envBase()}/link-routing/history`, { query })
  }
  catch (e) { handleError(e) }
}

async function loadData() {
  if (!environmentId.value) return
  loadingData.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled) return
    await loadLinks()
    await Promise.all([loadTraces(), loadHistory()])
  }
  catch (e) { handleError(e) }
  finally { loadingData.value = false }
}

async function changePage(delta: number) {
  const next = page.value + delta
  if (next < 1) return
  page.value = next
  await loadHistory()
}

function openTrace(trace: RoutingTrace) {
  selectedTrace.value = trace
  traceDialog.value = true
}

function linkTitle(linkId?: string | null) {
  return base.links.value.find(l => l.id === linkId)?.title ?? (linkId ? linkId.slice(0, 8) : '—')
}

function outcomeColor(outcome: string) {
  if (outcome === 'Redirected') return 'success'
  if (outcome === 'NoDestination' || outcome === 'Error') return 'error'
  return 'default'
}

watch(environmentId, loadData)
whenReady(loadData)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l3.history.title')" :subtitle="t('links.l3.history.subtitle')" :loading="loadingData">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="loadData">{{ t('links.l3.common.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="history-error">{{ error }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !routingEnabled" type="info" variant="tonal" class="mb-3" data-testid="routing-disabled">{{ t('links.l3.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && routingEnabled && !canView" type="warning" variant="tonal" class="mb-3">{{ t('links.l3.common.forbidden') }}</VAlert>

    <template v-if="canView && routingEnabled">
      <VRow class="mb-2">
        <VCol cols="12" md="4"><VSelect v-model="filter.linkId" :items="linkFilterItems" :label="t('links.l3.common.link')" data-testid="history-link-filter" /></VCol>
        <VCol cols="6" md="3"><TaraDatePicker v-model="filter.fromUtc" type="datetime-local" :label="t('links.l3.history.from')" /></VCol>
        <VCol cols="6" md="3"><TaraDatePicker v-model="filter.toUtc" type="datetime-local" :label="t('links.l3.history.to')" /></VCol>
        <VCol cols="12" md="2"><VTextField v-model.number="filter.limit" type="number" :label="t('links.l3.history.limit')" /></VCol>
        <VCol cols="12" class="d-flex ga-2">
          <VBtn color="primary" prepend-icon="ri-search-line" data-testid="history-search" @click="loadData">{{ t('links.l3.history.apply') }}</VBtn>
        </VCol>
      </VRow>

      <div class="d-flex align-center justify-space-between mb-2 mt-3">
        <h3 class="text-subtitle-1 font-weight-medium">{{ t('links.l3.history.tracesTitle') }}</h3>
        <VChip variant="tonal">{{ traces.length }}</VChip>
      </div>
      <VAlert type="info" variant="tonal" density="compact" class="mb-2">{{ t('links.l3.history.traceHint') }}</VAlert>
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="traces-table">
          <thead>
            <tr>
              <th scope="col">{{ t('links.l3.history.time') }}</th>
              <th scope="col">{{ t('links.l3.common.link') }}</th>
              <th scope="col">{{ t('links.l3.history.reason') }}</th>
              <th scope="col">{{ t('links.l3.history.outcome') }}</th>
              <th scope="col">{{ t('links.l3.history.destination') }}</th>
              <th scope="col">{{ t('links.l3.history.rule') }}</th>
              <th scope="col">{{ t('links.l3.history.experiment') }}</th>
              <th scope="col">{{ t('links.l3.history.policyVersion') }}</th>
              <th scope="col">{{ t('links.l3.history.resolutionMs') }}</th>
              <th scope="col" />
            </tr>
          </thead>
          <tbody>
            <tr v-for="trace in traces" :key="trace.eventId" :data-testid="`trace-row-${trace.decisionReason}`">
              <td class="text-caption">{{ formatL3Date(trace.occurredUtc) }}</td>
              <td>{{ linkTitle(trace.linkId) }}</td>
              <td>{{ trace.decisionReason }}</td>
              <td><VChip size="small" :color="outcomeColor(trace.outcome)" variant="tonal">{{ trace.outcome }}</VChip></td>
              <td class="text-caption" dir="ltr">{{ trace.destinationId?.slice(0, 8) ?? '—' }}</td>
              <td class="text-caption" dir="ltr">{{ trace.ruleId?.slice(0, 8) ?? '—' }}</td>
              <td class="text-caption" dir="ltr">{{ trace.experimentId ? `${trace.experimentId.slice(0, 8)} / ${trace.variantId?.slice(0, 8) ?? '—'}` : '—' }}</td>
              <td>v{{ trace.policyVersion }}</td>
              <td>{{ trace.resolutionMs }} ms</td>
              <td><VBtn size="small" variant="text" data-testid="trace-detail" @click="openTrace(trace)">{{ t('links.l3.history.detail') }}</VBtn></td>
            </tr>
            <tr v-if="!traces.length"><td colspan="10" class="text-center text-medium-emphasis">{{ t('links.l3.history.noTraces') }}</td></tr>
          </tbody>
        </VTable>
      </div>

      <div class="d-flex align-center justify-space-between mb-2 mt-6">
        <h3 class="text-subtitle-1 font-weight-medium">{{ t('links.l3.history.historyTitle') }}</h3>
        <div class="d-flex align-center ga-2">
          <VBtn size="small" variant="tonal" :disabled="page <= 1" @click="changePage(-1)">‹</VBtn>
          <span class="text-caption">{{ t('links.l3.history.page') }} {{ page }}</span>
          <VBtn size="small" variant="tonal" @click="changePage(1)">›</VBtn>
        </div>
      </div>
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="history-table">
          <thead>
            <tr>
              <th scope="col">{{ t('links.l3.history.time') }}</th>
              <th scope="col">{{ t('links.l3.common.link') }}</th>
              <th scope="col">{{ t('links.l3.history.entityType') }}</th>
              <th scope="col">{{ t('links.l3.history.action') }}</th>
              <th scope="col">{{ t('links.l3.history.actor') }}</th>
              <th scope="col">{{ t('links.l3.history.summary') }}</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="row in history" :key="row.id" :data-testid="`history-row-${row.action}`">
              <td class="text-caption">{{ formatL3Date(row.createdUtc) }}</td>
              <td>{{ linkTitle(row.linkId) }}</td>
              <td>{{ row.entityType }}</td>
              <td><code>{{ row.action }}</code></td>
              <td dir="ltr">{{ row.actor }}</td>
              <td>{{ row.summary ?? '—' }}</td>
            </tr>
            <tr v-if="!history.length"><td colspan="6" class="text-center text-medium-emphasis">{{ t('links.l3.common.empty') }}</td></tr>
          </tbody>
        </VTable>
      </div>
    </template>
  </TaraPageCard>

  <VDialog v-model="traceDialog" max-width="720">
    <VCard :title="t('links.l3.history.traceDetailTitle')">
      <VCardText v-if="selectedTrace">
        <VTable density="compact">
          <tbody>
            <tr><th scope="col">{{ t('links.l3.history.eventId') }}</th><td dir="ltr">{{ selectedTrace.eventId }}</td></tr>
            <tr><th scope="col">{{ t('links.l3.history.correlationId') }}</th><td dir="ltr">{{ selectedTrace.correlationId ?? '—' }}</td></tr>
            <tr><th scope="col">{{ t('links.l3.history.time') }}</th><td>{{ formatL3Date(selectedTrace.occurredUtc) }}</td></tr>
            <tr><th scope="col">{{ t('links.l3.common.link') }}</th><td>{{ linkTitle(selectedTrace.linkId) }} <span dir="ltr">{{ selectedTrace.linkId ?? '' }}</span></td></tr>
            <tr><th scope="col">{{ t('links.l3.history.destination') }}</th><td dir="ltr">{{ selectedTrace.destinationId ?? '—' }}</td></tr>
            <tr><th scope="col">{{ t('links.l3.history.rule') }}</th><td dir="ltr">{{ selectedTrace.ruleId ?? '—' }}</td></tr>
            <tr><th scope="col">{{ t('links.l3.history.experiment') }}</th><td dir="ltr">{{ selectedTrace.experimentId ?? '—' }} / {{ selectedTrace.variantId ?? '—' }}</td></tr>
            <tr><th scope="col">{{ t('links.l3.history.reason') }}</th><td>{{ selectedTrace.decisionReason }}</td></tr>
            <tr><th scope="col">{{ t('links.l3.history.outcome') }}</th><td>{{ selectedTrace.outcome }}</td></tr>
            <tr><th scope="col">{{ t('links.l3.history.policyVersion') }}</th><td>v{{ selectedTrace.policyVersion }}</td></tr>
            <tr><th scope="col">{{ t('links.l3.history.resolutionMs') }}</th><td>{{ selectedTrace.resolutionMs }} ms</td></tr>
          </tbody>
        </VTable>
      </VCardText>
      <VCardActions><VSpacer /><VBtn variant="text" @click="traceDialog = false">{{ t('links.l3.common.close') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>
</template>
