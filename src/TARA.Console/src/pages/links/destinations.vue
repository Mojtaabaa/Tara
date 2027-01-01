<script setup lang="ts">
import type { LinkL3Destination, LinkL3HealthPolicy, LinkL3RoutingPolicy } from '@/composables/useLinkL3'
import { formatL3Date, linkL3Algorithms, splitL3List, toL3Iso, toL3LocalInput, useLinkL3Base } from '@/composables/useLinkL3'

interface DestinationForm {
  id: string
  name: string
  targetUrl: string
  priority: number
  weight: number
  isEnabled: boolean
  isDefault: boolean
  isFallback: boolean
  startAt: string
  expiresAt: string
  healthCheckPolicyId: string | null
  description: string
  tags: string
  metadata: string
  etag: string | null
}

const base = useLinkL3Base()
const { t, linkCaps, environmentId, whenReady, watchEnvironment, links, selectedLinkId, linkItems, error, notice,
  canView, canManage, routingEnabled, showNotice, loadLinks, handleError, linkBase, envBase } = base

const destinations = ref<LinkL3Destination[]>([])
const policy = ref<LinkL3RoutingPolicy | null>(null)
const healthPolicies = ref<LinkL3HealthPolicy[]>([])
const loadingData = ref(false)
const busy = ref(false)
const dialogOpen = ref(false)
const editing = ref(false)
const form = reactive<DestinationForm>(emptyForm())
const policyForm = reactive({
  algorithm: 'Priority',
  healthAware: false,
  requireHealthy: false,
  manualDestinationId: '' as string,
})

const healthPolicyItems = computed(() => [
  { title: t('links.l3.common.none'), value: null },
  ...healthPolicies.value.map(p => ({ title: p.name, value: p.id })),
])
const destinationItems = computed(() => destinations.value.map(d => ({ title: d.name, value: d.id })))

function emptyForm(): DestinationForm {
  return {
    id: '',
    name: '',
    targetUrl: '',
    priority: 100,
    weight: 100,
    isEnabled: true,
    isDefault: false,
    isFallback: false,
    startAt: '',
    expiresAt: '',
    healthCheckPolicyId: null,
    description: '',
    tags: '',
    metadata: '',
    etag: null,
  }
}

function metadataToText(metadata?: Record<string, string> | null) {
  return Object.entries(metadata ?? {}).map(([key, value]) => `${key}=${value}`).join(', ')
}

function parseMetadata(text: string) {
  const result: Record<string, string> = {}
  for (const pair of text.split(',').map(item => item.trim()).filter(Boolean)) {
    const index = pair.indexOf('=')
    if (index <= 0) throw new Error(t('links.l3.destinations.metadataInvalid'))
    result[pair.slice(0, index).trim()] = pair.slice(index + 1).trim()
  }
  return result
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
      destinations.value = []
      policy.value = null
      return
    }
    const [destList, policyDto, policyList] = await Promise.all([
      $api<LinkL3Destination[]>(`${linkBase()}/destinations`),
      $api<LinkL3RoutingPolicy>(`${linkBase()}/routing-policy`),
      base.healthEnabled.value ? $api<LinkL3HealthPolicy[]>(`${envBase()}/link-health-policies`).catch(() => []) : Promise.resolve([]),
    ])
    destinations.value = destList ?? []
    policy.value = policyDto
    healthPolicies.value = policyList ?? []
    policyForm.algorithm = policyDto?.algorithm ?? 'Priority'
    policyForm.healthAware = !!policyDto?.healthAware
    policyForm.requireHealthy = !!policyDto?.requireHealthy
    policyForm.manualDestinationId = policyDto?.manualDestinationId ?? ''
  }
  catch (e) { handleError(e) }
  finally { loadingData.value = false }
}

function openCreate() {
  form.id = ''
  Object.assign(form, emptyForm(), { priority: nextPriority(), healthCheckPolicyId: null })
  editing.value = false
  dialogOpen.value = true
}

function nextPriority() {
  return destinations.value.length ? Math.max(...destinations.value.map(d => d.priority)) + 10 : 10
}

function openEdit(destination: LinkL3Destination) {
  Object.assign(form, {
    id: destination.id,
    name: destination.name,
    targetUrl: destination.targetUrl,
    priority: destination.priority,
    weight: destination.weight,
    isEnabled: destination.isEnabled,
    isDefault: destination.isDefault,
    isFallback: destination.isFallback,
    startAt: toL3LocalInput(destination.startAtUtc),
    expiresAt: toL3LocalInput(destination.expiresAtUtc),
    healthCheckPolicyId: destination.healthCheckPolicyId ?? null,
    description: destination.description ?? '',
    tags: (destination.tags ?? []).join(', '),
    metadata: metadataToText(destination.metadata),
    etag: destination.etag ?? null,
  })
  editing.value = true
  dialogOpen.value = true
}

async function saveDestination() {
  if (!environmentId.value || !selectedLinkId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    const tags = splitL3List(form.tags)
    const metadata = parseMetadata(form.metadata)
    const body = {
      name: form.name.trim(),
      targetUrl: form.targetUrl.trim(),
      priority: Number(form.priority),
      weight: Number(form.weight),
      isEnabled: form.isEnabled,
      isDefault: form.isDefault,
      isFallback: form.isFallback,
      startAtUtc: toL3Iso(form.startAt),
      expiresAtUtc: toL3Iso(form.expiresAt),
      healthCheckPolicyId: form.healthCheckPolicyId || null,
      description: form.description.trim() || null,
      tags,
      metadata,
    }
    if (editing.value) {
      await $api(`${linkBase()}/destinations/${form.id}`, {
        method: 'PUT',
        headers: { 'If-Match': form.etag ?? '' },
        body: {
          ...body,
          clearStartAt: !form.startAt,
          clearExpiresAt: !form.expiresAt,
          clearHealthCheckPolicy: !form.healthCheckPolicyId,
          clearDescription: !form.description.trim(),
        },
      })
    }
    else {
      await $api(`${linkBase()}/destinations`, { method: 'POST', body })
    }
    dialogOpen.value = false
    showNotice(t('links.l3.destinations.saved'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

async function toggleEnabled(destination: LinkL3Destination) {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`${linkBase()}/destinations/${destination.id}`, {
      method: 'PUT',
      headers: { 'If-Match': destination.etag ?? '' },
      body: { isEnabled: !destination.isEnabled },
    })
    showNotice(t('links.l3.destinations.updated'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

async function removeDestination(destination: LinkL3Destination) {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`${linkBase()}/destinations/${destination.id}`, {
      method: 'DELETE',
      headers: { 'If-Match': destination.etag ?? '' },
    })
    showNotice(t('links.l3.destinations.deleted'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

async function savePolicy() {
  if (!policy.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`${linkBase()}/routing-policy`, {
      method: 'PUT',
      headers: { 'If-Match': policy.value.etag ?? '' },
      body: {
        algorithm: policyForm.algorithm,
        healthAware: policyForm.healthAware,
        requireHealthy: policyForm.requireHealthy,
        clearManualDestination: !policyForm.manualDestinationId,
        manualDestinationId: policyForm.manualDestinationId || null,
      },
    })
    showNotice(t('links.l3.destinations.policySaved'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

function statusColor(status?: string | null) {
  if (status === 'Healthy') return 'success'
  if (status === 'Degraded') return 'warning'
  if (status === 'Unhealthy') return 'error'
  return 'default'
}

watch(environmentId, loadData)
watch(selectedLinkId, () => { if (!loadingData.value) loadData() })
whenReady(loadData)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l3.destinations.title')" :subtitle="t('links.l3.destinations.subtitle')" :loading="loadingData">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="loadData">{{ t('links.l3.common.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="destinations-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !routingEnabled" type="info" variant="tonal" class="mb-3" data-testid="routing-disabled">
      {{ t('links.l3.common.disabled') }}
    </VAlert>
    <VAlert v-if="linkCaps.loaded && routingEnabled && !canView" type="warning" variant="tonal" class="mb-3">
      {{ t('links.l3.common.forbidden') }}
    </VAlert>

    <template v-if="canView && routingEnabled">
      <VRow class="mb-2">
        <VCol cols="12" md="6">
          <VSelect v-model="selectedLinkId" :items="linkItems" :label="t('links.l3.common.selectLink')" data-testid="destinations-link-select" />
        </VCol>
        <VCol cols="12" md="6" class="d-flex align-center justify-md-end ga-2">
          <VBtn color="primary" prepend-icon="ri-add-line" :disabled="!canManage || !selectedLinkId" data-testid="destination-create" @click="openCreate">
            {{ t('links.l3.destinations.add') }}
          </VBtn>
        </VCol>
      </VRow>

      <TaraPageCard :title="t('links.l3.destinations.policyTitle')" class="mb-4">
        <VRow>
          <VCol cols="12" md="4">
            <VSelect v-model="policyForm.algorithm" :items="linkL3Algorithms" :label="t('links.l3.destinations.algorithm')" :disabled="!canManage" data-testid="policy-algorithm" />
          </VCol>
          <VCol cols="12" md="4">
            <VSelect v-model="policyForm.manualDestinationId" :items="destinationItems" :label="t('links.l3.destinations.manualDestination')" clearable :disabled="!canManage" />
          </VCol>
          <VCol cols="12" md="4" class="d-flex flex-wrap align-center ga-4">
            <VSwitch v-model="policyForm.healthAware" :label="t('links.l3.destinations.healthAware')" :disabled="!canManage" data-testid="policy-health-aware" />
            <VSwitch v-model="policyForm.requireHealthy" :label="t('links.l3.destinations.requireHealthy')" :disabled="!canManage" data-testid="policy-require-healthy" />
          </VCol>
          <VCol cols="12" class="d-flex ga-2">
            <VBtn color="primary" :loading="busy" :disabled="!canManage || !policy" data-testid="policy-save" @click="savePolicy">{{ t('links.l3.common.save') }}</VBtn>
          </VCol>
        </VRow>
      </TaraPageCard>

      <div class="d-flex align-center justify-space-between mb-2">
        <h3 class="text-subtitle-1 font-weight-medium">{{ t('links.l3.destinations.listTitle') }}</h3>
        <VChip variant="tonal">{{ destinations.length }}</VChip>
      </div>
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="destinations-table">
          <thead>
            <tr>
              <th scope="col">{{ t('links.l3.destinations.name') }}</th>
              <th scope="col">{{ t('links.l3.destinations.targetUrl') }}</th>
              <th scope="col">{{ t('links.l3.destinations.priority') }}</th>
              <th scope="col">{{ t('links.l3.destinations.weight') }}</th>
              <th scope="col">{{ t('links.l3.destinations.flags') }}</th>
              <th scope="col">{{ t('links.l3.destinations.schedule') }}</th>
              <th scope="col">{{ t('links.l3.destinations.health') }}</th>
              <th scope="col" />
            </tr>
          </thead>
          <tbody>
            <tr v-for="destination in destinations" :key="destination.id" :data-testid="`destination-row-${destination.name}`">
              <td>
                <div class="font-weight-medium">{{ destination.name }}</div>
                <VChip v-if="destination.isDefault" size="x-small" color="primary" variant="tonal">{{ t('links.l3.destinations.default') }}</VChip>
                <VChip v-if="destination.isFallback" size="x-small" color="warning" variant="tonal" class="ms-1">{{ t('links.l3.destinations.fallback') }}</VChip>
              </td>
              <td dir="ltr" class="text-truncate" style="max-width: 240px">{{ destination.targetUrl }}</td>
              <td>{{ destination.priority }}</td>
              <td>{{ destination.weight }}</td>
              <td>
                <VChip size="small" :color="destination.isEnabled ? 'success' : 'default'" variant="tonal">
                  {{ destination.isEnabled ? t('links.l3.common.enabled') : t('links.l3.common.disabledState') }}
                </VChip>
              </td>
              <td class="text-caption">
                <div>{{ destination.startAtUtc ? formatL3Date(destination.startAtUtc) : t('links.l3.common.always') }}</div>
                <div>{{ destination.expiresAtUtc ? formatL3Date(destination.expiresAtUtc) : t('links.l3.common.noExpiry') }}</div>
              </td>
              <td><VChip size="small" :color="statusColor(destination.healthStatus)" variant="tonal">{{ destination.healthStatus ?? 'Unknown' }}</VChip></td>
              <td class="text-end text-no-wrap">
                <VBtn size="small" variant="text" :disabled="!canManage" data-testid="destination-edit" @click="openEdit(destination)">{{ t('links.l3.common.edit') }}</VBtn>
                <VBtn size="small" variant="text" :loading="busy" :disabled="!canManage" @click="toggleEnabled(destination)">
                  {{ destination.isEnabled ? t('links.l3.common.disable') : t('links.l3.common.enable') }}
                </VBtn>
                <VBtn size="small" variant="text" color="error" :disabled="!canManage" @click="removeDestination(destination)">{{ t('links.l3.common.delete') }}</VBtn>
              </td>
            </tr>
            <tr v-if="!destinations.length">
              <td colspan="8" class="text-center text-medium-emphasis">{{ t('links.l3.destinations.empty') }}</td>
            </tr>
          </tbody>
        </VTable>
      </div>
    </template>
  </TaraPageCard>

  <VDialog v-model="dialogOpen" max-width="720">
    <VCard :title="editing ? t('links.l3.destinations.editTitle') : t('links.l3.destinations.addTitle')">
      <VCardText>
        <VRow>
          <VCol cols="12" md="6"><VTextField v-model="form.name" :label="t('links.l3.destinations.name')" data-testid="destination-name" /></VCol>
          <VCol cols="12" md="6"><VTextField v-model="form.targetUrl" :label="t('links.l3.destinations.targetUrl')" dir="ltr" data-testid="destination-url" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="form.priority" type="number" :label="t('links.l3.destinations.priority')" data-testid="destination-priority" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="form.weight" type="number" :label="t('links.l3.destinations.weight')" data-testid="destination-weight" /></VCol>
          <VCol cols="12" md="6">
            <VSelect v-model="form.healthCheckPolicyId" :items="healthPolicyItems" :label="t('links.l3.destinations.healthPolicy')" clearable />
          </VCol>
          <VCol cols="12" md="6"><TaraDatePicker v-model="form.startAt" type="datetime-local" :label="t('links.l3.destinations.startAt')" /></VCol>
          <VCol cols="12" md="6"><TaraDatePicker v-model="form.expiresAt" type="datetime-local" :label="t('links.l3.destinations.expiresAt')" /></VCol>
          <VCol cols="12" md="6"><VTextField v-model="form.tags" :label="t('links.l3.destinations.tags')" /></VCol>
          <VCol cols="12" md="6"><VTextField v-model="form.description" :label="t('links.l3.destinations.description')" /></VCol>
          <VCol cols="12"><VTextField v-model="form.metadata" :label="t('links.l3.destinations.metadata')" :hint="t('links.l3.destinations.metadataHint')" persistent-hint dir="ltr" /></VCol>
          <VCol cols="12" class="d-flex flex-wrap ga-4">
            <VSwitch v-model="form.isEnabled" :label="t('links.l3.common.enabled')" />
            <VSwitch v-model="form.isDefault" :label="t('links.l3.destinations.default')" />
            <VSwitch v-model="form.isFallback" :label="t('links.l3.destinations.fallback')" data-testid="destination-fallback" />
          </VCol>
        </VRow>
      </VCardText>
      <VCardActions>
        <VSpacer />
        <VBtn variant="text" @click="dialogOpen = false">{{ t('links.l3.common.cancel') }}</VBtn>
        <VBtn color="primary" :loading="busy" data-testid="destination-save" @click="saveDestination">{{ t('links.l3.common.save') }}</VBtn>
      </VCardActions>
    </VCard>
  </VDialog>
</template>
