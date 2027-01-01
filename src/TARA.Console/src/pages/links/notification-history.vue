<script setup lang="ts">
import { formatL4Date, useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, environmentId, whenReady, watchEnvironment, error, canIntegrations, enterprise, feature, envBase, init, handleError } = useLinkL4Base()
const notifications = ref<any[]>([])
const rules = ref<any[]>([])
const filter = reactive({ status: '', ruleId: '' })
const notificationsEnabled = feature('notifications')
const statusOptions = ['', 'Pending', 'Simulated', 'Sent', 'Retrying', 'DeadLettered']
const ruleItems = computed(() => [{ title: t('links.l4.common.all'), value: '' }, ...rules.value.map(r => ({ title: r.name, value: r.id }))])

async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => {
      if (!notificationsEnabled.value || !canIntegrations.value) return
      rules.value = await $api(`${envBase.value}/link-notification-rules`).catch(() => [])
      await loadHistory()
    })
  }
  catch (e) { handleError(e) }
}
async function loadHistory() {
  const query: Record<string, unknown> = { page: 1, pageSize: 100 }
  if (filter.status) query.status = filter.status
  if (filter.ruleId) query.ruleId = filter.ruleId
  notifications.value = await $api(`${envBase.value}/link-notifications`, { query })
}
function statusColor(status: string) {
  if (status === 'Sent') return 'success'
  if (status === 'Simulated') return 'info'
  if (status === 'DeadLettered') return 'error'
  if (status === 'Retrying') return 'warning'
  return 'default'
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.notifications.historyTitle')" :subtitle="t('links.l4.notifications.historySubtitle')" :loading="loading">
    <template #actions><VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l4.common.refresh') }}</VBtn></template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !notificationsEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-notification-history-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canIntegrations" type="warning" variant="tonal" class="mb-3" data-testid="l4-notification-history-forbidden">{{ t('links.l4.common.forbidden') }}</VAlert>
    <VAlert v-if="canIntegrations && enterprise && notificationsEnabled" type="info" variant="tonal" density="compact" class="mb-3">{{ t('links.l4.notifications.historyHint') }}</VAlert>

    <template v-if="canIntegrations && enterprise && notificationsEnabled">
      <VRow class="mb-2">
        <VCol cols="12" md="4"><VSelect v-model="filter.status" :items="statusOptions" :label="t('links.l4.common.status')" data-testid="l4-notification-filter-status" /></VCol>
        <VCol cols="12" md="4"><VSelect v-model="filter.ruleId" :items="ruleItems" :label="t('links.l4.notifications.rule')" /></VCol>
        <VCol cols="12" md="4" class="d-flex align-center"><VBtn color="primary" data-testid="l4-notification-filter-apply" @click="loadHistory">{{ t('links.l4.common.filter') }}</VBtn></VCol>
      </VRow>
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="l4-notifications-table">
          <thead><tr><th scope="col">{{ t('links.l4.common.time') }}</th><th scope="col">{{ t('links.l4.notifications.channel') }}</th><th scope="col">{{ t('links.l4.notifications.severity') }}</th><th scope="col">{{ t('links.l4.notifications.recipient') }}</th><th scope="col">{{ t('links.l4.notifications.template') }}</th><th scope="col">{{ t('links.l4.common.status') }}</th><th scope="col">{{ t('links.l4.notifications.provider') }}</th><th scope="col">{{ t('links.l4.notifications.attempts') }}</th><th scope="col">{{ t('links.l4.common.error') }}</th></tr></thead>
          <tbody>
            <tr v-for="row in notifications" :key="row.id" :data-testid="`l4-notification-row-${row.status}`">
              <td class="text-caption">{{ formatL4Date(row.createdUtc) }}</td><td>{{ row.channel }}</td><td>{{ row.severity }}</td>
              <td dir="ltr">{{ row.recipientRef }}</td><td dir="ltr" class="text-caption">{{ row.templateRef ?? '—' }}</td>
              <td><VChip size="small" :color="statusColor(row.status)" variant="tonal">{{ row.status }}</VChip></td>
              <td class="text-caption">{{ row.provider ?? '—' }}</td><td>{{ row.attempts }}</td><td dir="ltr" class="text-caption">{{ row.lastError ?? '—' }}</td>
            </tr>
            <tr v-if="!notifications.length"><td colspan="9" class="text-center text-medium-emphasis">{{ t('links.l4.common.empty') }}</td></tr>
          </tbody>
        </VTable>
      </div>
    </template>
  </TaraPageCard>
</template>
