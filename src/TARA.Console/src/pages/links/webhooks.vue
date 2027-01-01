<script setup lang="ts">
import { formatL4Date, splitL4, useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, environmentId, whenReady, watchEnvironment, error, notice, canWebhooks, enterprise, feature, envBase, init, busy, showNotice, handleError } = useLinkL4Base()
const webhooks = ref<any[]>([])
const stats = ref<any>(null)
const dialog = ref(false)
const editing = ref<any>(null)
const secretDialog = ref(false)
const latestSecret = ref<{ name: string; secret: string } | null>(null)
const testResult = ref<any>(null)
const webhooksEnabled = feature('webhooks')
const eventOptions = ['tara.link.created', 'tara.link.updated', 'tara.link.deleted', 'tara.link.restored', 'tara.link.snapshot_published', 'tara.link.expired', 'tara.link.disabled', 'tara.link.security.quarantined', 'tara.link.destination.health.unhealthy', 'tara.link.destination.health.recovered', 'tara.link.usage.limit_reached', 'tara.link.domain_verified', 'tara.link.webhook.delivery_failed', 'tara.link.conversion.recorded', 'tara.link.campaign.started', 'tara.link.campaign.ended', '*']
const form = reactive<any>(empty())

function empty() { return { name: '', url: '', eventTypes: ['tara.link.created'], description: '', allowPrivateNetwork: false, allowedPrivateHosts: '', maxAttempts: 6, timeoutSeconds: 10, tenantId: '' } }

async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => {
      if (!webhooksEnabled.value || !canWebhooks.value) return
      webhooks.value = await $api(`${envBase.value}/link-webhooks`)
      stats.value = await $api(`${envBase.value}/link-webhooks/stats`)
    })
  }
  catch (e) { handleError(e) }
}
function openCreate() { editing.value = null; Object.assign(form, empty()); testResult.value = null; dialog.value = true }
function openEdit(row: any) {
  editing.value = row
  Object.assign(form, { name: row.name, url: row.url, eventTypes: [...(row.eventTypes ?? [])], description: row.description ?? '',
    allowPrivateNetwork: row.allowPrivateNetwork, allowedPrivateHosts: (row.allowedPrivateHosts ?? []).join(', '), maxAttempts: row.maxAttempts, timeoutSeconds: row.timeoutSeconds, tenantId: row.tenantId ?? '' })
  dialog.value = true
}
function body() {
  return { name: form.name.trim(), url: form.url.trim(), eventTypes: form.eventTypes, description: form.description.trim() || null,
    allowPrivateNetwork: form.allowPrivateNetwork, allowedPrivateHosts: splitL4(form.allowedPrivateHosts), maxAttempts: Number(form.maxAttempts), timeoutSeconds: Number(form.timeoutSeconds),
    tenantId: editing.value ? editing.value.tenantId : (form.tenantId || null) }
}
async function save() {
  if (busy.value) return
  busy.value = true; error.value = null
  try {
    if (editing.value) {
      await $api(`${envBase.value}/link-webhooks/${editing.value.id}`, { method: 'PUT', headers: { 'If-Match': editing.value.etag }, body: body() })
      dialog.value = false; showNotice(t('links.l4.webhooks.updated'))
    }
    else {
      const created = await $api<any>(`${envBase.value}/link-webhooks`, { method: 'POST', body: body() })
      dialog.value = false
      latestSecret.value = { name: created.subscription.name, secret: created.secret }
      secretDialog.value = true
    }
    await load()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function rotate(row: any) {
  if (busy.value) return
  busy.value = true; error.value = null
  try {
    const result = await $api<any>(`${envBase.value}/link-webhooks/${row.id}/rotate-secret`, { method: 'POST', headers: { 'If-Match': row.etag } })
    latestSecret.value = { name: result.subscription.name, secret: result.secret }; secretDialog.value = true; await load()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function toggle(row: any) {
  if (busy.value) return
  busy.value = true; error.value = null
  try { await $api(`${envBase.value}/link-webhooks/${row.id}/${row.status === 'Active' ? 'pause' : 'resume'}`, { method: 'POST', headers: { 'If-Match': row.etag } }); await load() }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function test(row: any) {
  if (busy.value) return
  busy.value = true; error.value = null; testResult.value = null
  try {
    const result = await $api<any>(`${envBase.value}/link-webhooks/${row.id}/test`, { method: 'POST', headers: { 'If-Match': row.etag } })
    testResult.value = { ...result, name: row.name }; showNotice(result.success ? t('links.l4.webhooks.testOk') : t('links.l4.webhooks.testFail'))
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function remove(row: any) {
  if (busy.value) return
  busy.value = true; error.value = null
  try { await $api(`${envBase.value}/link-webhooks/${row.id}`, { method: 'DELETE', headers: { 'If-Match': row.etag } }); showNotice(t('links.l4.webhooks.deleted')); await load() }
  catch (e) { handleError(e) } finally { busy.value = false }
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.webhooks.title')" :subtitle="t('links.l4.webhooks.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l4.common.refresh') }}</VBtn>
      <VBtn v-if="canWebhooks && enterprise" color="primary" class="ms-2" prepend-icon="ri-add-line" data-testid="l4-webhook-create" @click="openCreate">{{ t('links.l4.webhooks.add') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="l4-webhooks-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="testResult" :type="testResult.success ? 'success' : 'error'" variant="tonal" class="mb-3" data-testid="l4-webhook-test-result">
      {{ testResult.name }} — {{ testResult.success ? t('links.l4.webhooks.testOk') : t('links.l4.webhooks.testFail') }} ({{ testResult.statusCode ?? testResult.error }})
    </VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !webhooksEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-webhooks-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canWebhooks" type="warning" variant="tonal" class="mb-3" data-testid="l4-webhooks-forbidden">{{ t('links.l4.common.forbidden') }}</VAlert>
    <VAlert v-if="canWebhooks && enterprise && webhooksEnabled" type="warning" variant="tonal" density="compact" class="mb-3">{{ t('links.l4.webhooks.honestyHint') }}</VAlert>

    <template v-if="canWebhooks && enterprise && webhooksEnabled">
      <VRow v-if="stats" class="mb-3">
        <VCol v-for="item in [
          { label: t('links.l4.webhooks.active'), value: stats.activeSubscriptions, testid: 'l4-hook-stat-active' },
          { label: t('links.l4.webhooks.pending'), value: stats.pending + stats.retrying, testid: 'l4-hook-stat-pending' },
          { label: t('links.l4.webhooks.succeeded'), value: stats.succeeded, testid: 'l4-hook-stat-succeeded' },
          { label: t('links.l4.webhooks.dead'), value: stats.deadLettered, testid: 'l4-hook-stat-dead' },
          { label: t('links.l4.webhooks.successRate'), value: `${stats.successRatePercent}%`, testid: 'l4-hook-stat-rate' },
        ]" :key="item.testid" cols="6" md="2">
          <VCard variant="tonal" class="pa-3"><div class="text-caption">{{ item.label }}</div><div class="text-h6" :data-testid="item.testid">{{ item.value }}</div></VCard>
        </VCol>
      </VRow>
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="l4-webhooks-table">
          <thead><tr><th scope="col">{{ t('links.l4.common.name') }}</th><th scope="col">{{ t('links.l4.webhooks.url') }}</th><th scope="col">{{ t('links.l4.webhooks.events') }}</th><th scope="col">{{ t('links.l4.webhooks.status') }}</th><th scope="col">{{ t('links.l4.webhooks.secretRotated') }}</th><th scope="col" /></tr></thead>
          <tbody>
            <tr v-for="row in webhooks" :key="row.id" :data-testid="`l4-webhook-row-${row.name}`">
              <td>{{ row.name }}<div class="text-caption text-medium-emphasis">{{ row.description }}</div></td>
              <td dir="ltr" class="text-caption" style="max-width: 240px; word-break: break-all">{{ row.url }}</td>
              <td class="text-caption" dir="ltr">{{ (row.eventTypes ?? []).join(', ') }}</td>
              <td><VChip size="small" :color="row.status === 'Active' ? 'success' : 'warning'" variant="tonal">{{ row.status }}</VChip></td>
              <td class="text-caption">{{ formatL4Date(row.secretLastRotatedUtc) }}</td>
              <td class="text-end text-no-wrap">
                <VBtn size="small" variant="text" :loading="busy" data-testid="l4-webhook-test" @click="test(row)">{{ t('links.l4.webhooks.test') }}</VBtn>
                <VBtn size="small" variant="text" data-testid="l4-webhook-edit" @click="openEdit(row)">{{ t('links.l4.common.edit') }}</VBtn>
                <VBtn size="small" variant="text" data-testid="l4-webhook-rotate" @click="rotate(row)">{{ t('links.l4.webhooks.rotate') }}</VBtn>
                <VBtn size="small" variant="text" @click="toggle(row)">{{ row.status === 'Active' ? t('links.l4.webhooks.pause') : t('links.l4.webhooks.resume') }}</VBtn>
                <VBtn size="small" variant="text" color="error" @click="remove(row)">{{ t('links.l4.common.delete') }}</VBtn>
              </td>
            </tr>
            <tr v-if="!webhooks.length"><td colspan="6" class="text-center text-medium-emphasis">{{ t('links.l4.common.empty') }}</td></tr>
          </tbody>
        </VTable>
      </div>
    </template>
  </TaraPageCard>

  <VDialog v-model="dialog" max-width="760">
    <VCard :title="editing ? t('links.l4.webhooks.editTitle') : t('links.l4.webhooks.addTitle')">
      <VCardText><VRow>
        <VCol cols="12" md="6"><VTextField v-model="form.name" :label="t('links.l4.common.name')" data-testid="l4-webhook-name" /></VCol>
        <VCol cols="12" md="6"><VTextField v-model="form.url" :label="t('links.l4.webhooks.url')" dir="ltr" data-testid="l4-webhook-url" /></VCol>
        <VCol cols="12"><VSelect v-model="form.eventTypes" :items="eventOptions" :label="t('links.l4.webhooks.events')" multiple chips closable-chips data-testid="l4-webhook-events" /></VCol>
        <VCol cols="12"><VTextField v-model="form.description" :label="t('links.l4.webhooks.description')" /></VCol>
        <VCol cols="12" md="6"><VSwitch v-model="form.allowPrivateNetwork" :label="t('links.l4.webhooks.allowPrivate')" data-testid="l4-webhook-private" /></VCol>
        <VCol cols="12" md="6"><VTextField v-model="form.allowedPrivateHosts" :label="t('links.l4.webhooks.allowedHosts')" :disabled="!form.allowPrivateNetwork" :hint="t('links.l4.common.commaHint')" persistent-hint dir="ltr" data-testid="l4-webhook-allowed-hosts" /></VCol>
        <VCol cols="6" md="4"><VTextField v-model.number="form.maxAttempts" type="number" :label="t('links.l4.webhooks.maxAttempts')" /></VCol>
        <VCol cols="6" md="4"><VTextField v-model.number="form.timeoutSeconds" type="number" :label="t('links.l4.webhooks.timeout')" /></VCol>
        <VCol v-if="!editing" cols="12" md="4"><VTextField v-model="form.tenantId" :label="t('links.l4.policies.tenantIdOptional')" dir="ltr" /></VCol>
      </VRow></VCardText>
      <VCardActions><VSpacer /><VBtn variant="text" @click="dialog = false">{{ t('links.l4.common.cancel') }}</VBtn><VBtn color="primary" :loading="busy" data-testid="l4-webhook-save" @click="save">{{ t('links.l4.common.save') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>

  <VDialog v-model="secretDialog" max-width="620">
    <VCard :title="t('links.l4.webhooks.secretOnceTitle')">
      <VCardText>
        <VAlert type="warning" variant="tonal" class="mb-3">{{ t('links.l4.webhooks.secretOnce') }}</VAlert>
        <div class="text-body-2 mb-1">{{ latestSecret?.name }}</div>
        <VTextField :model-value="latestSecret?.secret" readonly dir="ltr" data-testid="l4-webhook-secret" />
      </VCardText>
      <VCardActions><VSpacer /><VBtn color="primary" variant="text" @click="secretDialog = false">{{ t('links.l4.common.close') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>
</template>
