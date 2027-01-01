<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'

import { parseApiError } from '@/utils/parseApiError'
import { dataTableItem } from '@/utils/dataTableItem'
import { useTaraFieldRules } from '@/composables/useTaraFieldRules'
import type { VForm } from 'vuetify/components/VForm'

const { t } = useI18n()
const { formatDateTime } = useTaraLocaleFormat()
const { required, maxLength, thumbprintOptional, validateForm, TARA_LIMITS } = useTaraFieldRules()
const registerFormRef = ref<VForm | null>(null)
const certFormRef = ref<VForm | null>(null)
const nodeNameRules = [required, maxLength(TARA_LIMITS.nodeName)]
const auth = useAuthStore()

interface NodeListItem {
  id: string
  name: string
  appliedVersion: number
  lastSeenUtc: string | null
  state: string
  clientCertificateThumbprint: string | null
}

interface HealthSummary {
  status: string
  stale: boolean
  observedUtc: string
  destinations: Array<{ clusterId: string; destinationId: string; status: string }>
}

const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()
const { mobile: tableMobile } = useTaraResponsiveTable()
const nodes = ref<NodeListItem[]>([])
const health = ref<HealthSummary | null>(null)
const loading = ref(false)
const registering = ref(false)
const savingCert = ref(false)
const error = ref<string | null>(null)

const registerOpen = ref(false)
const registerName = ref('')

const certOpen = ref(false)
const certNode = ref<NodeListItem | null>(null)
const certThumbprint = ref('')

const registeredOpen = ref(false)
const registeredNodeId = ref('')
const copySnackbar = ref(false)

const pilotGuideUrl = '/guide/tara-technical-guide.html#node-apikey'

const headers = computed(() => ([
  { title: t('nodes.name'), key: 'name' },
  { title: 'ID', key: 'id' },
  { title: t('nodes.appliedVersion'), key: 'appliedVersion' },
  { title: t('nodes.state'), key: 'state' },
  { title: t('nodes.lastSeen'), key: 'lastSeenUtc' },
  { title: t('nodes.mtlsThumbprint'), key: 'clientCertificateThumbprint' },
  { title: '', key: 'actions', sortable: false },
]))

const destinationHeaders = computed(() => ([
  { title: t('nodes.destinationCluster'), key: 'clusterId' },
  { title: t('nodes.destinationId'), key: 'destinationId' },
  { title: t('nodes.destinationStatus'), key: 'status' },
]))

function stateColor(state: string) {
  switch (state) {
    case 'Online':
      return 'success'
    case 'Degraded':
      return 'warning'
    case 'Offline':
      return 'error'
    default:
      return 'secondary'
  }
}

function nodeStateLabel(state: string) {
  const key = `nodes.states.${state}`
  const label = t(key)
  return label === key ? state : label
}

function healthStatusLabel(status: string) {
  const key = `nodes.healthStatus.${status}`
  const label = t(key)
  return label === key ? status : label
}

function healthColor(status: string) {
  switch (status) {
    case 'Healthy':
      return 'success'
    case 'Degraded':
      return 'warning'
    case 'Unhealthy':
      return 'error'
    case 'CircuitOpen':
    case 'OutlierEjected':
      return 'warning'
    default:
      return 'secondary'
  }
}

async function load() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    const [nodeList, summary] = await Promise.all([
      $api<NodeListItem[]>(`/environments/${environmentId.value}/nodes`),
      $api<HealthSummary>(`/environments/${environmentId.value}/health`),
    ])
    nodes.value = nodeList
    health.value = summary
  }
  catch (e) {
    error.value = parseApiError(e)
  }
  finally {
    loading.value = false
  }
}

function openCertDialog(node: NodeListItem) {
  certNode.value = node
  certThumbprint.value = node.clientCertificateThumbprint ?? ''
  certOpen.value = true
}

async function saveCertThumbprint() {
  if (!certNode.value)
    return
  if (!(await validateForm(certFormRef.value)))
    return
  savingCert.value = true
  try {
    const raw = certThumbprint.value.trim()
    await $api(`/environments/${environmentId.value}/nodes/${certNode.value.id}/client-certificate`, {
      method: 'PUT',
      body: { thumbprint: raw.length ? raw : null },
    })
    certOpen.value = false
    certNode.value = null
    await load()
  }
  finally {
    savingCert.value = false
  }
}

async function copyNodeId(id: string) {
  try {
    await navigator.clipboard.writeText(id)
    copySnackbar.value = true
  }
  catch {
    copySnackbar.value = false
  }
}

async function registerNode() {
  if (!(await validateForm(registerFormRef.value)))
    return
  const name = registerName.value.trim()
  registering.value = true
  try {
    const created = await $api<{ id: string; name: string }>(`/environments/${environmentId.value}/nodes`, {
      method: 'POST',
      body: { name },
    })
    registerOpen.value = false
    registerName.value = ''
    registeredNodeId.value = created.id
    registeredOpen.value = true
    await load()
  }
  finally {
    registering.value = false
  }
}

whenReady(load)
watchEnvironment(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraConsoleHelp
    guide-anchor="#scenario-step-nodes"
    text-key="consoleHelp.nodes"
  />
  <div>
    <VRow>
      <VCol cols="12" md="8">
        <h4 class="text-h4 mb-1">
          {{ t('nodes.title') }}
        </h4>
        <p class="text-body-2 text-medium-emphasis mb-4">
          {{ t('nodes.subtitle') }}
        </p>
      </VCol>
      <VCol cols="12" md="4" class="d-flex align-center justify-end gap-2">
        <TaraActionButton
          action="refresh"
          :loading="loading"
          @click="load"
        >
          {{ t('nodes.refresh') }}
        </TaraActionButton>
        <TaraActionButton
          v-if="auth.isAdmin"
          action="add"
          @click="registerOpen = true"
        >
          {{ t('nodes.register') }}
        </TaraActionButton>
      </VCol>
    </VRow>

    <VAlert
      type="info"
      variant="tonal"
      class="mb-4"
      :title="t('nodes.pilotGuide')"
    >
      <p class="mb-2">
        {{ t('nodes.pilotHint') }}
      </p>
      <TaraActionButton
        variant="outlined"
        size="small"
        no-icon
        :href="pilotGuideUrl"
        target="_blank"
        rel="noopener"
      >
        {{ t('nodes.pilotGuide') }}
      </TaraActionButton>
    </VAlert>

    <TaraErrorState
      v-if="error"
      :message="error"
      compact
      class="mb-4"
      @retry="load"
    />

    <VRow v-if="health" class="mb-4">
      <VCol cols="12" md="4">
        <VCard>
          <VCardText>
            <div class="text-body-2 text-medium-emphasis">
              {{ t('nodes.runtimeStatus') }}
            </div>
            <TaraStatusBadge
              :status="health.status"
              :label="healthStatusLabel(health.status)"
              class="mt-2"
            />
            <VChip
              v-if="health.stale"
              color="warning"
              class="mt-2 ms-2"
              label
              size="small"
            >
              {{ t('nodes.stale') }}
            </VChip>
            <p
              v-if="health.status === 'Unknown'"
              class="text-caption text-medium-emphasis mt-3 mb-0"
            >
              {{ t('nodes.runtimeUnknownHint') }}
            </p>
          </VCardText>
        </VCard>
      </VCol>
    </VRow>

    <VCard v-if="health" class="mb-4">
      <VCardText>
        <div class="text-body-2 text-medium-emphasis mb-2">
          {{ t('nodes.destinationInventory') }}
        </div>
        <div class="text-caption text-medium-emphasis mb-3">
          {{ t('nodes.destinationHint') }}
        </div>
        <VAlert
          v-if="health.destinations.some(d => d.status === 'Unknown')"
          type="info"
          variant="tonal"
          density="compact"
          class="mb-3"
        >
          {{ t('nodes.destinationUnknownHint') }}
        </VAlert>
        <TaraDataTable
          :headers="destinationHeaders"
          :items="health.destinations"
          :mobile="tableMobile"
          density="compact"
          item-value="destinationId"
          class="text-no-wrap"
          :empty-title="t('nodes.destinationInventory')"
        >
          <template #item.status="{ item }">
            <TaraStatusBadge
              :status="dataTableItem(item).status"
              :label="healthStatusLabel(dataTableItem(item).status)"
            />
          </template>
        </TaraDataTable>
      </VCardText>
    </VCard>

    <TaraDataTable
      :headers="headers"
      :items="nodes"
      :loading="loading"
      :mobile="tableMobile"
      item-value="id"
      class="text-no-wrap"
      :empty-title="t('nodes.empty')"
      empty-icon="ri-radar-line"
    >
      <template #item.id="{ item: row }">
        <div class="d-flex align-center gap-1 flex-wrap">
          <span class="text-caption font-weight-medium">{{ dataTableItem(row).id }}</span>
          <TaraActionButton
            action="copy"
            size="x-small"
            variant="text"
            no-icon
            @click.stop="copyNodeId(dataTableItem(row).id)"
          >
            {{ t('nodes.copyId') }}
          </TaraActionButton>
        </div>
      </template>
      <template #item.state="{ item: row }">
        <TaraStatusBadge
          :status="dataTableItem(row).state"
          :label="nodeStateLabel(dataTableItem(row).state)"
        />
      </template>
      <template #item.lastSeenUtc="{ item: row }">
        <span v-if="dataTableItem(row).lastSeenUtc">{{ formatDateTime(dataTableItem(row).lastSeenUtc!) }}</span>
        <span v-else class="text-medium-emphasis">—</span>
      </template>
      <template #item.clientCertificateThumbprint="{ item: row }">
        <span v-if="dataTableItem(row).clientCertificateThumbprint" class="text-caption font-weight-medium">{{ dataTableItem(row).clientCertificateThumbprint }}</span>
        <span v-else class="text-medium-emphasis">—</span>
      </template>
      <template #item.actions="{ item: row }">
        <TaraActionButton
          v-if="auth.isAdmin"
          variant="text"
          size="small"
          no-icon
          @click.stop="openCertDialog(dataTableItem(row))"
        >
          {{ t('nodes.mtls') }}
        </TaraActionButton>
      </template>
    </TaraDataTable>

    <TaraDialog v-model="registerOpen" :max-width="480" :persistent="registering">
      <VCard :title="t('nodes.register')">
        <VCardText>
          <VForm
            ref="registerFormRef"
            @submit.prevent="registerNode"
          >
            <VTextField
              v-model="registerName"
              autofocus
              hide-details="auto"
              :rules="nodeNameRules"
              :maxlength="TARA_LIMITS.nodeName"
              @keyup.enter="registerNode"
            >
            <template #label>
              <TaraFieldLabel
                :label="t('nodes.name')"
                hint-key="nodes.fieldHints.name"
              />
            </template>
          </VTextField>
          </VForm>
        </VCardText>
        <TaraDialogActions>
          <TaraBtnCancel :disabled="registering" @click="registerOpen = false">
            {{ t('nodes.cancel') }}
          </TaraBtnCancel>
          <TaraBtnSave :loading="registering" @click="registerNode">
            {{ t('nodes.save') }}
          </TaraBtnSave>
        </TaraDialogActions>
      </VCard>
    </TaraDialog>

    <VSnackbar v-model="copySnackbar" location="bottom" :timeout="2500">
      {{ t('nodes.copied') }}
    </VSnackbar>

    <TaraDialog
      v-model="registeredOpen"
      :max-width="520"
      :adaptive-fullscreen="false"
    >
      <VCard :title="t('nodes.registeredTitle')">
        <VCardText>
          <p class="text-body-2 mb-3">
            {{ t('nodes.registeredBody') }}
          </p>
          <VTextField
            :model-value="registeredNodeId"
            readonly
            density="compact"
            class="font-weight-medium"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('nodes.nodeId')"
                hint-key="nodes.fieldHints.nodeId"
              />
            </template>
          </VTextField>
        </VCardText>
        <TaraDialogActions>
          <TaraBtnCancel
            :href="pilotGuideUrl"
            target="_blank"
            rel="noopener"
          >
            {{ t('nodes.pilotGuide') }}
          </TaraBtnCancel>
          <TaraBtnTonal @click="copyNodeId(registeredNodeId)">
            {{ t('nodes.copyId') }}
          </TaraBtnTonal>
          <TaraBtnSave @click="registeredOpen = false">
            {{ t('nodes.save') }}
          </TaraBtnSave>
        </TaraDialogActions>
      </VCard>
    </TaraDialog>

    <TaraDialog v-model="certOpen" :max-width="560" :persistent="savingCert">
      <VCard :title="t('nodes.mtlsTitle')">
        <VCardText>
          <p class="text-body-2 text-medium-emphasis mb-3">
            {{ t('nodes.mtlsHint') }}
          </p>
          <VForm
            ref="certFormRef"
            @submit.prevent="saveCertThumbprint"
          >
            <VTextField
              v-model="certThumbprint"
              placeholder="A1B2C3D4E5F6..."
              autofocus
              hide-details="auto"
              :rules="thumbprintOptional"
              :maxlength="TARA_LIMITS.thumbprintHex"
              @keyup.enter="saveCertThumbprint"
            >
            <template #label>
              <TaraFieldLabel
                :label="t('nodes.mtlsThumbprint')"
                hint-key="nodes.fieldHints.mtlsThumbprint"
              />
            </template>
          </VTextField>
          </VForm>
        </VCardText>
        <TaraDialogActions>
          <TaraBtnCancel :disabled="savingCert" @click="certOpen = false">
            {{ t('nodes.cancel') }}
          </TaraBtnCancel>
          <TaraBtnSave :loading="savingCert" @click="saveCertThumbprint">
            {{ t('nodes.save') }}
          </TaraBtnSave>
        </TaraDialogActions>
      </VCard>
    </TaraDialog>
  </div>
</template>