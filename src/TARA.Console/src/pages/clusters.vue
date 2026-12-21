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
}

interface ClusterDto {
  id: string
  policy: string
  health: Record<string, unknown>
  destinations: DestinationDto[]
}

const environmentId = TARA_DEV_ENVIRONMENT_ID
const clusters = ref<ClusterDto[]>([])
const loading = ref(false)
const error = ref<string | null>(null)

const headers = computed(() => ([
  { title: 'ID', key: 'id' },
  { title: t('clusters.policy'), key: 'policy' },
  { title: t('clusters.destinations'), key: 'destinations' },
]))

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
        <template #no-data>
          {{ t('clusters.noData') }}
        </template>
      </VDataTable>
    </VCardText>
  </VCard>
</template>