<script setup lang="ts">
import { TARA_DEV_ENVIRONMENT_ID } from '@/constants/tara'
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const auth = useAuthStore()

interface DestinationDto {
  id: string
  address: string
  weight: number
  enabled: boolean
  draining?: boolean
}

interface ClusterDto {
  id: string
  policy: string
  health: Record<string, unknown>
  destinations: DestinationDto[]
}

const policyOptions = [
  'RoundRobin',
  'LeastRequests',
  'Random',
  'PowerOfTwoChoices',
  'WeightedRoundRobin',
  'IpHash',
  'ConsistentHash',
  'WeightedLeastRequests',
  'FirstAlphabetical',
]

const environmentId = TARA_DEV_ENVIRONMENT_ID
const clusters = ref<ClusterDto[]>([])
const loading = ref(false)
const error = ref<string | null>(null)

const dialogOpen = ref(false)
const dialogMode = ref<'create' | 'edit'>('create')
const formId = ref('')
const formPolicy = ref('RoundRobin')
const formSessionAffinity = ref(false)
const formDestinations = ref<DestinationDto[]>([
  { id: 'd1', address: 'http://127.0.0.1:5101/', weight: 100, enabled: true },
])

const deleteDialog = ref(false)
const clusterToDelete = ref<string | null>(null)

const headers = computed(() => ([
  { title: 'ID', key: 'id' },
  { title: t('clusters.policy'), key: 'policy' },
  { title: t('clusters.destinations'), key: 'destinations' },
  { title: '', key: 'actions', sortable: false, width: 120 },
]))

function resetForm() {
  formId.value = ''
  formPolicy.value = 'RoundRobin'
  formSessionAffinity.value = false
  formDestinations.value = [
    { id: 'd1', address: 'http://127.0.0.1:5101/', weight: 100, enabled: true },
  ]
}

function openCreate() {
  dialogMode.value = 'create'
  resetForm()
  dialogOpen.value = true
}

function openEdit(cluster: ClusterDto) {
  dialogMode.value = 'edit'
  formId.value = cluster.id
  formPolicy.value = cluster.policy
  formSessionAffinity.value = (cluster as { sessionAffinityEnabled?: boolean }).sessionAffinityEnabled ?? false
  formDestinations.value = cluster.destinations.map(d => ({ ...d }))
  dialogOpen.value = true
}

function addDestinationRow() {
  formDestinations.value.push({
    id: `d${formDestinations.value.length + 1}`,
    address: 'http://127.0.0.1:5101/',
    weight: 100,
    enabled: true,
  })
}

function removeDestinationRow(index: number) {
  if (formDestinations.value.length <= 1)
    return
  formDestinations.value.splice(index, 1)
}

async function loadClusters() {
  loading.value = true
  error.value = null
  try {
    clusters.value = await $api<ClusterDto[]>(
      `/environments/${environmentId}/clusters`,
    )
  }
  catch (e) {
    error.value = String(e)
  }
  finally {
    loading.value = false
  }
}

async function saveCluster() {
  if (!auth.isAdmin)
    return
  loading.value = true
  error.value = null
  try {
    if (dialogMode.value === 'create') {
      await $api(`/environments/${environmentId}/clusters`, {
        method: 'POST',
        body: {
          id: formId.value,
          policy: formPolicy.value,
          destinations: formDestinations.value,
          sessionAffinityEnabled: formSessionAffinity.value,
        },
      })
    }
    else {
      await $api(`/environments/${environmentId}/clusters/${encodeURIComponent(formId.value)}`, {
        method: 'PUT',
        body: {
          policy: formPolicy.value,
          destinations: formDestinations.value,
          sessionAffinityEnabled: formSessionAffinity.value,
        },
      })
    }
    dialogOpen.value = false
    await loadClusters()
  }
  catch (e) {
    error.value = String(e)
  }
  finally {
    loading.value = false
  }
}

function confirmDelete(clusterId: string) {
  clusterToDelete.value = clusterId
  deleteDialog.value = true
}

async function deleteCluster() {
  if (!auth.isAdmin || !clusterToDelete.value)
    return
  loading.value = true
  error.value = null
  try {
    await $api(
      `/environments/${environmentId}/clusters/${encodeURIComponent(clusterToDelete.value)}`,
      { method: 'DELETE' },
    )
    deleteDialog.value = false
    clusterToDelete.value = null
    await loadClusters()
  }
  catch (e) {
    error.value = String(e)
  }
  finally {
    loading.value = false
  }
}

async function publishSnapshot() {
  if (!auth.isAdmin)
    return
  loading.value = true
  try {
    await $api(`/environments/${environmentId}/publish/snapshot`, { method: 'POST' })
    await loadClusters()
  }
  finally {
    loading.value = false
  }
}

onMounted(loadClusters)
</script>

<template>
  <VCard>
    <VCardTitle class="d-flex align-center justify-space-between flex-wrap gap-3">
      <span>{{ t('clusters.title') }}</span>
      <div class="d-flex gap-2">
        <VBtn
          v-if="auth.isAdmin"
          variant="outlined"
          @click="openCreate"
        >
          {{ t('clusters.add') }}
        </VBtn>
        <VBtn
          variant="tonal"
          :loading="loading"
          @click="loadClusters"
        >
          {{ t('clusters.refresh') }}
        </VBtn>
        <VBtn
          v-if="auth.isAdmin"
          color="primary"
          :loading="loading"
          @click="publishSnapshot"
        >
          {{ t('clusters.publish') }}
        </VBtn>
      </div>
    </VCardTitle>
    <VCardText>
      <VAlert
        v-if="error"
        type="error"
        variant="tonal"
        class="mb-4"
      >
        {{ error }}
      </VAlert>
      <VDataTable
        :headers="headers"
        :items="clusters"
        :loading="loading"
        item-value="id"
        class="text-no-wrap"
      >
        <template #item.destinations="{ item }">
          <span class="text-body-2">
            {{ item.destinations.map(d => d.id).join(', ') }}
          </span>
        </template>
        <template #item.actions="{ item }">
          <template v-if="auth.isAdmin">
            <VBtn
              size="small"
              variant="text"
              @click="openEdit(item)"
            >
              {{ t('clusters.edit') }}
            </VBtn>
            <VBtn
              size="small"
              variant="text"
              color="error"
              @click="confirmDelete(item.id)"
            >
              {{ t('clusters.delete') }}
            </VBtn>
          </template>
        </template>
        <template #no-data>
          {{ t('clusters.noData') }}
        </template>
      </VDataTable>
    </VCardText>
  </VCard>

  <VDialog
    v-model="dialogOpen"
    max-width="640"
    persistent
  >
    <VCard>
      <VCardTitle>
        {{ dialogMode === 'create' ? t('clusters.add') : t('clusters.edit') }}
      </VCardTitle>
      <VCardText>
        <VTextField
          v-model="formId"
          :label="t('clusters.clusterId')"
          :disabled="dialogMode === 'edit'"
          class="mb-3"
        />
        <VSelect
          v-model="formPolicy"
          :items="policyOptions"
          :label="t('clusters.policy')"
          class="mb-4"
        />
        <VCheckbox
          v-model="formSessionAffinity"
          :label="t('clusters.sessionAffinity')"
          class="mb-4"
        />
        <p class="text-subtitle-2 mb-2">
          {{ t('clusters.destinations') }}
        </p>
        <div
          v-for="(dest, index) in formDestinations"
          :key="index"
          class="d-flex flex-wrap gap-2 mb-2 align-center"
        >
          <VTextField
            v-model="dest.id"
            :label="t('clusters.destId')"
            density="compact"
            style="max-width: 120px;"
          />
          <VTextField
            v-model="dest.address"
            :label="t('clusters.address')"
            density="compact"
            class="flex-grow-1"
          />
          <VTextField
            v-model.number="dest.weight"
            :label="t('clusters.weight')"
            type="number"
            density="compact"
            style="max-width: 90px;"
          />
          <VCheckbox
            v-model="dest.enabled"
            :label="t('clusters.enabled')"
            density="compact"
            hide-details
          />
          <VCheckbox
            v-model="dest.draining"
            :label="t('clusters.draining')"
            density="compact"
            hide-details
          />
          <VBtn
            icon="tabler-trash"
            variant="text"
            size="small"
            :disabled="formDestinations.length <= 1"
            @click="removeDestinationRow(index)"
          />
        </div>
        <VBtn
          size="small"
          variant="tonal"
          @click="addDestinationRow"
        >
          {{ t('clusters.addDestination') }}
        </VBtn>
      </VCardText>
      <VCardActions>
        <VSpacer />
        <VBtn
          variant="text"
          @click="dialogOpen = false"
        >
          {{ t('clusters.cancel') }}
        </VBtn>
        <VBtn
          color="primary"
          :loading="loading"
          @click="saveCluster"
        >
          {{ t('clusters.save') }}
        </VBtn>
      </VCardActions>
    </VCard>
  </VDialog>

  <VDialog
    v-model="deleteDialog"
    max-width="420"
  >
    <VCard>
      <VCardTitle>{{ t('clusters.deleteConfirmTitle') }}</VCardTitle>
      <VCardText>{{ t('clusters.deleteConfirmBody', { id: clusterToDelete }) }}</VCardText>
      <VCardActions>
        <VSpacer />
        <VBtn
          variant="text"
          @click="deleteDialog = false"
        >
          {{ t('clusters.cancel') }}
        </VBtn>
        <VBtn
          color="error"
          :loading="loading"
          @click="deleteCluster"
        >
          {{ t('clusters.delete') }}
        </VBtn>
      </VCardActions>
    </VCard>
  </VDialog>
</template>