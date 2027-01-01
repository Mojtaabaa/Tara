<script setup lang="ts">
import type { LinkL3Destination } from '@/composables/useLinkL3'
import { formatL3Date, toL3Iso, toL3LocalInput, useLinkL3Base } from '@/composables/useLinkL3'

interface ExperimentVariant {
  id?: string
  name: string
  destinationId: string
  weight: number
  isControl: boolean
  isEnabled: boolean
}

interface ExperimentDto {
  id: string
  name: string
  description?: string | null
  status: string
  metric: string
  startUtc?: string | null
  endUtc?: string | null
  winnerVariantId?: string | null
  salt: string
  variants: ExperimentVariant[]
  etag?: string | null
}

interface VariantAnalytics {
  variantId: string
  name: string
  isControl: boolean
  weight: number
  redirects: number
  errors: number
  approxUniqueVisitors: number
  errorRatePercent: number
  observedTrafficPercent: number
  conversions: number
}

interface ExperimentAnalytics {
  experimentId: string
  status: string
  metric: string
  conversionAvailable: boolean
  conversionNote: string
  fromUtc: string
  toUtc: string
  totalRedirects: number
  totalErrors: number
  variants: VariantAnalytics[]
  byDevice: Array<{ name: string; clicks: number; approxUniqueVisitors: number }>
  byCountry: Array<{ name: string; clicks: number; approxUniqueVisitors: number }>
  byDay: Array<{ name: string; clicks: number; approxUniqueVisitors: number }>
}

const base = useLinkL3Base()
const { t, linkCaps, environmentId, whenReady, watchEnvironment, selectedLinkId, linkItems, error, notice,
  canView, canManage, canAnalytics, routingEnabled, experimentsEnabled, showNotice, loadLinks, handleError, linkBase } = base

const experiments = ref<ExperimentDto[]>([])
const destinations = ref<LinkL3Destination[]>([])
const analytics = ref<ExperimentAnalytics | null>(null)
const analyticsExperimentId = ref('')
const loadingData = ref(false)
const busy = ref(false)
const dialogOpen = ref(false)
const editing = ref(false)
const conversionForm = reactive({ experimentId: '', eventName: 'Signup', visitorKey: '', variantId: '', value: '', idempotencyKey: '' })

const form = reactive({
  id: '',
  name: '',
  description: '',
  metric: 'Redirects',
  startUtc: '',
  endUtc: '',
  etag: null as string | null,
  variants: [] as ExperimentVariant[],
})

const destinationItems = computed(() => destinations.value.map(d => ({ title: d.name, value: d.id })))

function newVariant(index: number): ExperimentVariant {
  return {
    name: index === 0 ? 'Control' : `Variant ${index + 1}`,
    destinationId: destinations.value[Math.min(index, destinations.value.length - 1)]?.id ?? '',
    weight: 50,
    isControl: index === 0,
    isEnabled: true,
  }
}

async function loadData() {
  if (!environmentId.value) return
  loadingData.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled) return
    await loadLinks()
    if (!selectedLinkId.value) {
      experiments.value = []
      destinations.value = []
      analytics.value = null
      return
    }
    const [expList, destList] = await Promise.all([
      $api<ExperimentDto[]>(`${linkBase()}/experiments`).catch(() => []),
      $api<LinkL3Destination[]>(`${linkBase()}/destinations`),
    ])
    experiments.value = expList ?? []
    destinations.value = destList ?? []
    if (analyticsExperimentId.value && experiments.value.some(e => e.id === analyticsExperimentId.value))
      await loadAnalytics(analyticsExperimentId.value)
    else {
      analytics.value = null
      analyticsExperimentId.value = ''
    }
  }
  catch (e) { handleError(e) }
  finally { loadingData.value = false }
}

function openCreate() {
  editing.value = false
  Object.assign(form, {
    id: '',
    name: '',
    description: '',
    metric: 'Redirects',
    startUtc: '',
    endUtc: '',
    etag: null,
    variants: [newVariant(0), newVariant(1)],
  })
  dialogOpen.value = true
}

function openEdit(experiment: ExperimentDto) {
  editing.value = true
  Object.assign(form, {
    id: experiment.id,
    name: experiment.name,
    description: experiment.description ?? '',
    metric: experiment.metric,
    startUtc: toL3LocalInput(experiment.startUtc),
    endUtc: toL3LocalInput(experiment.endUtc),
    etag: experiment.etag ?? null,
    variants: experiment.variants.map(v => ({ ...v })),
  })
  dialogOpen.value = true
}

function addVariant() {
  if (form.variants.length >= 10) return
  form.variants.push(newVariant(form.variants.length))
}

function removeVariant(index: number) {
  if (form.variants.length <= 2) return
  const wasControl = form.variants[index]?.isControl
  form.variants.splice(index, 1)
  if (wasControl && form.variants.length) form.variants[0]!.isControl = true
}

function setControl(index: number) {
  form.variants.forEach((variant, i) => { variant.isControl = i === index })
}

async function saveExperiment() {
  if (busy.value || !selectedLinkId.value) return
  busy.value = true
  error.value = null
  try {
    const body = {
      name: form.name.trim(),
      description: form.description.trim() || null,
      metric: form.metric,
      startUtc: toL3Iso(form.startUtc),
      endUtc: toL3Iso(form.endUtc),
      variants: form.variants.map(v => ({
        name: v.name.trim(),
        destinationId: v.destinationId,
        weight: Number(v.weight),
        isControl: v.isControl,
        isEnabled: v.isEnabled,
      })),
    }
    if (editing.value) {
      await $api(`${linkBase()}/experiments/${form.id}`, {
        method: 'PUT',
        headers: { 'If-Match': form.etag ?? '' },
        body,
      })
    }
    else {
      await $api(`${linkBase()}/experiments`, { method: 'POST', body })
    }
    dialogOpen.value = false
    showNotice(t('links.l3.experiments.saved'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

async function changeStatus(experiment: ExperimentDto, action: string) {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`${linkBase()}/experiments/${experiment.id}/${action}`, { method: 'POST' })
    showNotice(t('links.l3.experiments.statusChanged'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

async function selectWinner(experiment: ExperimentDto, variantId: string) {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`${linkBase()}/experiments/${experiment.id}/winner`, {
      method: 'POST',
      body: { variantId },
    })
    showNotice(t('links.l3.experiments.winnerSelected'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

async function removeExperiment(experiment: ExperimentDto) {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`${linkBase()}/experiments/${experiment.id}`, {
      method: 'DELETE',
      headers: { 'If-Match': experiment.etag ?? '' },
    })
    showNotice(t('links.l3.experiments.deleted'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

async function loadAnalytics(experimentId: string) {
  if (!environmentId.value || !selectedLinkId.value) return
  error.value = null
  try {
    analytics.value = await $api<ExperimentAnalytics>(`${linkBase()}/experiments/${experimentId}/analytics`)
    analyticsExperimentId.value = experimentId
    conversionForm.experimentId = experimentId
  }
  catch (e) { handleError(e) }
}

async function recordConversion() {
  if (!conversionForm.experimentId || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`${linkBase()}/experiments/${conversionForm.experimentId}/conversions`, {
      method: 'POST',
      body: {
        eventName: conversionForm.eventName.trim(),
        visitorKey: conversionForm.visitorKey.trim(),
        variantId: conversionForm.variantId || null,
        value: conversionForm.value.trim() || null,
        idempotencyKey: conversionForm.idempotencyKey.trim() || null,
      },
    })
    showNotice(t('links.l3.experiments.conversionRecorded'))
    await loadAnalytics(conversionForm.experimentId)
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

function statusColor(status: string) {
  if (status === 'Running') return 'success'
  if (status === 'Paused') return 'warning'
  if (status === 'Completed') return 'primary'
  if (status === 'RolledBack') return 'error'
  return 'default'
}

function variantName(experiment: ExperimentDto, variantId?: string | null) {
  return experiment.variants.find(v => v.id === variantId)?.name ?? '—'
}

watch(environmentId, loadData)
watch(selectedLinkId, () => { analytics.value = null; analyticsExperimentId.value = ''; if (!loadingData.value) loadData() })
whenReady(loadData)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l3.experiments.title')" :subtitle="t('links.l3.experiments.subtitle')" :loading="loadingData">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="loadData">{{ t('links.l3.common.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="experiments-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !experimentsEnabled" type="info" variant="tonal" class="mb-3" data-testid="experiments-disabled">{{ t('links.l3.experiments.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && experimentsEnabled && !canView" type="warning" variant="tonal" class="mb-3">{{ t('links.l3.common.forbidden') }}</VAlert>

    <template v-if="canView && experimentsEnabled">
      <div class="d-flex flex-wrap align-center ga-2 mb-3">
        <VSelect v-model="selectedLinkId" :items="linkItems" :label="t('links.l3.common.selectLink')" style="max-width: 460px" data-testid="experiments-link-select" />
        <VSpacer />
        <VBtn color="primary" prepend-icon="ri-add-line" :disabled="!canManage || !destinations.length" data-testid="experiment-create" @click="openCreate">{{ t('links.l3.experiments.add') }}</VBtn>
      </div>
      <VAlert type="info" variant="tonal" density="compact" class="mb-3">{{ t('links.l3.experiments.honestHint') }}</VAlert>

      <VTable density="compact" data-testid="experiments-table">
        <thead>
          <tr>
            <th scope="col">{{ t('links.l3.experiments.name') }}</th>
            <th scope="col">{{ t('links.l3.experiments.status') }}</th>
            <th scope="col">{{ t('links.l3.experiments.variants') }}</th>
            <th scope="col">{{ t('links.l3.experiments.schedule') }}</th>
            <th scope="col">{{ t('links.l3.experiments.winner') }}</th>
            <th scope="col" />
          </tr>
        </thead>
        <tbody>
          <tr v-for="experiment in experiments" :key="experiment.id" :data-testid="`experiment-row-${experiment.name}`">
            <td>
              <div class="font-weight-medium">{{ experiment.name }}</div>
              <div class="text-caption text-medium-emphasis">{{ experiment.metric }} · {{ experiment.salt.slice(0, 8) }}…</div>
            </td>
            <td><VChip size="small" :color="statusColor(experiment.status)" variant="tonal">{{ experiment.status }}</VChip></td>
            <td class="text-caption">
              <div v-for="variant in experiment.variants" :key="variant.id">
                {{ variant.name }} ({{ variant.weight }}%){{ variant.isControl ? ` · ${t('links.l3.experiments.control')}` : '' }}
              </div>
            </td>
            <td class="text-caption">
              <div>{{ experiment.startUtc ? formatL3Date(experiment.startUtc) : t('links.l3.common.always') }}</div>
              <div>{{ experiment.endUtc ? formatL3Date(experiment.endUtc) : t('links.l3.common.noExpiry') }}</div>
            </td>
            <td>
              <VChip v-if="experiment.winnerVariantId" size="small" color="primary" variant="tonal">{{ variantName(experiment, experiment.winnerVariantId) }}</VChip>
              <span v-else class="text-medium-emphasis">—</span>
            </td>
            <td class="text-end text-no-wrap">
              <VBtn v-if="experiment.status === 'Draft' || experiment.status === 'Paused'" size="small" variant="text" :disabled="!canManage" data-testid="experiment-edit" @click="openEdit(experiment)">{{ t('links.l3.common.edit') }}</VBtn>
              <VBtn v-if="experiment.status === 'Draft' || experiment.status === 'Paused'" size="small" variant="text" color="success" :loading="busy" :disabled="!canManage" data-testid="experiment-start" @click="changeStatus(experiment, 'start')">{{ t('links.l3.experiments.start') }}</VBtn>
              <VBtn v-if="experiment.status === 'Running'" size="small" variant="text" color="warning" :loading="busy" :disabled="!canManage" data-testid="experiment-pause" @click="changeStatus(experiment, 'pause')">{{ t('links.l3.experiments.pause') }}</VBtn>
              <VBtn v-if="experiment.status === 'Paused'" size="small" variant="text" color="success" :loading="busy" :disabled="!canManage" @click="changeStatus(experiment, 'resume')">{{ t('links.l3.experiments.resume') }}</VBtn>
              <VBtn v-if="experiment.status === 'Running' || experiment.status === 'Paused'" size="small" variant="text" :loading="busy" :disabled="!canManage" @click="changeStatus(experiment, 'stop')">{{ t('links.l3.experiments.stop') }}</VBtn>
              <VBtn v-if="experiment.status === 'Paused' || experiment.status === 'Stopped'" size="small" variant="text" :disabled="!canManage" data-testid="experiment-winner-control" @click="selectWinner(experiment, experiment.variants.find(v => v.isControl)?.id ?? '')">
                {{ t('links.l3.experiments.pickControl') }}
              </VBtn>
              <VBtn v-if="experiment.status !== 'Draft' && experiment.status !== 'RolledBack'" size="small" variant="text" color="error" :loading="busy" :disabled="!canManage" @click="changeStatus(experiment, 'rollback')">{{ t('links.l3.experiments.rollback') }}</VBtn>
              <VBtn size="small" variant="tonal" :disabled="!canAnalytics" data-testid="experiment-analytics" @click="loadAnalytics(experiment.id)">{{ t('links.l3.experiments.analytics') }}</VBtn>
              <VBtn v-if="experiment.status === 'Draft'" size="small" variant="text" color="error" :disabled="!canManage" @click="removeExperiment(experiment)">{{ t('links.l3.common.delete') }}</VBtn>
            </td>
          </tr>
          <tr v-if="!experiments.length"><td colspan="6" class="text-center text-medium-emphasis">{{ t('links.l3.experiments.empty') }}</td></tr>
        </tbody>
      </VTable>

      <template v-if="analytics">
        <VDivider class="my-4" />
        <div data-testid="experiment-analytics-section">
          <div class="d-flex flex-wrap align-center ga-2 mb-2">
            <h3 class="text-subtitle-1 font-weight-medium">{{ t('links.l3.experiments.analyticsTitle') }}</h3>
            <VChip variant="tonal">{{ analytics.status }}</VChip>
            <VChip v-if="!analytics.conversionAvailable" color="warning" variant="tonal" data-testid="conversion-not-available">{{ t('links.l3.experiments.conversionNotAvailable') }}</VChip>
            <VChip v-else color="success" variant="tonal">{{ t('links.l3.experiments.conversionAvailable') }}</VChip>
          </div>
          <VAlert :type="analytics.conversionAvailable ? 'info' : 'warning'" variant="tonal" density="compact" class="mb-3">{{ analytics.conversionNote }}</VAlert>
          <VRow>
            <VCol cols="6" md="3"><VCard variant="tonal" class="pa-3"><div class="text-caption">{{ t('links.l3.experiments.totalRedirects') }}</div><div class="text-h5">{{ analytics.totalRedirects }}</div></VCard></VCol>
            <VCol cols="6" md="3"><VCard variant="tonal" class="pa-3"><div class="text-caption">{{ t('links.l3.experiments.totalErrors') }}</div><div class="text-h5">{{ analytics.totalErrors }}</div></VCard></VCol>
            <VCol cols="6" md="3"><VCard variant="tonal" class="pa-3"><div class="text-caption">{{ t('links.l3.experiments.windowFrom') }}</div><div class="text-caption">{{ formatL3Date(analytics.fromUtc) }}</div></VCard></VCol>
            <VCol cols="6" md="3"><VCard variant="tonal" class="pa-3"><div class="text-caption">{{ t('links.l3.experiments.windowTo') }}</div><div class="text-caption">{{ formatL3Date(analytics.toUtc) }}</div></VCard></VCol>
          </VRow>
          <VTable density="compact" class="mt-3">
            <thead>
              <tr>
                <th scope="col">{{ t('links.l3.experiments.variant') }}</th>
                <th scope="col">{{ t('links.l3.destinations.weight') }}</th>
                <th scope="col">{{ t('links.l3.experiments.redirects') }}</th>
                <th scope="col">{{ t('links.l3.experiments.errors') }}</th>
                <th scope="col">{{ t('links.l3.experiments.uniqueVisitors') }}</th>
                <th scope="col">{{ t('links.l3.experiments.observedTraffic') }}</th>
                <th scope="col">{{ t('links.l3.experiments.conversions') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="variant in analytics.variants" :key="variant.variantId">
                <td>{{ variant.name }} <VChip v-if="variant.isControl" size="x-small" variant="tonal">{{ t('links.l3.experiments.control') }}</VChip></td>
                <td>{{ variant.weight }}%</td>
                <td>{{ variant.redirects }}</td>
                <td>{{ variant.errors }} ({{ variant.errorRatePercent }}%)</td>
                <td>{{ variant.approxUniqueVisitors }}</td>
                <td>{{ variant.observedTrafficPercent }}%</td>
                <td>{{ analytics.conversionAvailable ? variant.conversions : t('links.l3.experiments.notAvailable') }}</td>
              </tr>
            </tbody>
          </VTable>
          <VRow class="mt-3">
            <VCol cols="12" md="4">
              <div class="text-subtitle-2 mb-1">{{ t('links.l3.experiments.byDevice') }}</div>
              <div v-for="row in analytics.byDevice" :key="row.name" class="d-flex justify-space-between text-caption"><span>{{ row.name }}</span><span>{{ row.clicks }}</span></div>
            </VCol>
            <VCol cols="12" md="4">
              <div class="text-subtitle-2 mb-1">{{ t('links.l3.experiments.byCountry') }}</div>
              <div v-for="row in analytics.byCountry" :key="row.name" class="d-flex justify-space-between text-caption"><span>{{ row.name }}</span><span>{{ row.clicks }}</span></div>
            </VCol>
            <VCol cols="12" md="4">
              <div class="text-subtitle-2 mb-1">{{ t('links.l3.experiments.byDay') }}</div>
              <div v-for="row in analytics.byDay" :key="row.name" class="d-flex justify-space-between text-caption"><span>{{ row.name }}</span><span>{{ row.clicks }}</span></div>
            </VCol>
          </VRow>
          <VDivider class="my-3" />
          <div class="text-subtitle-2 mb-2">{{ t('links.l3.experiments.recordConversion') }}</div>
          <VRow>
            <VCol cols="12" md="3"><VTextField v-model="conversionForm.eventName" :label="t('links.l3.experiments.eventName')" data-testid="conversion-event" /></VCol>
            <VCol cols="12" md="3"><VTextField v-model="conversionForm.visitorKey" :label="t('links.l3.experiments.visitorKey')" data-testid="conversion-visitor" /></VCol>
            <VCol cols="12" md="3">
              <VSelect v-model="conversionForm.variantId" :items="analytics.variants.map(v => ({ title: v.name, value: v.variantId }))" :label="t('links.l3.experiments.variant')" clearable />
            </VCol>
            <VCol cols="12" md="3"><VTextField v-model="conversionForm.idempotencyKey" :label="t('links.l3.experiments.idempotencyKey')" dir="ltr" /></VCol>
            <VCol cols="12" md="3"><VBtn color="primary" :loading="busy" :disabled="!canManage" data-testid="conversion-submit" @click="recordConversion">{{ t('links.l3.experiments.recordConversion') }}</VBtn></VCol>
          </VRow>
        </div>
      </template>
    </template>
  </TaraPageCard>

  <VDialog v-model="dialogOpen" max-width="900">
    <VCard :title="editing ? t('links.l3.experiments.editTitle') : t('links.l3.experiments.addTitle')">
      <VCardText>
        <VRow>
          <VCol cols="12" md="6"><VTextField v-model="form.name" :label="t('links.l3.experiments.name')" data-testid="experiment-name" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model="form.metric" :label="t('links.l3.experiments.metric')" /></VCol>
          <VCol cols="12" md="6"><VTextField v-model="form.description" :label="t('links.l3.experiments.description')" /></VCol>
          <VCol cols="6" md="3"><TaraDatePicker v-model="form.startUtc" type="datetime-local" :label="t('links.l3.experiments.startUtc')" /></VCol>
          <VCol cols="6" md="3"><TaraDatePicker v-model="form.endUtc" type="datetime-local" :label="t('links.l3.experiments.endUtc')" /></VCol>
          <VCol cols="12">
            <div class="d-flex align-center justify-space-between mb-2">
              <div class="text-subtitle-2">{{ t('links.l3.experiments.variants') }}</div>
              <VBtn size="small" variant="tonal" prepend-icon="ri-add-line" :disabled="form.variants.length >= 10" data-testid="experiment-add-variant" @click="addVariant">{{ t('links.l3.experiments.addVariant') }}</VBtn>
            </div>
            <div v-for="(variant, index) in form.variants" :key="index" class="d-flex flex-wrap align-center ga-2 mb-2" data-testid="experiment-variant-row">
              <VTextField v-model="variant.name" :label="t('links.l3.experiments.variantName')" density="compact" hide-details style="max-width: 180px" />
              <VSelect v-model="variant.destinationId" :items="destinationItems" :label="t('links.l3.experiments.destination')" density="compact" hide-details style="max-width: 230px" />
              <VTextField v-model.number="variant.weight" type="number" :label="t('links.l3.destinations.weight')" density="compact" hide-details style="max-width: 110px" />
              <VCheckbox v-model="variant.isEnabled" :label="t('links.l3.common.enabled')" density="compact" hide-details />
              <VBtn size="small" :variant="variant.isControl ? 'flat' : 'tonal'" :color="variant.isControl ? 'primary' : undefined" data-testid="experiment-variant-control" @click="setControl(index)">
                {{ variant.isControl ? t('links.l3.experiments.control') : t('links.l3.experiments.makeControl') }}
              </VBtn>
              <VBtn size="small" variant="text" color="error" :disabled="form.variants.length <= 2" @click="removeVariant(index)">{{ t('links.l3.common.delete') }}</VBtn>
            </div>
          </VCol>
        </VRow>
      </VCardText>
      <VCardActions>
        <VSpacer />
        <VBtn variant="text" @click="dialogOpen = false">{{ t('links.l3.common.cancel') }}</VBtn>
        <VBtn color="primary" :loading="busy" data-testid="experiment-save" @click="saveExperiment">{{ t('links.l3.common.save') }}</VBtn>
      </VCardActions>
    </VCard>
  </VDialog>
</template>
