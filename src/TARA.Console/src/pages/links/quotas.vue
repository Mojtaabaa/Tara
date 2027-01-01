<script setup lang="ts">
import { useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, environmentId, whenReady, watchEnvironment, error, canTenantManage, enterprise, feature, envBase, init, handleError } = useLinkL4Base()
const usage = ref<any>(null)
const dashboard = ref<any>(null)
const policies = ref<any[]>([])
const quotasEnabled = feature('enterprisePolicies')

async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => {
      if (!quotasEnabled.value) return
      usage.value = await $api(`${envBase.value}/link-enterprise-policies/usage`).catch(() => null)
      dashboard.value = await $api(`${envBase.value}/link-enterprise/dashboard`).catch(() => null)
      policies.value = await $api(`${envBase.value}/link-enterprise-policies`).catch(() => [])
    })
  }
  catch (e) { handleError(e) }
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.quotas.title')" :subtitle="t('links.l4.quotas.subtitle')" :loading="loading">
    <template #actions><VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l4.common.refresh') }}</VBtn></template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !quotasEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-quotas-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canTenantManage" type="warning" variant="tonal" class="mb-3" data-testid="l4-quotas-forbidden">{{ t('links.l4.common.forbidden') }}</VAlert>
    <template v-if="canTenantManage && enterprise && quotasEnabled">
      <VRow v-if="usage">
        <VCol v-for="(value, key) in usage.utilization" :key="key" cols="6" md="3">
          <VCard variant="tonal" class="pa-3 h-100">
            <div class="text-caption">{{ key }}</div>
            <div class="text-h6" :data-testid="`l4-quota-${key}`">{{ value }}</div>
          </VCard>
        </VCol>
      </VRow>
      <TaraPageCard v-if="dashboard" class="mt-4" :title="t('links.l4.dashboard.quotaUtilization')">
        <div class="tara-table-responsive">
          <VTable density="compact" data-testid="l4-quotas-table">
            <thead><tr><th scope="col">{{ t('links.l4.common.scope') }}</th><th scope="col">{{ t('links.l4.dashboard.links') }}</th><th scope="col">{{ t('links.l4.policies.maxActive') }}</th><th scope="col">{{ t('links.l4.dashboard.consumers') }}</th><th scope="col">{{ t('links.l4.dashboard.webhooks') }}</th><th scope="col">{{ t('links.l4.dashboard.apiRequests') }}</th></tr></thead>
            <tbody>
              <tr v-for="row in dashboard.quotaUtilization" :key="row.scopeName">
                <td>{{ row.scopeName }}</td><td>{{ row.activeLinks }}</td><td>{{ row.maxActiveLinks ?? '∞' }}</td>
                <td>{{ row.apiConsumers }}</td><td>{{ row.webhooks }} / {{ row.maxWebhooks ?? '∞' }}</td><td>{{ row.apiRequestsLast24h }}</td>
              </tr>
            </tbody>
          </VTable>
        </div>
      </TaraPageCard>
      <TaraPageCard class="mt-4" :title="t('links.l4.quotas.policiesTitle')">
        <div class="tara-table-responsive">
          <VTable density="compact" data-testid="l4-quotas-policies-table">
            <thead><tr><th scope="col">{{ t('links.l4.common.name') }}</th><th scope="col">{{ t('links.l4.common.scope') }}</th><th scope="col">{{ t('links.l4.policies.maxActive') }}</th><th scope="col">{{ t('links.l4.policies.maxLinksPerMinute') }}</th><th scope="col">{{ t('links.l4.policies.apiPerMinute') }}</th><th scope="col">{{ t('links.l4.policies.qrPerMonth') }}</th><th scope="col">{{ t('links.l4.policies.exportsPerMonth') }}</th></tr></thead>
            <tbody><tr v-for="row in policies" :key="row.id"><td>{{ row.name ?? '—' }}</td><td>{{ row.tenantId ?? t('links.l4.common.environment') }}</td><td>{{ row.maxActiveLinks ?? '∞' }}</td><td>{{ row.maxLinksPerMinute ?? '∞' }}</td><td>{{ row.apiRequestsPerMinute ?? '∞' }}</td><td>{{ row.qrGenerationsPerMonth ?? '∞' }}</td><td>{{ row.analyticsExportsPerMonth ?? '∞' }}</td></tr></tbody>
          </VTable>
        </div>
      </TaraPageCard>
    </template>
  </TaraPageCard>
</template>
