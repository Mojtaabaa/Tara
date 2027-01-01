<script setup lang="ts">
import { formatL4Date, splitL4, useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, environmentId, whenReady, watchEnvironment, error, notice, canAnalytics, canExport, enterprise, feature, envBase, init, busy, links, showNotice, handleError } = useLinkL4Base()
const reports = ref<any[]>([])
const runs = ref<Record<string, any[]>>({})
const campaigns = ref<any[]>([])
const dialog = ref(false)
const editing = ref<any>(null)
const reportsEnabled = feature('scheduledReports')
const campaignsEnabled = feature('campaigns')
const form = reactive<any>(empty())

function empty() { return { name: '', frequency: 'Daily', timeZone: 'UTC', scope: 'Environment', scopeEntityId: '', format: 'Csv', channel: 'Rasa', recipients: '', enabled: true, firstRunUtc: '' } }

async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => {
      if (!reportsEnabled.value || !canAnalytics.value) return
      reports.value = await $api(`${envBase.value}/link-scheduled-reports`)
      if (canExport.value && campaignsEnabled.value) campaigns.value = await $api(`${envBase.value}/link-campaigns`).catch(() => [])
      for (const r of reports.value.slice(0, 3)) runs.value[r.id] = await $api(`${envBase.value}/link-scheduled-reports/${r.id}/runs`).catch(() => [])
    })
  }
  catch (e) { handleError(e) }
}
function openCreate() { editing.value = null; Object.assign(form, empty()); dialog.value = true }
function openEdit(row: any) {
  editing.value = row
  Object.assign(form, { name: row.name, frequency: row.frequency, timeZone: row.timeZone, scope: row.scope, scopeEntityId: row.scopeEntityId ?? '',
    format: row.format, channel: row.channel, recipients: (row.recipientRefs ?? []).join(', '), enabled: row.enabled, firstRunUtc: '' })
  dialog.value = true
}
function body() {
  return { name: form.name.trim(), frequency: form.frequency, timeZone: form.timeZone, scope: form.scope,
    scopeEntityId: form.scopeEntityId || null, format: form.format, channel: form.channel,
    recipientRefs: splitL4(form.recipients), enabled: form.enabled, firstRunUtc: !editing.value && form.firstRunUtc ? new Date(form.firstRunUtc).toISOString() : (!editing.value ? new Date(Date.now() + 86400000).toISOString() : null) }
}
async function save() {
  if (busy.value) return
  busy.value = true; error.value = null
  try {
    if (editing.value) await $api(`${envBase.value}/link-scheduled-reports/${editing.value.id}`, { method: 'PUT', headers: { 'If-Match': editing.value.etag }, body: body() })
    else await $api(`${envBase.value}/link-scheduled-reports`, { method: 'POST', body: body() })
    dialog.value = false; showNotice(t('links.l4.reports.saved')); await load()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function run(row: any) {
  if (busy.value) return
  busy.value = true; error.value = null
  try { await $api(`${envBase.value}/link-scheduled-reports/${row.id}/run`, { method: 'POST' }); showNotice(t('links.l4.reports.ran')); await load() }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function togglePause(row: any) {
  if (busy.value) return
  busy.value = true; error.value = null
  try {
    const updated = await $api<any>(`${envBase.value}/link-scheduled-reports/${row.id}/${row.paused ? 'resume' : 'pause'}`, { method: 'POST', headers: { 'If-Match': row.etag } })
    showNotice(updated.paused ? t('links.l4.reports.paused') : t('links.l4.reports.resumed')); await load()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function remove(row: any) {
  if (busy.value) return
  busy.value = true; error.value = null
  try { await $api(`${envBase.value}/link-scheduled-reports/${row.id}`, { method: 'DELETE', headers: { 'If-Match': row.etag } }); showNotice(t('links.l4.reports.deleted')); await load() }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function download(row: any, runRow: any) {
  if (!environmentId.value) return
  error.value = null
  try {
    const blob = await $api<Blob, 'blob'>(`${envBase.value}/link-scheduled-reports/${row.id}/runs/${runRow.id}/download`, { responseType: 'blob' })
    const url = URL.createObjectURL(blob); const a = document.createElement('a'); a.href = url; a.download = runRow.fileName; a.click(); URL.revokeObjectURL(url)
  }
  catch (e) { handleError(e) }
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.reports.title')" :subtitle="t('links.l4.reports.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l4.common.refresh') }}</VBtn>
      <VBtn v-if="canExport && enterprise" color="primary" class="ms-2" prepend-icon="ri-add-line" data-testid="l4-report-create" @click="openCreate">{{ t('links.l4.reports.add') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="l4-reports-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !reportsEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-reports-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canAnalytics" type="warning" variant="tonal" class="mb-3" data-testid="l4-reports-forbidden">{{ t('links.l4.common.forbidden') }}</VAlert>
    <VAlert v-if="canAnalytics && enterprise && reportsEnabled && !canExport" type="info" variant="tonal" density="compact" class="mb-3" data-testid="l4-reports-readonly">{{ t('links.l4.reports.readOnly') }}</VAlert>

    <template v-if="canAnalytics && enterprise && reportsEnabled">
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="l4-reports-table">
          <thead><tr><th scope="col">{{ t('links.l4.common.name') }}</th><th scope="col">{{ t('links.l4.reports.frequency') }}</th><th scope="col">{{ t('links.l4.reports.timezone') }}</th><th scope="col">{{ t('links.l4.reports.scope') }}</th><th scope="col">{{ t('links.l4.reports.format') }}</th><th scope="col">{{ t('links.l4.reports.channel') }}</th><th scope="col">{{ t('links.l4.reports.nextRun') }}</th><th scope="col">{{ t('links.l4.common.status') }}</th><th scope="col" /></tr></thead>
          <tbody>
            <tr v-for="row in reports" :key="row.id" :data-testid="`l4-report-row-${row.name}`">
              <td>{{ row.name }}<div class="text-caption text-medium-emphasis">{{ (row.recipientRefs ?? []).join(', ') }}</div></td>
              <td>{{ row.frequency }}</td><td>{{ row.timeZone }}</td><td>{{ row.scope }}<span v-if="row.scopeEntityId" class="text-caption"> ({{ row.scopeEntityId.slice(0, 8) }})</span></td>
              <td>{{ row.format }}</td><td>{{ row.channel }}</td><td class="text-caption">{{ formatL4Date(row.nextRunUtc) }}</td>
              <td><VChip size="small" :color="row.paused ? 'warning' : (row.enabled ? 'success' : 'default')" variant="tonal">{{ row.paused ? t('links.l4.reports.paused') : (row.enabled ? t('links.l4.common.active') : t('links.l4.common.disabledState')) }}</VChip><div v-if="row.lastStatus" class="text-caption">{{ row.lastStatus }}</div></td>
              <td class="text-end text-no-wrap">
                <VBtn v-if="canExport" size="small" variant="text" :loading="busy" data-testid="l4-report-run" @click="run(row)">{{ t('links.l4.reports.runNow') }}</VBtn>
                <VBtn v-if="canExport" size="small" variant="text" data-testid="l4-report-pause" @click="togglePause(row)">{{ row.paused ? t('links.l4.reports.resume') : t('links.l4.reports.pause') }}</VBtn>
                <VBtn v-if="canExport" size="small" variant="text" data-testid="l4-report-edit" @click="openEdit(row)">{{ t('links.l4.common.edit') }}</VBtn>
                <VBtn v-if="canExport" size="small" variant="text" color="error" @click="remove(row)">{{ t('links.l4.common.delete') }}</VBtn>
                <div v-for="runRow in runs[row.id] ?? []" :key="runRow.id" class="text-caption">
                  {{ runRow.status }} · {{ runRow.rowCount }} rows · {{ formatL4Date(runRow.completedUtc) }}
                  <VBtn v-if="canExport && runRow.status === 'Succeeded'" size="x-small" variant="text" data-testid="l4-report-download" @click="download(row, runRow)">{{ t('links.l4.reports.download') }}</VBtn>
                </div>
              </td>
            </tr>
            <tr v-if="!reports.length"><td colspan="9" class="text-center text-medium-emphasis">{{ t('links.l4.common.empty') }}</td></tr>
          </tbody>
        </VTable>
      </div>
    </template>
  </TaraPageCard>

  <VDialog v-model="dialog" max-width="760">
    <VCard :title="editing ? t('links.l4.reports.editTitle') : t('links.l4.reports.addTitle')">
      <VCardText><VRow>
        <VCol cols="12" md="6"><VTextField v-model="form.name" :label="t('links.l4.common.name')" data-testid="l4-report-name" /></VCol>
        <VCol cols="6" md="3"><VSelect v-model="form.frequency" :items="['Daily', 'Weekly', 'Monthly', 'Custom']" :label="t('links.l4.reports.frequency')" /></VCol>
        <VCol cols="6" md="3"><VSelect v-model="form.timeZone" :items="['UTC', 'Asia/Tehran', 'Asia/Dubai', 'Europe/London', 'America/New_York']" :label="t('links.l4.reports.timezone')" /></VCol>
        <VCol cols="6" md="3"><VSelect v-model="form.scope" :items="['Environment', 'Tenant', 'Campaign']" :label="t('links.l4.reports.scope')" data-testid="l4-report-scope" /></VCol>
        <VCol cols="6" md="3"><VSelect v-model="form.format" :items="['Csv', 'Xlsx']" :label="t('links.l4.reports.format')" data-testid="l4-report-format" /></VCol>
        <VCol cols="6" md="3"><VSelect v-model="form.channel" :items="['Rasa', 'DownloadOnly']" :label="t('links.l4.reports.channel')" data-testid="l4-report-channel" /></VCol>
        <VCol cols="6" md="3"><TaraDatePicker v-model="form.firstRunUtc" type="datetime-local" :label="t('links.l4.reports.firstRun')" :disabled="!!editing" /></VCol>
        <VCol v-if="form.scope === 'Campaign'" cols="12" md="6"><VSelect v-model="form.scopeEntityId" :items="campaigns.map(c => ({ title: c.name, value: c.id }))" :label="t('links.l4.campaigns.campaign')" /></VCol>
        <VCol cols="12"><VTextField v-model="form.recipients" :label="t('links.l4.reports.recipients')" :hint="t('links.l4.common.commaHint')" persistent-hint dir="ltr" data-testid="l4-report-recipients" /></VCol>
        <VCol cols="12" class="d-flex align-center"><VSwitch v-model="form.enabled" :label="t('links.l4.notifications.enabled')" /></VCol>
      </VRow></VCardText>
      <VCardActions><VSpacer /><VBtn variant="text" @click="dialog = false">{{ t('links.l4.common.cancel') }}</VBtn><VBtn color="primary" :loading="busy" data-testid="l4-report-save" @click="save">{{ t('links.l4.common.save') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>
</template>
