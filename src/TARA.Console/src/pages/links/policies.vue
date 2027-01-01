<script setup lang="ts">
import { useTaraNotify } from '@/composables/useTaraNotify'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

interface SettingsDto {
  analyticsRawRetentionDays: number
  analyticsAggregateRetentionMonths: number
  etag?: string | null
}
interface CacheStatus { enabled: boolean; hits: number; misses: number; invalidations: number; errors: number }
interface PipelineStatus {
  enqueued: number; queueDropped: number; published: number; publishFailed: number; consumed: number
  consumerRetried: number; deadLettered: number; fallbackLocal: number; eventLoss: number; deadLetterRows: number
}

const { t } = useI18n()
const linkCaps = useLinkCapabilitiesStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

const loading = ref(false)
const busy = ref(false)
const error = ref<string | null>(null)
const notice = ref<string | null>(null)
const etag = ref<string | null>(null)
const rawDays = ref(90)
const aggregateMonths = ref(24)
const backfillFrom = ref('')
const backfillTo = ref('')
const reconcileDay = ref('')
const cacheStatus = ref<CacheStatus | null>(null)
const pipelineStatus = ref<PipelineStatus | null>(null)

const allowed = computed(() => linkCaps.can('links.settings.manage'))

function showNotice(message: string) {
  useTaraNotify().success(message)
}

async function load() {
  if (!environmentId.value) return
  loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled || !allowed.value) return
    const [settings, cache, pipeline] = await Promise.all([
      $api<SettingsDto>(`/environments/${environmentId.value}/link-settings`),
      $api<CacheStatus>(`/environments/${environmentId.value}/link-analytics/cache/status`),
      $api<PipelineStatus>(`/environments/${environmentId.value}/link-analytics/pipeline/status`),
    ])
    etag.value = settings.etag ?? null
    rawDays.value = settings.analyticsRawRetentionDays
    aggregateMonths.value = settings.analyticsAggregateRetentionMonths
    cacheStatus.value = cache
    pipelineStatus.value = pipeline
  }
  catch (e) { error.value = parseApiError(e) }
  finally { loading.value = false }
}

async function saveRetention() {
  if (!environmentId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    const updated = await $api<SettingsDto>(`/environments/${environmentId.value}/link-settings`, {
      method: 'PUT',
      headers: etag.value ? { 'If-Match': etag.value } : {},
      body: { analyticsRawRetentionDays: Number(rawDays.value), analyticsAggregateRetentionMonths: Number(aggregateMonths.value) },
    })
    etag.value = updated.etag ?? null
    showNotice(t('links.l2.common.saved'))
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function runRetention() {
  if (!environmentId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-analytics/retention/run`, { method: 'POST', body: { nowUtc: null } })
    showNotice(t('links.l2.policies.retentionDone'))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function runBackfill() {
  if (!environmentId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-analytics/rollups/backfill`, {
      method: 'POST',
      body: { fromUtc: new Date(backfillFrom.value).toISOString(), toUtc: new Date(backfillTo.value).toISOString() },
    })
    showNotice(t('links.l2.policies.backfillDone'))
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function runReconcile() {
  if (!environmentId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-analytics/rollups/reconcile`, {
      method: 'POST',
      body: { dayUtc: new Date(reconcileDay.value).toISOString() },
    })
    showNotice(t('links.l2.policies.reconcileDone'))
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function invalidateCache() {
  if (!environmentId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-analytics/cache/invalidate`, { method: 'POST' })
    showNotice(t('links.l2.policies.cacheInvalidated'))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l2.policies.title')" :subtitle="t('links.l2.policies.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l2.policies.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !allowed" type="warning" variant="tonal" class="mb-3">{{ t('links.l2.common.forbidden') }}</VAlert>

    <template v-if="allowed">
      <VRow>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l2.policies.retention')">
            <VRow>
              <VCol cols="12" md="6"><VTextField v-model.number="rawDays" type="number" min="1" max="365" :label="t('links.l2.policies.rawDays')" data-testid="retention-raw-days" /></VCol>
              <VCol cols="12" md="6"><VTextField v-model.number="aggregateMonths" type="number" min="1" max="120" :label="t('links.l2.policies.aggregateMonths')" data-testid="retention-aggregate-months" /></VCol>
            </VRow>
            <div class="d-flex flex-wrap ga-2 mt-2">
              <VBtn color="primary" :loading="busy" prepend-icon="ri-save-3-line" data-testid="retention-save" @click="saveRetention">{{ t('links.l2.policies.saveRetention') }}</VBtn>
              <VBtn variant="tonal" :loading="busy" :disabled="!linkCaps.feature('retention')" prepend-icon="ri-delete-bin-7-line" data-testid="retention-run" @click="runRetention">
                {{ t('links.l2.policies.runRetention') }}
              </VBtn>
            </div>
          </TaraPageCard>
        </VCol>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l2.policies.cache')">
            <div v-if="cacheStatus" class="d-flex flex-wrap ga-2 mb-3">
              <VChip variant="tonal">{{ t('links.l2.policies.cacheHits') }}: {{ cacheStatus.hits }}</VChip>
              <VChip variant="tonal">{{ t('links.l2.policies.cacheMisses') }}: {{ cacheStatus.misses }}</VChip>
              <VChip variant="tonal">{{ t('links.l2.policies.cacheErrors') }}: {{ cacheStatus.errors }}</VChip>
              <VChip :color="cacheStatus.enabled ? 'success' : 'default'" variant="tonal">{{ cacheStatus.enabled ? 'Enabled' : t('links.l2.policies.cacheDisabled') }}</VChip>
            </div>
            <VBtn variant="tonal" :loading="busy" prepend-icon="ri-refresh-line" @click="invalidateCache">{{ t('links.l2.policies.invalidateCache') }}</VBtn>
          </TaraPageCard>
        </VCol>
      </VRow>

      <VRow class="mt-2">
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l2.policies.backfill')">
            <VRow>
              <VCol cols="12" md="6"><TaraDatePicker v-model="backfillFrom" type="datetime-local" :label="t('links.l2.policies.from')" /></VCol>
              <VCol cols="12" md="6"><TaraDatePicker v-model="backfillTo" type="datetime-local" :label="t('links.l2.policies.to')" /></VCol>
            </VRow>
            <VBtn color="primary" class="mt-2" :loading="busy" :disabled="!backfillFrom || !backfillTo" prepend-icon="ri-play-line" @click="runBackfill">
              {{ t('links.l2.policies.runBackfill') }}
            </VBtn>
            <VDivider class="my-4" />
            <VRow>
              <VCol cols="12" md="8"><TaraDatePicker v-model="reconcileDay" type="date" :label="t('links.l2.policies.day')" /></VCol>
              <VCol cols="12" md="4" class="d-flex align-center">
                <VBtn variant="tonal" :loading="busy" :disabled="!reconcileDay" @click="runReconcile">{{ t('links.l2.policies.runReconcile') }}</VBtn>
              </VCol>
            </VRow>
          </TaraPageCard>
        </VCol>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l2.policies.pipeline')">
            <div v-if="pipelineStatus" class="d-flex flex-wrap ga-2">
              <VChip variant="tonal">{{ t('links.l2.policies.enqueued') }}: {{ pipelineStatus.enqueued }}</VChip>
              <VChip variant="tonal">{{ t('links.l2.policies.queueDropped') }}: {{ pipelineStatus.queueDropped }}</VChip>
              <VChip variant="tonal">{{ t('links.l2.policies.published') }}: {{ pipelineStatus.published }}</VChip>
              <VChip variant="tonal">{{ t('links.l2.policies.consumed') }}: {{ pipelineStatus.consumed }}</VChip>
              <VChip variant="tonal">{{ t('links.l2.policies.deadLetters') }}: {{ pipelineStatus.deadLettered }}</VChip>
              <VChip variant="tonal">{{ t('links.l2.policies.fallbackLocal') }}: {{ pipelineStatus.fallbackLocal }}</VChip>
              <VChip variant="tonal" :color="pipelineStatus.eventLoss ? 'error' : 'default'">{{ t('links.l2.policies.eventLoss') }}: {{ pipelineStatus.eventLoss }}</VChip>
              <VChip variant="tonal">{{ t('links.l2.policies.deadLetterRows') }}: {{ pipelineStatus.deadLetterRows }}</VChip>
            </div>
          </TaraPageCard>
        </VCol>
      </VRow>
    </template>
  </TaraPageCard>
</template>
