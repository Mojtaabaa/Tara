<script setup lang="ts">
import { TARA_DEV_ENVIRONMENT_ID } from '@/constants/tara'
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const auth = useAuthStore()
const environmentId = TARA_DEV_ENVIRONMENT_ID

interface ReleasePolicy {
  id: string
  routeId: string
  canaryClusterId: string
  canaryWeightPercent: number
}

const policies = ref<ReleasePolicy[]>([])
const routeId = ref('path-service-b')
const canaryClusterId = ref('cluster-api-b-canary')
const weight = ref(10)
const message = ref('')

async function load() {
  policies.value = await $fetch(`/api/v1/environments/${environmentId}/releases`)
}

async function save() {
  if (!auth.isAdmin) return
  await $fetch(`/api/v1/environments/${environmentId}/releases`, {
    method: 'PUT',
    body: { routeId: routeId.value, canaryClusterId: canaryClusterId.value, canaryWeightPercent: weight.value },
  })
  message.value = t('releases.saved')
  await load()
}

async function rollback(route: string) {
  if (!auth.isAdmin) return
  const res = await $fetch<{ publishedVersion?: number }>(`/api/v1/environments/${environmentId}/releases/${route}/rollback`, { method: 'POST' })
  message.value = res.publishedVersion
    ? `${t('releases.rolledBack')} (v${res.publishedVersion})`
    : t('releases.rolledBack')
  await load()
}

onMounted(load)
</script>

<template>
  <div>
    <h1 class="text-h4 mb-4">
      {{ t('releases.title') }}
    </h1>
    <VAlert v-if="message" type="success" class="mb-4">
      {{ message }}
    </VAlert>
    <VCard v-if="auth.isAdmin" class="mb-4 pa-4">
      <VTextField v-model="routeId" :label="t('releases.routeId')" class="mb-2" />
      <VTextField v-model="canaryClusterId" :label="t('releases.canaryCluster')" class="mb-2" />
      <VSlider v-model="weight" :min="0" :max="100" :label="t('releases.weight')" />
      <VBtn color="primary" @click="save">
        {{ t('releases.save') }}
      </VBtn>
    </VCard>
    <VTable>
      <thead>
        <tr>
          <th>{{ t('releases.routeId') }}</th>
          <th>{{ t('releases.weight') }}</th>
          <th />
        </tr>
      </thead>
      <tbody>
        <tr v-for="p in policies" :key="p.id">
          <td>{{ p.routeId }}</td>
          <td>{{ p.canaryWeightPercent }}%</td>
          <td>
            <VBtn v-if="auth.isAdmin" size="small" @click="rollback(p.routeId)">
              {{ t('releases.rollback') }}
            </VBtn>
          </td>
        </tr>
      </tbody>
    </VTable>
  </div>
</template>