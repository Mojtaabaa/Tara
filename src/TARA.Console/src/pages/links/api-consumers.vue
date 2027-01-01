<script setup lang="ts">
import { formatL4Date, splitL4, toL4Iso, useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, environmentId, whenReady, watchEnvironment, error, notice, canIntegrations, enterprise, feature, envBase, init, busy, showNotice, handleError } = useLinkL4Base()
const consumers = ref<any[]>([])
const applications = ref<any[]>([])
const createdSecrets = ref<Record<string, string>>({})
const usageDialog = ref(false)
const usage = ref<any>(null)
const dialog = ref(false)
const editing = ref<any>(null)
const secretDialog = ref(false)
const latestSecret = ref<{ name: string; secret: string } | null>(null)
const consumersEnabled = feature('apiConsumers')
const form = reactive<any>(empty())

function empty() { return { name: '', scopes: 'links.view, links.create, links.update, links.analytics.view', allowedIpCidrs: '', expiresUtc: '', applicationId: '', tenantId: '' } }
const scopeOptions = ['links.view', 'links.create', 'links.update', 'links.delete', 'links.analytics.view', 'links.analytics.export', 'links.domains.view', 'links.domains.manage', 'links.aliases.manage'].filter((v, i, a) => a.indexOf(v) === i)

async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => {
      if (!consumersEnabled.value || !canIntegrations.value) return
      consumers.value = await $api(`${envBase.value}/link-api-consumers`)
      applications.value = await $api(`${envBase.value}/link-applications`).catch(() => [])
    })
  }
  catch (e) { handleError(e) }
}
function openCreate() { editing.value = null; Object.assign(form, empty()); dialog.value = true }
function openEdit(row: any) {
  editing.value = row
  Object.assign(form, { name: row.name, scopes: (row.scopes ?? []).join(', '), allowedIpCidrs: (row.allowedIpCidrs ?? []).join(', '),
    expiresUtc: row.expiresUtc ? new Date(row.expiresUtc).toISOString().slice(0, 16) : '', applicationId: row.applicationId ?? '', tenantId: row.tenantId ?? '' })
  dialog.value = true
}
async function save() {
  if (busy.value) return
  busy.value = true; error.value = null
  try {
    if (editing.value) {
      await $api(`${envBase.value}/link-api-consumers/${editing.value.id}`, { method: 'PUT', headers: { 'If-Match': editing.value.etag },
        body: { name: form.name.trim(), scopes: splitL4(form.scopes), allowedIpCidrs: splitL4(form.allowedIpCidrs),
          expiresUtc: toL4Iso(form.expiresUtc), clearExpires: !form.expiresUtc, applicationId: form.applicationId || null, clearApplication: !form.applicationId } })
      dialog.value = false; showNotice(t('links.l4.consumers.updated'))
    }
    else {
      const response = await $api<any>(`${envBase.value}/link-api-consumers`, { method: 'POST', body: {
        name: form.name.trim(), scopes: splitL4(form.scopes), allowedIpCidrs: splitL4(form.allowedIpCidrs),
        expiresUtc: toL4Iso(form.expiresUtc), applicationId: form.applicationId || null, tenantId: form.tenantId || null } })
      dialog.value = false
      latestSecret.value = { name: response.consumer.name, secret: response.secret }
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
    const response = await $api<any>(`${envBase.value}/link-api-consumers/${row.id}/rotate`, { method: 'POST', headers: { 'If-Match': row.etag }, body: {} })
    latestSecret.value = { name: response.consumer.name, secret: response.secret }
    secretDialog.value = true
    await load()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function stateAction(row: any, action: string) {
  if (busy.value) return
  busy.value = true; error.value = null
  try {
    await $api(`${envBase.value}/link-api-consumers/${row.id}/${action}`, { method: 'POST', headers: { 'If-Match': row.etag } })
    showNotice(t('links.l4.consumers.updated')); await load()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function openUsage(row: any) {
  error.value = null
  try { usage.value = await $api(`${envBase.value}/link-api-consumers/${row.id}/usage`); usageDialog.value = true }
  catch (e) { handleError(e) }
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.consumers.title')" :subtitle="t('links.l4.consumers.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l4.common.refresh') }}</VBtn>
      <VBtn v-if="canIntegrations && enterprise" color="primary" class="ms-2" prepend-icon="ri-add-line" data-testid="l4-consumer-create" @click="openCreate">{{ t('links.l4.consumers.add') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="l4-consumers-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !consumersEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-consumers-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canIntegrations" type="warning" variant="tonal" class="mb-3" data-testid="l4-consumers-forbidden">{{ t('links.l4.common.forbidden') }}</VAlert>
    <VAlert type="info" variant="tonal" density="compact" class="mb-3">{{ t('links.l4.consumers.secretHint') }}</VAlert>

    <template v-if="canIntegrations && enterprise && consumersEnabled">
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="l4-consumers-table">
          <thead><tr><th scope="col">{{ t('links.l4.common.name') }}</th><th scope="col">{{ t('links.l4.consumers.prefix') }}</th><th scope="col">{{ t('links.l4.consumers.scopes') }}</th><th scope="col">{{ t('links.l4.consumers.status') }}</th><th scope="col">{{ t('links.l4.consumers.expires') }}</th><th scope="col">{{ t('links.l4.consumers.lastUsed') }}</th><th scope="col">{{ t('links.l4.consumers.totalRequests') }}</th><th scope="col" /></tr></thead>
          <tbody>
            <tr v-for="row in consumers" :key="row.id" :data-testid="`l4-consumer-row-${row.name}`">
              <td>{{ row.name }}</td><td dir="ltr" class="text-caption">{{ row.keyPrefix }}…</td>
              <td class="text-caption" dir="ltr">{{ (row.scopes ?? []).join(', ') }}</td>
              <td><VChip size="small" :color="row.isActive ? 'success' : 'error'" variant="tonal">{{ row.isActive ? t('links.l4.common.active') : t('links.l4.consumers.inactive') }}</VChip><VChip v-if="row.revokedUtc" size="x-small" color="error" variant="tonal" class="ms-1">{{ t('links.l4.consumers.revoked') }}</VChip></td>
              <td class="text-caption">{{ formatL4Date(row.expiresUtc) }}</td>
              <td class="text-caption">{{ formatL4Date(row.lastUsedUtc) }}</td>
              <td>{{ row.lastUsedUtc ? t('links.l4.consumers.seeUsage') : '—' }}</td>
              <td class="text-end text-no-wrap">
                <VBtn size="small" variant="text" data-testid="l4-consumer-usage" @click="openUsage(row)">{{ t('links.l4.consumers.usage') }}</VBtn>
                <VBtn size="small" variant="text" data-testid="l4-consumer-edit" @click="openEdit(row)">{{ t('links.l4.common.edit') }}</VBtn>
                <VBtn size="small" variant="text" data-testid="l4-consumer-rotate" @click="rotate(row)">{{ t('links.l4.consumers.rotate') }}</VBtn>
                <VBtn v-if="row.isActive" size="small" variant="text" color="warning" @click="stateAction(row, 'deactivate')">{{ t('links.l4.consumers.deactivate') }}</VBtn>
                <VBtn v-else-if="!row.revokedUtc" size="small" variant="text" color="success" @click="stateAction(row, 'activate')">{{ t('links.l4.consumers.activate') }}</VBtn>
                <VBtn v-if="!row.revokedUtc" size="small" variant="text" color="error" data-testid="l4-consumer-revoke" @click="stateAction(row, 'revoke')">{{ t('links.l4.consumers.revoke') }}</VBtn>
              </td>
            </tr>
            <tr v-if="!consumers.length"><td colspan="8" class="text-center text-medium-emphasis">{{ t('links.l4.common.empty') }}</td></tr>
          </tbody>
        </VTable>
      </div>
    </template>
  </TaraPageCard>

  <VDialog v-model="dialog" max-width="720">
    <VCard :title="editing ? t('links.l4.consumers.editTitle') : t('links.l4.consumers.addTitle')">
      <VCardText>
        <VRow>
          <VCol cols="12" md="6"><VTextField v-model="form.name" :label="t('links.l4.common.name')" data-testid="l4-consumer-name" /></VCol>
          <VCol cols="12" md="6"><TaraDatePicker v-model="form.expiresUtc" type="datetime-local" :label="t('links.l4.consumers.expires')" /></VCol>
          <VCol cols="12"><VTextField v-model="form.scopes" :label="t('links.l4.consumers.scopes')" :hint="t('links.l4.consumers.scopesHint')" persistent-hint dir="ltr" data-testid="l4-consumer-scopes" /></VCol>
          <VCol cols="12" md="6"><VTextField v-model="form.allowedIpCidrs" :label="t('links.l4.consumers.allowedIps')" dir="ltr" :hint="t('links.l4.common.commaHint')" persistent-hint /></VCol>
          <VCol cols="12" md="3"><VSelect v-model="form.applicationId" :items="applications.map(a => ({ title: a.name, value: a.id }))" :label="t('links.l4.common.application')" clearable /></VCol>
          <VCol v-if="!editing" cols="12" md="3"><VTextField v-model="form.tenantId" :label="t('links.l4.policies.tenantIdOptional')" dir="ltr" /></VCol>
        </VRow>
        <div class="text-caption text-medium-emphasis mt-2">{{ scopeOptions.join(', ') }}</div>
      </VCardText>
      <VCardActions><VSpacer /><VBtn variant="text" @click="dialog = false">{{ t('links.l4.common.cancel') }}</VBtn><VBtn color="primary" :loading="busy" data-testid="l4-consumer-save" @click="save">{{ t('links.l4.common.save') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>

  <VDialog v-model="secretDialog" max-width="620">
    <VCard :title="t('links.l4.consumers.secretOnceTitle')">
      <VCardText>
        <VAlert type="warning" variant="tonal" class="mb-3">{{ t('links.l4.consumers.secretOnce') }}</VAlert>
        <div class="text-body-2 mb-1">{{ latestSecret?.name }}</div>
        <VTextField :model-value="latestSecret?.secret" readonly dir="ltr" data-testid="l4-consumer-secret" />
      </VCardText>
      <VCardActions><VSpacer /><VBtn color="primary" variant="tonal" @click="secretDialog = false">{{ t('links.l4.common.close') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>

  <VDialog v-model="usageDialog" max-width="620">
    <VCard :title="t('links.l4.consumers.usageTitle')">
      <VCardText v-if="usage">
        <div class="d-flex justify-space-between mb-2"><span>{{ t('links.l4.consumers.totalRequests') }}</span><strong>{{ usage.totalRequests }}</strong></div>
        <div class="d-flex justify-space-between mb-2"><span>{{ t('links.l4.consumers.last24h') }}</span><strong>{{ usage.requestsLast24h }}</strong></div>
        <div class="d-flex justify-space-between mb-2"><span>{{ t('links.l4.consumers.quotaPerMinute') }}</span><strong>{{ usage.quotaPerMinute || '∞' }}</strong></div>
        <VTable density="compact"><thead><tr><th scope="col">{{ t('links.l4.consumers.hour') }}</th><th scope="col">{{ t('links.l4.consumers.requests') }}</th></tr></thead>
          <tbody><tr v-for="bucket in usage.recentBuckets" :key="bucket.hourUtc"><td>{{ formatL4Date(bucket.hourUtc) }}</td><td>{{ bucket.requests }}</td></tr></tbody></VTable>
      </VCardText>
      <VCardActions><VSpacer /><VBtn variant="text" @click="usageDialog = false">{{ t('links.l4.common.close') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>
</template>
