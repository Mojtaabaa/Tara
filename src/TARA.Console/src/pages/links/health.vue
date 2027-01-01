<script setup lang="ts">
import type { LinkL3DestinationHealth, LinkL3HealthPolicy } from '@/composables/useLinkL3'
import { formatL3Date, splitL3List, useLinkL3Base } from '@/composables/useLinkL3'

interface HealthOverviewRow {
  destinationId: string
  linkId: string
  linkTitle: string
  destinationName: string
  targetUrl: string
  isEnabled: boolean
  isFallback: boolean
  healthCheckPolicyId?: string | null
  healthStatus: string
  lastCheckedUtc?: string | null
  lastLatencyMs?: number | null
  lastError?: string | null
}

interface HealthHistoryRow {
  id: string
  status: string
  previousStatus: string
  checkedUtc: string
  latencyMs?: number | null
  error?: string | null
  source: string
}

const base = useLinkL3Base()
const { t, linkCaps, environmentId, whenReady, watchEnvironment, error, notice,
  canView, canManage, routingEnabled, healthEnabled, showNotice, handleError, envBase } = base

const overview = ref<HealthOverviewRow[]>([])
const policies = ref<LinkL3HealthPolicy[]>([])
const history = ref<HealthHistoryRow[]>([])
const historyTarget = ref<HealthOverviewRow | null>(null)
const historyDialog = ref(false)
const overrideDialog = ref(false)
const overrideTarget = ref<HealthOverviewRow | null>(null)
const overrideStatus = ref('Healthy')
const overrideReason = ref('')
const policyDialog = ref(false)
const editingPolicy = ref(false)
const loadingData = ref(false)
const busy = ref(false)
const statuses = ['Unknown', 'Healthy', 'Degraded', 'Unhealthy', 'Disabled']

const policyForm = reactive({
  id: '',
  name: '',
  enabled: true,
  method: 'GET',
  healthCheckPath: '/healthz',
  timeoutMs: 3000,
  intervalSeconds: 30,
  expectedStatusCodes: '200',
  failureThreshold: 3,
  recoveryThreshold: 2,
  cooldownSeconds: 30,
  maxResponseSizeBytes: 65536,
  allowPrivateNetwork: false,
  allowedPrivateHosts: '',
  degradedLatencyMs: null as number | null,
  followRedirects: false,
  maxRedirects: 0,
  etag: null as string | null,
})

async function loadData() {
  if (!environmentId.value) return
  loadingData.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled) return
    if (healthEnabled.value || routingEnabled.value) {
      const [rows, policyRows] = await Promise.all([
        $api<HealthOverviewRow[]>(`${envBase()}/link-routing/health/overview`).catch(() => []),
        healthEnabled.value ? $api<LinkL3HealthPolicy[]>(`${envBase()}/link-health-policies`).catch(() => []) : Promise.resolve([]),
      ])
      overview.value = rows ?? []
      policies.value = policyRows ?? []
    }
  }
  catch (e) { handleError(e) }
  finally { loadingData.value = false }
}

function openOverride(row: HealthOverviewRow) {
  overrideTarget.value = row
  overrideStatus.value = row.healthStatus || 'Healthy'
  overrideReason.value = ''
  overrideDialog.value = true
}

async function submitOverride() {
  if (!overrideTarget.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`${envBase()}/links/${overrideTarget.value.linkId}/destinations/${overrideTarget.value.destinationId}/health/override`, {
      method: 'POST',
      body: { status: overrideStatus.value, reason: overrideReason.value.trim() || null },
    })
    overrideDialog.value = false
    showNotice(t('links.l3.health.overrideSaved'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

async function probeNow(row: HealthOverviewRow) {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api<LinkL3DestinationHealth>(`${envBase()}/links/${row.linkId}/destinations/${row.destinationId}/health/probe`, { method: 'POST' })
    showNotice(t('links.l3.health.probeDone'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

async function openHistory(row: HealthOverviewRow) {
  if (!environmentId.value) return
  error.value = null
  try {
    history.value = await $api<HealthHistoryRow[]>(`${envBase()}/links/${row.linkId}/destinations/${row.destinationId}/health/history`)
    historyTarget.value = row
    historyDialog.value = true
  }
  catch (e) { handleError(e) }
}

function openPolicyCreate() {
  editingPolicy.value = false
  Object.assign(policyForm, {
    id: '',
    name: '',
    enabled: true,
    method: 'GET',
    healthCheckPath: '/healthz',
    timeoutMs: 3000,
    intervalSeconds: 30,
    expectedStatusCodes: '200',
    failureThreshold: 3,
    recoveryThreshold: 2,
    cooldownSeconds: 30,
    maxResponseSizeBytes: 65536,
    allowPrivateNetwork: false,
    allowedPrivateHosts: '',
    degradedLatencyMs: null,
    followRedirects: false,
    maxRedirects: 0,
    etag: null,
  })
  policyDialog.value = true
}

function openPolicyEdit(policy: LinkL3HealthPolicy) {
  editingPolicy.value = true
  Object.assign(policyForm, {
    id: policy.id,
    name: policy.name,
    enabled: policy.enabled,
    method: policy.method,
    healthCheckPath: policy.healthCheckPath ?? '',
    timeoutMs: policy.timeoutMs,
    intervalSeconds: policy.intervalSeconds,
    expectedStatusCodes: policy.expectedStatusCodes.join(', '),
    failureThreshold: policy.failureThreshold,
    recoveryThreshold: policy.recoveryThreshold,
    cooldownSeconds: policy.cooldownSeconds,
    maxResponseSizeBytes: policy.maxResponseSizeBytes,
    allowPrivateNetwork: policy.allowPrivateNetwork,
    allowedPrivateHosts: policy.allowedPrivateHosts.join(', '),
    degradedLatencyMs: policy.degradedLatencyMs ?? null,
    followRedirects: policy.followRedirects,
    maxRedirects: policy.maxRedirects,
    etag: policy.etag ?? null,
  })
  policyDialog.value = true
}

async function savePolicy() {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    const body = {
      name: policyForm.name.trim(),
      enabled: policyForm.enabled,
      method: policyForm.method,
      healthCheckPath: policyForm.healthCheckPath.trim() || null,
      timeoutMs: Number(policyForm.timeoutMs),
      intervalSeconds: Number(policyForm.intervalSeconds),
      expectedStatusCodes: splitL3List(policyForm.expectedStatusCodes).map(Number),
      failureThreshold: Number(policyForm.failureThreshold),
      recoveryThreshold: Number(policyForm.recoveryThreshold),
      cooldownSeconds: Number(policyForm.cooldownSeconds),
      maxResponseSizeBytes: Number(policyForm.maxResponseSizeBytes),
      allowPrivateNetwork: policyForm.allowPrivateNetwork,
      allowedPrivateHosts: splitL3List(policyForm.allowedPrivateHosts),
      degradedLatencyMs: policyForm.degradedLatencyMs ? Number(policyForm.degradedLatencyMs) : null,
      followRedirects: policyForm.followRedirects,
      maxRedirects: Number(policyForm.maxRedirects),
    }
    if (editingPolicy.value) {
      await $api(`${envBase()}/link-health-policies/${policyForm.id}`, {
        method: 'PUT',
        headers: { 'If-Match': policyForm.etag ?? '' },
        body,
      })
    }
    else {
      await $api(`${envBase()}/link-health-policies`, { method: 'POST', body })
    }
    policyDialog.value = false
    showNotice(t('links.l3.health.policySaved'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

async function deletePolicy(policy: LinkL3HealthPolicy) {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`${envBase()}/link-health-policies/${policy.id}`, {
      method: 'DELETE',
      headers: { 'If-Match': policy.etag ?? '' },
    })
    showNotice(t('links.l3.health.policyDeleted'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

function policyName(id?: string | null) {
  return policies.value.find(p => p.id === id)?.name ?? '—'
}

function statusColor(status: string) {
  if (status === 'Healthy') return 'success'
  if (status === 'Degraded') return 'warning'
  if (status === 'Unhealthy') return 'error'
  if (status === 'Disabled') return 'default'
  return 'info'
}

watch(environmentId, loadData)
whenReady(loadData)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l3.health.title')" :subtitle="t('links.l3.health.subtitle')" :loading="loadingData">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="loadData">{{ t('links.l3.common.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="health-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !healthEnabled" type="info" variant="tonal" class="mb-3" data-testid="health-disabled">{{ t('links.l3.health.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && healthEnabled && !canView" type="warning" variant="tonal" class="mb-3">{{ t('links.l3.common.forbidden') }}</VAlert>
    <VAlert type="info" variant="tonal" density="compact" class="mb-3">{{ t('links.l3.health.ssrfHint') }}</VAlert>

    <template v-if="canView && healthEnabled">
      <div class="d-flex align-center justify-space-between mb-2">
        <h3 class="text-subtitle-1 font-weight-medium">{{ t('links.l3.health.overviewTitle') }}</h3>
        <VChip variant="tonal">{{ overview.length }}</VChip>
      </div>
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="health-overview-table">
          <thead>
            <tr>
              <th scope="col">{{ t('links.l3.common.link') }}</th>
              <th scope="col">{{ t('links.l3.destinations.name') }}</th>
              <th scope="col">{{ t('links.l3.common.status') }}</th>
              <th scope="col">{{ t('links.l3.health.policy') }}</th>
              <th scope="col">{{ t('links.l3.health.lastChecked') }}</th>
              <th scope="col">{{ t('links.l3.health.latency') }}</th>
              <th scope="col">{{ t('links.l3.health.lastError') }}</th>
              <th scope="col" />
            </tr>
          </thead>
          <tbody>
            <tr v-for="row in overview" :key="row.destinationId" :data-testid="`health-row-${row.destinationName}`">
              <td>
                <div class="font-weight-medium">{{ row.linkTitle }}</div>
                <div class="text-caption text-medium-emphasis" dir="ltr">{{ row.targetUrl }}</div>
              </td>
              <td>
                {{ row.destinationName }}
                <VChip v-if="row.isFallback" size="x-small" color="warning" variant="tonal">{{ t('links.l3.destinations.fallback') }}</VChip>
              </td>
              <td><VChip size="small" :color="statusColor(row.healthStatus)" variant="tonal" :data-testid="`health-status-${row.destinationName}`">{{ row.healthStatus }}</VChip></td>
              <td>{{ policyName(row.healthCheckPolicyId) }}</td>
              <td class="text-caption">{{ formatL3Date(row.lastCheckedUtc) }}</td>
              <td>{{ row.lastLatencyMs != null ? `${row.lastLatencyMs} ms` : '—' }}</td>
              <td class="text-caption" dir="ltr">{{ row.lastError ?? '—' }}</td>
              <td class="text-end text-no-wrap">
                <VBtn size="small" variant="text" :disabled="!canManage" data-testid="health-override" @click="openOverride(row)">{{ t('links.l3.health.override') }}</VBtn>
                <VBtn size="small" variant="text" :loading="busy" :disabled="!canManage || !row.healthCheckPolicyId" data-testid="health-probe" @click="probeNow(row)">{{ t('links.l3.health.probe') }}</VBtn>
                <VBtn size="small" variant="text" @click="openHistory(row)">{{ t('links.l3.health.history') }}</VBtn>
              </td>
            </tr>
            <tr v-if="!overview.length"><td colspan="8" class="text-center text-medium-emphasis">{{ t('links.l3.health.empty') }}</td></tr>
          </tbody>
        </VTable>
      </div>

      <div class="d-flex align-center justify-space-between mb-2 mt-6">
        <h3 class="text-subtitle-1 font-weight-medium">{{ t('links.l3.health.policiesTitle') }}</h3>
        <VBtn color="primary" prepend-icon="ri-add-line" :disabled="!canManage" data-testid="health-policy-create" @click="openPolicyCreate">{{ t('links.l3.health.addPolicy') }}</VBtn>
      </div>
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="health-policies-table">
          <thead>
            <tr>
              <th scope="col">{{ t('links.l3.health.policyName') }}</th>
              <th scope="col">{{ t('links.l3.health.method') }}</th>
              <th scope="col">{{ t('links.l3.health.path') }}</th>
              <th scope="col">{{ t('links.l3.health.interval') }}</th>
              <th scope="col">{{ t('links.l3.health.thresholds') }}</th>
              <th scope="col">{{ t('links.l3.health.privateNetwork') }}</th>
              <th scope="col" />
            </tr>
          </thead>
          <tbody>
            <tr v-for="policy in policies" :key="policy.id" :data-testid="`health-policy-row-${policy.name}`">
              <td>{{ policy.name }} <VChip size="x-small" :color="policy.enabled ? 'success' : 'default'" variant="tonal">{{ policy.enabled ? t('links.l3.common.enabled') : t('links.l3.common.disabledState') }}</VChip></td>
              <td>{{ policy.method }}</td>
              <td dir="ltr">{{ policy.healthCheckPath ?? '/' }}</td>
              <td>{{ policy.intervalSeconds }}s</td>
              <td class="text-caption">{{ t('links.l3.health.failures') }} {{ policy.failureThreshold }} · {{ t('links.l3.health.recoveries') }} {{ policy.recoveryThreshold }}</td>
              <td>{{ policy.allowPrivateNetwork ? policy.allowedPrivateHosts.join(', ') || t('links.l3.common.yes') : t('links.l3.common.no') }}</td>
              <td class="text-end text-no-wrap">
                <VBtn size="small" variant="text" :disabled="!canManage" data-testid="health-policy-edit" @click="openPolicyEdit(policy)">{{ t('links.l3.common.edit') }}</VBtn>
                <VBtn size="small" variant="text" color="error" :disabled="!canManage" @click="deletePolicy(policy)">{{ t('links.l3.common.delete') }}</VBtn>
              </td>
            </tr>
            <tr v-if="!policies.length"><td colspan="7" class="text-center text-medium-emphasis">{{ t('links.l3.health.noPolicies') }}</td></tr>
          </tbody>
        </VTable>
      </div>
    </template>
  </TaraPageCard>

  <VDialog v-model="overrideDialog" max-width="460">
    <VCard :title="t('links.l3.health.overrideTitle')">
      <VCardText>
        <div class="text-body-2 mb-3">{{ overrideTarget?.linkTitle }} — {{ overrideTarget?.destinationName }}</div>
        <VSelect v-model="overrideStatus" :items="statuses" :label="t('links.l3.common.status')" data-testid="health-override-status" />
        <VTextField v-model="overrideReason" :label="t('links.l3.common.reason')" data-testid="health-override-reason" />
      </VCardText>
      <VCardActions>
        <VSpacer />
        <VBtn variant="text" @click="overrideDialog = false">{{ t('links.l3.common.cancel') }}</VBtn>
        <VBtn color="primary" :loading="busy" data-testid="health-override-save" @click="submitOverride">{{ t('links.l3.common.save') }}</VBtn>
      </VCardActions>
    </VCard>
  </VDialog>

  <VDialog v-model="historyDialog" max-width="760">
    <VCard :title="`${t('links.l3.health.historyTitle')} — ${historyTarget?.destinationName ?? ''}`">
      <VCardText>
        <VTable density="compact">
          <thead><tr><th scope="col">{{ t('links.l3.health.checkedAt') }}</th><th scope="col">{{ t('links.l3.common.status') }}</th><th scope="col">{{ t('links.l3.health.previous') }}</th><th scope="col">{{ t('links.l3.health.latency') }}</th><th scope="col">{{ t('links.l3.health.source') }}</th><th scope="col">{{ t('links.l3.health.lastError') }}</th></tr></thead>
          <tbody>
            <tr v-for="row in history" :key="row.id">
              <td class="text-caption">{{ formatL3Date(row.checkedUtc) }}</td>
              <td><VChip size="small" :color="statusColor(row.status)" variant="tonal">{{ row.status }}</VChip></td>
              <td>{{ row.previousStatus }}</td>
              <td>{{ row.latencyMs != null ? `${row.latencyMs} ms` : '—' }}</td>
              <td>{{ row.source }}</td>
              <td dir="ltr" class="text-caption">{{ row.error ?? '—' }}</td>
            </tr>
            <tr v-if="!history.length"><td colspan="6" class="text-center text-medium-emphasis">{{ t('links.l3.common.empty') }}</td></tr>
          </tbody>
        </VTable>
      </VCardText>
      <VCardActions><VSpacer /><VBtn variant="text" @click="historyDialog = false">{{ t('links.l3.common.close') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>

  <VDialog v-model="policyDialog" max-width="820">
    <VCard :title="editingPolicy ? t('links.l3.health.editPolicy') : t('links.l3.health.addPolicy')">
      <VCardText>
        <VRow>
          <VCol cols="12" md="6"><VTextField v-model="policyForm.name" :label="t('links.l3.health.policyName')" data-testid="health-policy-name" /></VCol>
          <VCol cols="6" md="3"><VSelect v-model="policyForm.method" :items="['GET', 'HEAD']" :label="t('links.l3.health.method')" /></VCol>
          <VCol cols="6" md="3" class="d-flex align-center"><VSwitch v-model="policyForm.enabled" :label="t('links.l3.common.enabled')" /></VCol>
          <VCol cols="12" md="6"><VTextField v-model="policyForm.healthCheckPath" :label="t('links.l3.health.path')" dir="ltr" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="policyForm.timeoutMs" type="number" :label="t('links.l3.health.timeoutMs')" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="policyForm.intervalSeconds" type="number" :label="t('links.l3.health.intervalSeconds')" /></VCol>
          <VCol cols="12" md="4"><VTextField v-model="policyForm.expectedStatusCodes" :label="t('links.l3.health.expectedStatusCodes')" dir="ltr" /></VCol>
          <VCol cols="6" md="4"><VTextField v-model.number="policyForm.failureThreshold" type="number" :label="t('links.l3.health.failureThreshold')" /></VCol>
          <VCol cols="6" md="4"><VTextField v-model.number="policyForm.recoveryThreshold" type="number" :label="t('links.l3.health.recoveryThreshold')" /></VCol>
          <VCol cols="6" md="4"><VTextField v-model.number="policyForm.cooldownSeconds" type="number" :label="t('links.l3.health.cooldownSeconds')" /></VCol>
          <VCol cols="6" md="4"><VTextField v-model.number="policyForm.maxResponseSizeBytes" type="number" :label="t('links.l3.health.maxResponseSize')" /></VCol>
          <VCol cols="6" md="4"><VTextField v-model.number="policyForm.degradedLatencyMs" type="number" :label="t('links.l3.health.degradedLatencyMs')" /></VCol>
          <VCol cols="6" md="4" class="d-flex align-center"><VSwitch v-model="policyForm.allowPrivateNetwork" :label="t('links.l3.health.allowPrivateNetwork')" data-testid="health-policy-allow-private" /></VCol>
          <VCol cols="12" md="8"><VTextField v-model="policyForm.allowedPrivateHosts" :label="t('links.l3.health.allowedPrivateHosts')" :hint="t('links.l3.health.allowedPrivateHostsHint')" persistent-hint dir="ltr" /></VCol>
          <VCol cols="6" md="4"><VSwitch v-model="policyForm.followRedirects" :label="t('links.l3.health.followRedirects')" /></VCol>
          <VCol cols="6" md="4"><VTextField v-model.number="policyForm.maxRedirects" type="number" :label="t('links.l3.health.maxRedirects')" :disabled="!policyForm.followRedirects" /></VCol>
        </VRow>
      </VCardText>
      <VCardActions>
        <VSpacer />
        <VBtn variant="text" @click="policyDialog = false">{{ t('links.l3.common.cancel') }}</VBtn>
        <VBtn color="primary" :loading="busy" data-testid="health-policy-save" @click="savePolicy">{{ t('links.l3.common.save') }}</VBtn>
      </VCardActions>
    </VCard>
  </VDialog>
</template>
