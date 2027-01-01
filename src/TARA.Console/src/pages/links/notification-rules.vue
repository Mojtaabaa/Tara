<script setup lang="ts">
import { splitL4, useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, environmentId, whenReady, watchEnvironment, error, notice, canIntegrations, enterprise, feature, envBase, init, busy, showNotice, handleError } = useLinkL4Base()
const rules = ref<any[]>([])
const dialog = ref(false)
const editing = ref<any>(null)
const notificationsEnabled = feature('notifications')
const eventOptions = ['tara.link.created', 'tara.link.updated', 'tara.link.deleted', 'tara.link.restored', 'tara.link.expiring', 'tara.link.expired', 'tara.link.disabled', 'tara.link.security.quarantined', 'tara.link.security.abuse_reported', 'tara.link.destination.health.unhealthy', 'tara.link.destination.health.recovered', 'tara.link.usage.limit_reached', 'tara.link.quota_exceeded', 'tara.link.domain_verified', 'tara.link.webhook.delivery_failed', 'tara.link.campaign.started', 'tara.link.campaign.ended', 'tara.link.conversion.recorded', 'tara.link.import_job.completed', 'tara.link.export_job.completed', '*']
const form = reactive<any>(empty())

function empty() { return { name: '', eventType: 'tara.link.destination.health.unhealthy', channel: 'Email', severity: 'High', recipients: '', templateRef: 'default', enabled: true, dedupWindowSeconds: 300, cooldownSeconds: 60, tenantId: '' } }

async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => { if (notificationsEnabled.value && canIntegrations.value) rules.value = await $api(`${envBase.value}/link-notification-rules`) })
  }
  catch (e) { handleError(e) }
}
function openCreate() { editing.value = null; Object.assign(form, empty()); dialog.value = true }
function openEdit(row: any) {
  editing.value = row
  Object.assign(form, { name: row.name, eventType: row.eventType, channel: row.channel, severity: row.severity,
    recipients: (row.recipientRefs ?? []).join(', '), templateRef: row.templateRef ?? '', enabled: row.enabled,
    dedupWindowSeconds: row.dedupWindowSeconds, cooldownSeconds: row.cooldownSeconds, tenantId: row.tenantId ?? '' })
  dialog.value = true
}
function body() {
  return { name: form.name.trim(), eventType: form.eventType, channel: form.channel, severity: form.severity,
    recipientRefs: splitL4(form.recipients), templateRef: form.templateRef.trim() || null, enabled: form.enabled,
    dedupWindowSeconds: Number(form.dedupWindowSeconds), cooldownSeconds: Number(form.cooldownSeconds),
    tenantId: editing.value ? editing.value.tenantId : (form.tenantId || null) }
}
async function save() {
  if (busy.value) return
  busy.value = true; error.value = null
  try {
    if (editing.value) await $api(`${envBase.value}/link-notification-rules/${editing.value.id}`, { method: 'PUT', headers: { 'If-Match': editing.value.etag }, body: body() })
    else await $api(`${envBase.value}/link-notification-rules`, { method: 'POST', body: body() })
    dialog.value = false; showNotice(t('links.l4.notifications.saved')); await load()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function remove(row: any) {
  if (busy.value) return
  busy.value = true; error.value = null
  try { await $api(`${envBase.value}/link-notification-rules/${row.id}`, { method: 'DELETE', headers: { 'If-Match': row.etag } }); showNotice(t('links.l4.notifications.deleted')); await load() }
  catch (e) { handleError(e) } finally { busy.value = false }
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.notifications.rulesTitle')" :subtitle="t('links.l4.notifications.rulesSubtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l4.common.refresh') }}</VBtn>
      <VBtn v-if="canIntegrations && enterprise" color="primary" class="ms-2" prepend-icon="ri-add-line" data-testid="l4-notification-rule-create" @click="openCreate">{{ t('links.l4.notifications.addRule') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="l4-notification-rules-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !notificationsEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-notifications-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canIntegrations" type="warning" variant="tonal" class="mb-3" data-testid="l4-notifications-forbidden">{{ t('links.l4.common.forbidden') }}</VAlert>
    <VAlert v-if="canIntegrations && enterprise && notificationsEnabled" type="info" variant="tonal" density="compact" class="mb-3" data-testid="l4-rasa-mode-hint">{{ t('links.l4.notifications.rasaHint') }}</VAlert>

    <template v-if="canIntegrations && enterprise && notificationsEnabled">
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="l4-notification-rules-table">
          <thead><tr><th scope="col">{{ t('links.l4.common.name') }}</th><th scope="col">{{ t('links.l4.notifications.eventType') }}</th><th scope="col">{{ t('links.l4.notifications.channel') }}</th><th scope="col">{{ t('links.l4.notifications.severity') }}</th><th scope="col">{{ t('links.l4.notifications.recipients') }}</th><th scope="col">{{ t('links.l4.notifications.template') }}</th><th scope="col">{{ t('links.l4.notifications.enabled') }}</th><th scope="col" /></tr></thead>
          <tbody>
            <tr v-for="row in rules" :key="row.id" :data-testid="`l4-notification-rule-row-${row.name}`">
              <td>{{ row.name }}</td><td dir="ltr" class="text-caption">{{ row.eventType }}</td><td>{{ row.channel }}</td><td>{{ row.severity }}</td>
              <td dir="ltr" class="text-caption">{{ (row.recipientRefs ?? []).join(', ') }}</td><td dir="ltr" class="text-caption">{{ row.templateRef ?? '—' }}</td>
              <td><VChip size="small" :color="row.enabled ? 'success' : 'default'" variant="tonal">{{ row.enabled ? t('links.l4.common.active') : t('links.l4.common.disabledState') }}</VChip></td>
              <td class="text-end text-no-wrap"><VBtn size="small" variant="text" data-testid="l4-notification-rule-edit" @click="openEdit(row)">{{ t('links.l4.common.edit') }}</VBtn><VBtn size="small" variant="text" color="error" @click="remove(row)">{{ t('links.l4.common.delete') }}</VBtn></td>
            </tr>
            <tr v-if="!rules.length"><td colspan="8" class="text-center text-medium-emphasis">{{ t('links.l4.common.empty') }}</td></tr>
          </tbody>
        </VTable>
      </div>
    </template>
  </TaraPageCard>

  <VDialog v-model="dialog" max-width="720">
    <VCard :title="editing ? t('links.l4.notifications.editRule') : t('links.l4.notifications.addRule')">
      <VCardText><VRow>
        <VCol cols="12" md="6"><VTextField v-model="form.name" :label="t('links.l4.common.name')" data-testid="l4-notification-name" /></VCol>
        <VCol cols="12" md="6"><VSelect v-model="form.eventType" :items="eventOptions" :label="t('links.l4.notifications.eventType')" data-testid="l4-notification-event" /></VCol>
        <VCol cols="6" md="3"><VSelect v-model="form.channel" :items="['Email', 'Sms', 'Notification']" :label="t('links.l4.notifications.channel')" /></VCol>
        <VCol cols="6" md="3"><VSelect v-model="form.severity" :items="['Low', 'Medium', 'High', 'Critical']" :label="t('links.l4.notifications.severity')" /></VCol>
        <VCol cols="6" md="3"><VTextField v-model="form.templateRef" :label="t('links.l4.notifications.template')" dir="ltr" /></VCol>
        <VCol cols="6" md="3" class="d-flex align-center"><VSwitch v-model="form.enabled" :label="t('links.l4.notifications.enabled')" /></VCol>
        <VCol cols="12"><VTextField v-model="form.recipients" :label="t('links.l4.notifications.recipients')" :hint="t('links.l4.notifications.recipientsHint')" persistent-hint dir="ltr" data-testid="l4-notification-recipients" /></VCol>
        <VCol cols="6" md="3"><VTextField v-model.number="form.dedupWindowSeconds" type="number" :label="t('links.l4.notifications.dedup')" /></VCol>
        <VCol cols="6" md="3"><VTextField v-model.number="form.cooldownSeconds" type="number" :label="t('links.l4.notifications.cooldown')" /></VCol>
        <VCol v-if="!editing" cols="12" md="6"><VTextField v-model="form.tenantId" :label="t('links.l4.policies.tenantIdOptional')" dir="ltr" /></VCol>
      </VRow></VCardText>
      <VCardActions><VSpacer /><VBtn variant="text" @click="dialog = false">{{ t('links.l4.common.cancel') }}</VBtn><VBtn color="primary" :loading="busy" data-testid="l4-notification-rule-save" @click="save">{{ t('links.l4.common.save') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>
</template>
