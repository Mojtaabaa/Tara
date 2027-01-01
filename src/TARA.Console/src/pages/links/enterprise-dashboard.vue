<script setup lang="ts">
import { formatL4Date, useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, environmentId, whenReady, watchEnvironment, error, notice, canView, canTenantManage, enterprise, feature, envBase, init, showNotice, handleError } = useLinkL4Base()
const dashboard = ref<any>(null)
const usage = ref<any>(null)
const busy = ref(false)
const dashboardEnabled = feature('enterpriseDashboard')

async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => {
      if (!linkCapsEnabled()) return
      dashboard.value = await $api(`${envBase.value}/link-enterprise/dashboard`)
      usage.value = await $api(`${envBase.value}/link-enterprise/usage`)
    })
  }
  catch (e) { handleError(e) }
}
function linkCapsEnabled() { return true }
async function runAutomation() {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    const result = await $api<any>(`${envBase.value}/link-enterprise/automation/run`, { method: 'POST' })
    showNotice(`${t('links.l4.dashboard.automationDone')}: expired ${result.expiredDisabled}, archived ${result.archived}, quarantined ${result.quarantined}`)
    await load()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.dashboard.title')" :subtitle="t('links.l4.dashboard.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l4.common.refresh') }}</VBtn>
      <VBtn v-if="canTenantManage && enterprise" color="primary" variant="tonal" :loading="busy" prepend-icon="ri-play-line" class="ms-2" data-testid="l4-automation-run" @click="runAutomation">{{ t('links.l4.dashboard.runAutomation') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="l4-dashboard-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !dashboardEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-dashboard-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canView" type="warning" variant="tonal" class="mb-3">{{ t('links.l4.common.forbidden') }}</VAlert>

    <template v-if="canView && enterprise && dashboardEnabled && dashboard">
      <VRow>
        <VCol v-for="card in [
          { key: 'linksTotal', label: t('links.l4.dashboard.linksTotal'), testid: 'l4-kpi-links' },
          { key: 'linksActive', label: t('links.l4.dashboard.linksActive'), testid: 'l4-kpi-active' },
          { key: 'applications', label: t('links.l4.dashboard.applications'), testid: 'l4-kpi-apps' },
          { key: 'apiConsumers', label: t('links.l4.dashboard.apiConsumers'), testid: 'l4-kpi-consumers' },
          { key: 'redirectTrafficLast30d', label: t('links.l4.dashboard.traffic30d'), testid: 'l4-kpi-traffic' },
          { key: 'campaignsActive', label: t('links.l4.dashboard.campaignsActive'), testid: 'l4-kpi-campaigns' },
          { key: 'goalConversionsLast30d', label: t('links.l4.dashboard.conversions30d'), testid: 'l4-kpi-conversions' },
          { key: 'unhealthyDestinations', label: t('links.l4.dashboard.unhealthy'), testid: 'l4-kpi-unhealthy' },
          { key: 'failedWebhooks', label: t('links.l4.dashboard.failedWebhooks'), testid: 'l4-kpi-webhooks' },
          { key: 'notificationFailures', label: t('links.l4.dashboard.notificationFailures'), testid: 'l4-kpi-notifications' },
          { key: 'activeScheduledReports', label: t('links.l4.dashboard.activeReports'), testid: 'l4-kpi-reports' },
          { key: 'analyticsEventsStored', label: t('links.l4.dashboard.analyticsEvents'), testid: 'l4-kpi-events' },
        ]" :key="card.key" cols="6" md="2">
          <VCard variant="tonal" class="pa-3 h-100">
            <div class="text-caption">{{ card.label }}</div>
            <div class="text-h6" :data-testid="card.testid">{{ dashboard[card.key] }}</div>
          </VCard>
        </VCol>
      </VRow>

      <VRow class="mt-2">
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l4.dashboard.quotaUtilization')">
            <div class="tara-table-responsive">
              <VTable density="compact" data-testid="l4-dashboard-quotas">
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
        </VCol>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l4.dashboard.trafficByTenant')">
            <div v-for="row in dashboard.trafficByTenant" :key="row.name" class="d-flex justify-space-between text-body-2 py-1">
              <span>{{ row.name }}</span><span>{{ row.clicks }}</span>
            </div>
            <div v-if="!dashboard.trafficByTenant.length" class="text-medium-emphasis">{{ t('links.l4.common.empty') }}</div>
            <VDivider class="my-3" />
            <div class="text-caption">{{ t('links.l4.dashboard.computedAt') }}: {{ formatL4Date(dashboard.computedUtc) }}</div>
            <div class="text-caption">{{ t('links.l4.dashboard.proxyNodes') }}: {{ dashboard.proxyNodesHealthy }}/{{ dashboard.proxyNodesTotal }} · {{ t('links.l4.dashboard.linksSensitive') }}: {{ dashboard.linksSensitive }}</div>
          </TaraPageCard>
        </VCol>
      </VRow>
      <TaraPageCard v-if="usage" class="mt-4" :title="t('links.l4.dashboard.usage')">
        <pre class="text-caption ltr" dir="ltr">{{ JSON.stringify(usage.utilization ?? {}, null, 2) }}</pre>
      </TaraPageCard>
    </template>
  </TaraPageCard>
</template>
