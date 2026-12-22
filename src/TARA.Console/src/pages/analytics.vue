<script setup lang="ts">
import { TARA_DEV_ENVIRONMENT_ID } from '@/constants/tara'

const { t } = useI18n()
const environmentId = TARA_DEV_ENVIRONMENT_ID
const summary = ref<{
  requestCount: number
  serverErrorCount: number
  availabilityPercent: number
  latencyP95Ms: number
} | null>(null)
const tenants = ref<{ tenantExternalKey: string; requestCount: number }[]>([])
const error = ref<string | null>(null)

async function load() {
  error.value = null
  try {
    summary.value = await $fetch(`/api/v1/environments/${environmentId}/analytics/summary`)
    tenants.value = await $fetch(`/api/v1/environments/${environmentId}/analytics/tenants/usage`)
  }
  catch (e: unknown) {
    error.value = e instanceof Error ? e.message : String(e)
  }
}

onMounted(load)
</script>

<template>
  <div>
    <h1 class="text-h4 mb-4">
      {{ t('analytics.title') }}
    </h1>
    <VAlert v-if="error" type="error" class="mb-4">
      {{ error }}
    </VAlert>
    <VBtn class="mb-4" @click="load">
      {{ t('analytics.refresh') }}
    </VBtn>
    <VRow v-if="summary">
      <VCol cols="12" md="3">
        <VCard><VCardText>{{ t('analytics.requests') }}: {{ summary.requestCount }}</VCardText></VCard>
      </VCol>
      <VCol cols="12" md="3">
        <VCard><VCardText>5xx: {{ summary.serverErrorCount }}</VCardText></VCard>
      </VCol>
      <VCol cols="12" md="3">
        <VCard><VCardText>SLA %: {{ summary.availabilityPercent }}</VCardText></VCard>
      </VCol>
      <VCol cols="12" md="3">
        <VCard><VCardText>P95 ms: {{ summary.latencyP95Ms }}</VCardText></VCard>
      </VCol>
    </VRow>
    <VTable v-if="tenants.length" class="mt-4">
      <thead>
        <tr><th>{{ t('analytics.tenant') }}</th><th>{{ t('analytics.requests') }}</th></tr>
      </thead>
      <tbody>
        <tr v-for="row in tenants" :key="row.tenantExternalKey">
          <td>{{ row.tenantExternalKey }}</td>
          <td>{{ row.requestCount }}</td>
        </tr>
      </tbody>
    </VTable>
  </div>
</template>