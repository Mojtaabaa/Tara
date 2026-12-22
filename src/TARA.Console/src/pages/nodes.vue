<script setup lang="ts">
import { TARA_DEV_ENVIRONMENT_ID } from '@/constants/tara'
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const auth = useAuthStore()

interface NodeListItem {
  id: string
  name: string
  appliedVersion: number
  lastSeenUtc: string | null
  state: string
}

interface HealthSummary {
  status: string
  stale: boolean
  observedUtc: string
  destinations: Array<{ clusterId: string; destinationId: string; status: string }>
}

const environmentId = TARA_DEV_ENVIRONMENT_ID
const nodes = ref<NodeListItem[]>([])
const health = ref<HealthSummary | null>(null)
const loading = ref(false)
const error = ref<string | null>(null)

const registerOpen = ref(false)
const registerName = ref('')

const headers = computed(() => ([
  { title: t('nodes.name'), key: 'name' },
  { title: 'ID', key: 'id' },
  { title: t('nodes.appliedVersion'), key: 'appliedVersion' },
  { title: t('nodes.state'), key: 'state' },
  { title: t('nodes.lastSeen'), key: 'lastSeenUtc' },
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
  loading.value = true
  error.value = null
  try {
    const [nodeList, summary] = await Promise.all([
      $api<NodeListItem[]>(`/environments/${environmentId}/nodes`),
      $api<HealthSummary>(`/environments/${environmentId}/health`),
    ])
    nodes.value = nodeList
    health.value = summary
  }
  catch (e) {
    error.value = e instanceof Error ? e.message : String(e)
  }
  finally {
    loading.value = false
  }
}

async function registerNode() {
  const name = registerName.value.trim()
  if (!name)
    return
  await $api(`/environments/${environmentId}/nodes`, {
    method: 'POST',
    body: { name },
  })
  registerOpen.value = false
  registerName.value = ''
  await load()
}

onMounted(load)
</script>

<template>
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
        <VBtn
          variant="tonal"
          :loading="loading"
          @click="load"
        >
          {{ t('nodes.refresh') }}
        </VBtn>
        <VBtn
          v-if="auth.isAdmin"
          color="primary"
          @click="registerOpen = true"
        >
          {{ t('nodes.register') }}
        </VBtn>
      </VCol>
    </VRow>

    <VAlert
      v-if="error"
      type="error"
      class="mb-4"
      closable
      @click:close="error = null"
    >
      {{ error }}
    </VAlert>

    <VRow v-if="health" class="mb-4">
      <VCol cols="12" md="4">
        <VCard>
          <VCardText>
            <div class="text-body-2 text-medium-emphasis">
              {{ t('nodes.runtimeStatus') }}
            </div>
            <VChip :color="healthColor(health.status)" class="mt-2" label>
              {{ health.status }}
            </VChip>
            <VChip v-if="health.stale" color="warning" class="mt-2 ms-2" label size="small">
              {{ t('nodes.stale') }}
            </VChip>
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
        <VDataTable
          :headers="destinationHeaders"
          :items="health.destinations"
          density="compact"
          item-value="destinationId"
          class="text-no-wrap"
        >
          <template #item.status="{ item }">
            <VChip :color="healthColor(item.status)" size="small" label>
              {{ item.status }}
            </VChip>
          </template>
        </VDataTable>
      </VCardText>
    </VCard>

    <VDataTable
      :headers="headers"
      :items="nodes"
      :loading="loading"
      item-value="id"
      class="text-no-wrap"
    >
      <template #item.id="{ item }">
        <span class="text-caption font-weight-medium">{{ item.id }}</span>
      </template>
      <template #item.state="{ item }">
        <VChip :color="stateColor(item.state)" size="small" label>
          {{ item.state }}
        </VChip>
      </template>
      <template #item.lastSeenUtc="{ item }">
        <span v-if="item.lastSeenUtc">{{ new Date(item.lastSeenUtc).toLocaleString() }}</span>
        <span v-else class="text-medium-emphasis">—</span>
      </template>
    </VDataTable>

    <VDialog v-model="registerOpen" max-width="480">
      <VCard :title="t('nodes.register')">
        <VCardText>
          <VTextField
            v-model="registerName"
            :label="t('nodes.name')"
            autofocus
            @keyup.enter="registerNode"
          />
        </VCardText>
        <VCardActions>
          <VSpacer />
          <VBtn variant="text" @click="registerOpen = false">
            {{ t('nodes.cancel') }}
          </VBtn>
          <VBtn color="primary" @click="registerNode">
            {{ t('nodes.save') }}
          </VBtn>
        </VCardActions>
      </VCard>
    </VDialog>
  </div>
</template>