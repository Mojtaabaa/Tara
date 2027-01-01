<script setup lang="ts">
import { formatL4Date, useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, environmentId, whenReady, watchEnvironment, error, notice, canWebhooks, enterprise, feature, envBase, init, busy, showNotice, handleError } = useLinkL4Base()
const deliveries = ref<any[]>([])
const subscriptions = ref<any[]>([])
const detail = ref<any>(null)
const detailDialog = ref(false)
const filter = reactive({ subscriptionId: '', status: '' })
const webhooksEnabled = feature('webhooks')
const statusOptions = ['', 'Pending', 'Retrying', 'Succeeded', 'DeadLettered']
const subscriptionItems = computed(() => [{ title: t('links.l4.common.all'), value: '' }, ...subscriptions.value.map(s => ({ title: s.name, value: s.id }))])

async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => {
      if (!webhooksEnabled.value || !canWebhooks.value) return
      subscriptions.value = await $api(`${envBase.value}/link-webhooks`)
      await loadDeliveries()
    })
  }
  catch (e) { handleError(e) }
}
async function loadDeliveries() {
  const query: Record<string, unknown> = { page: 1, pageSize: 100 }
  if (filter.subscriptionId) query.subscriptionId = filter.subscriptionId
  if (filter.status) query.status = filter.status
  deliveries.value = await $api(`${envBase.value}/link-webhooks/deliveries`, { query })
}
function subscriptionName(id: string) { return subscriptions.value.find(s => s.id === id)?.name ?? id.slice(0, 8) }
async function openDetail(row: any) {
  error.value = null
  try { detail.value = await $api(`${envBase.value}/link-webhooks/deliveries/${row.id}`); detailDialog.value = true }
  catch (e) { handleError(e) }
}
async function retry(row: any) {
  if (busy.value) return
  busy.value = true; error.value = null
  try { await $api(`${envBase.value}/link-webhooks/deliveries/${row.id}/retry`, { method: 'POST' }); showNotice(t('links.l4.deliveries.replayed')); await loadDeliveries() }
  catch (e) { handleError(e) } finally { busy.value = false }
}
function statusColor(status: string) {
  if (status === 'Succeeded') return 'success'
  if (status === 'DeadLettered') return 'error'
  if (status === 'Retrying') return 'warning'
  return 'info'
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.deliveries.title')" :subtitle="t('links.l4.deliveries.subtitle')" :loading="loading">
    <template #actions><VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l4.common.refresh') }}</VBtn></template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !webhooksEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-deliveries-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canWebhooks" type="warning" variant="tonal" class="mb-3" data-testid="l4-deliveries-forbidden">{{ t('links.l4.common.forbidden') }}</VAlert>
    <VAlert v-if="canWebhooks && enterprise && webhooksEnabled" type="info" variant="tonal" density="compact" class="mb-3">{{ t('links.l4.deliveries.contractHint') }}</VAlert>

    <template v-if="canWebhooks && enterprise && webhooksEnabled">
      <VRow class="mb-2">
        <VCol cols="12" md="4"><VSelect v-model="filter.subscriptionId" :items="subscriptionItems" :label="t('links.l4.deliveries.subscription')" data-testid="l4-delivery-filter-subscription" /></VCol>
        <VCol cols="12" md="4"><VSelect v-model="filter.status" :items="statusOptions" :label="t('links.l4.deliveries.status')" data-testid="l4-delivery-filter-status" /></VCol>
        <VCol cols="12" md="4" class="d-flex align-center"><VBtn color="primary" data-testid="l4-delivery-filter-apply" @click="loadDeliveries">{{ t('links.l4.common.filter') }}</VBtn></VCol>
      </VRow>
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="l4-deliveries-table">
          <thead><tr><th scope="col">{{ t('links.l4.common.time') }}</th><th scope="col">{{ t('links.l4.deliveries.subscription') }}</th><th scope="col">{{ t('links.l4.deliveries.event') }}</th><th scope="col">{{ t('links.l4.deliveries.status') }}</th><th scope="col">{{ t('links.l4.deliveries.attempts') }}</th><th scope="col">{{ t('links.l4.deliveries.lastStatus') }}</th><th scope="col">{{ t('links.l4.deliveries.error') }}</th><th scope="col" /></tr></thead>
          <tbody>
            <tr v-for="row in deliveries" :key="row.id" :data-testid="`l4-delivery-row-${row.status}`">
              <td class="text-caption">{{ formatL4Date(row.createdUtc) }}</td><td>{{ subscriptionName(row.subscriptionId) }}</td>
              <td dir="ltr" class="text-caption">{{ row.eventType }}<div class="text-caption text-medium-emphasis">{{ row.eventId }}</div></td>
              <td><VChip size="small" :color="statusColor(row.status)" variant="tonal">{{ row.status }}</VChip></td>
              <td>{{ row.attempts }} / {{ row.maxAttempts }}</td><td>{{ row.lastStatusCode ?? '—' }}</td><td dir="ltr" class="text-caption">{{ row.lastError ?? '—' }}</td>
              <td class="text-end text-no-wrap">
                <VBtn size="small" variant="text" data-testid="l4-delivery-detail" @click="openDetail(row)">{{ t('links.l4.common.details') }}</VBtn>
                <VBtn v-if="row.status === 'DeadLettered' || row.status === 'Retrying'" size="small" variant="text" color="warning" data-testid="l4-delivery-retry" @click="retry(row)">{{ t('links.l4.deliveries.replay') }}</VBtn>
              </td>
            </tr>
            <tr v-if="!deliveries.length"><td colspan="8" class="text-center text-medium-emphasis">{{ t('links.l4.common.empty') }}</td></tr>
          </tbody>
        </VTable>
      </div>
    </template>
  </TaraPageCard>

  <VDialog v-model="detailDialog" max-width="760">
    <VCard :title="t('links.l4.deliveries.detailTitle')">
      <VCardText v-if="detail">
        <div class="text-caption mb-1">{{ t('links.l4.deliveries.payloadSha') }}: <span dir="ltr">{{ detail.payloadSha256 }}</span></div>
        <pre class="text-caption" dir="ltr" style="white-space: pre-wrap; word-break: break-all" data-testid="l4-delivery-payload">{{ detail.payloadPreview }}</pre>
      </VCardText>
      <VCardActions><VSpacer /><VBtn variant="text" @click="detailDialog = false">{{ t('links.l4.common.close') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>
</template>
