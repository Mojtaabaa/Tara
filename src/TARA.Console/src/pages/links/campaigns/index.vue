<script setup lang="ts">
import { formatL4Date, toL4Iso, useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, router, environmentId, whenReady, watchEnvironment, error, notice, canCampaigns, canView, enterprise, feature, envBase, init, busy, showNotice, handleError } = useLinkL4Base()
const campaigns = ref<any[]>([])
const dialog = ref(false)
const editing = ref<any>(null)
const campaignsEnabled = feature('campaigns')
const form = reactive<any>(empty())

function empty() { return { name: '', description: '', owner: '', startUtc: '', endUtc: '', tags: '', goals: '',
  source: '', medium: '', campaign: '', term: '', content: '' } }

async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => { if (campaignsEnabled.value && canCampaigns.value) campaigns.value = await $api(`${envBase.value}/link-campaigns`) })
  }
  catch (e) { handleError(e) }
}
function openCreate() { editing.value = null; Object.assign(form, empty()); dialog.value = true }
function openEdit(row: any) {
  editing.value = row
  Object.assign(form, { name: row.name, description: row.description ?? '', owner: row.owner, startUtc: row.startUtc ? new Date(row.startUtc).toISOString().slice(0, 16) : '',
    endUtc: row.endUtc ? new Date(row.endUtc).toISOString().slice(0, 16) : '', tags: (row.tags ?? []).join(', '), goals: (row.goals ?? []).join(', '),
    source: row.defaultUtm?.source ?? '', medium: row.defaultUtm?.medium ?? '', campaign: row.defaultUtm?.campaign ?? '', term: row.defaultUtm?.term ?? '', content: row.defaultUtm?.content ?? '' })
  dialog.value = true
}
function body() {
  return { name: form.name.trim(), description: form.description.trim() || null, owner: form.owner.trim() || null,
    startUtc: toL4Iso(form.startUtc), endUtc: toL4Iso(form.endUtc),
    tags: form.tags.split(',').map((x: string) => x.trim()).filter(Boolean), goals: form.goals.split(',').map((x: string) => x.trim()).filter(Boolean),
    defaultUtm: { source: form.source || null, medium: form.medium || null, campaign: form.campaign || null, term: form.term || null, content: form.content || null, override: false } }
}
async function save() {
  if (busy.value) return
  busy.value = true; error.value = null
  try {
    if (editing.value) await $api(`${envBase.value}/link-campaigns/${editing.value.id}`, { method: 'PUT', headers: { 'If-Match': editing.value.etag }, body: body() })
    else await $api(`${envBase.value}/link-campaigns`, { method: 'POST', body: body() })
    dialog.value = false; showNotice(t('links.l4.campaigns.saved')); await load()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function duplicate(row: any) {
  if (busy.value) return
  busy.value = true; error.value = null
  try { await $api(`${envBase.value}/link-campaigns/${row.id}/duplicate`, { method: 'POST' }); showNotice(t('links.l4.campaigns.duplicated')); await load() }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function transition(row: any, action: string) {
  if (busy.value) return
  busy.value = true; error.value = null
  try { await $api(`${envBase.value}/link-campaigns/${row.id}/${action}`, { method: 'POST', headers: { 'If-Match': row.etag } }); showNotice(t('links.l4.campaigns.updated')); await load() }
  catch (e) { handleError(e) } finally { busy.value = false }
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.campaigns.title')" :subtitle="t('links.l4.campaigns.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l4.common.refresh') }}</VBtn>
      <VBtn v-if="canCampaigns && enterprise" color="primary" class="ms-2" prepend-icon="ri-add-line" data-testid="l4-campaign-create" @click="openCreate">{{ t('links.l4.campaigns.add') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="l4-campaigns-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !campaignsEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-campaigns-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canCampaigns" type="warning" variant="tonal" class="mb-3" data-testid="l4-campaigns-forbidden">{{ t('links.l4.common.forbidden') }}</VAlert>
    <VAlert v-if="canCampaigns && enterprise && campaignsEnabled" type="info" variant="tonal" density="compact" class="mb-3">{{ t('links.l4.campaigns.hint') }}</VAlert>

    <template v-if="canCampaigns && enterprise && campaignsEnabled">
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="l4-campaigns-table">
          <thead><tr><th scope="col">{{ t('links.l4.common.name') }}</th><th scope="col">{{ t('links.l4.campaigns.status') }}</th><th scope="col">{{ t('links.l4.campaigns.owner') }}</th><th scope="col">{{ t('links.l4.campaigns.schedule') }}</th><th scope="col">{{ t('links.l4.campaigns.utm') }}</th><th scope="col" /></tr></thead>
          <tbody>
            <tr v-for="row in campaigns" :key="row.id" :data-testid="`l4-campaign-row-${row.name}`">
              <td>{{ row.name }}<div class="text-caption text-medium-emphasis">{{ row.description }}</div></td>
              <td><VChip size="small" :color="row.status === 'Active' ? 'success' : row.status === 'Completed' ? 'primary' : row.status === 'Archived' ? 'default' : 'warning'" variant="tonal">{{ row.status }}</VChip></td>
              <td>{{ row.owner }}</td>
              <td class="text-caption">{{ row.startUtc ? formatL4Date(row.startUtc) : '—' }}<br>{{ row.endUtc ? formatL4Date(row.endUtc) : '—' }}</td>
              <td class="text-caption" dir="ltr">{{ [row.defaultUtm?.source, row.defaultUtm?.medium, row.defaultUtm?.campaign].filter(Boolean).join(' / ') || '—' }}</td>
              <td class="text-end text-no-wrap">
                <VBtn size="small" variant="tonal" data-testid="l4-campaign-open" @click="router.push({ name: 'links-campaigns-id', params: { id: row.id } })">{{ t('links.l4.campaigns.details') }}</VBtn>
                <VBtn size="small" variant="text" :disabled="row.status === 'Archived'" @click="openEdit(row)">{{ t('links.l4.common.edit') }}</VBtn>
                <VBtn size="small" variant="text" @click="duplicate(row)">{{ t('links.l4.campaigns.duplicate') }}</VBtn>
                <VBtn v-if="row.status === 'Draft' || row.status === 'Paused'" size="small" variant="text" color="success" @click="transition(row, row.startUtc && new Date(row.startUtc) > new Date() ? 'schedule' : 'activate')">{{ t('links.l4.campaigns.activate') }}</VBtn>
                <VBtn v-if="row.status === 'Active' || row.status === 'Scheduled'" size="small" variant="text" color="warning" @click="transition(row, 'pause')">{{ t('links.l4.campaigns.pause') }}</VBtn>
                <VBtn v-if="row.status === 'Active' || row.status === 'Paused'" size="small" variant="text" @click="transition(row, 'complete')">{{ t('links.l4.campaigns.complete') }}</VBtn>
                <VBtn v-if="row.status === 'Completed' || row.status === 'Paused'" size="small" variant="text" color="error" @click="transition(row, 'archive')">{{ t('links.l4.campaigns.archive') }}</VBtn>
              </td>
            </tr>
            <tr v-if="!campaigns.length"><td colspan="6" class="text-center text-medium-emphasis">{{ t('links.l4.common.empty') }}</td></tr>
          </tbody>
        </VTable>
      </div>
    </template>
  </TaraPageCard>

  <VDialog v-model="dialog" max-width="800">
    <VCard :title="editing ? t('links.l4.campaigns.editTitle') : t('links.l4.campaigns.addTitle')">
      <VCardText><VRow>
        <VCol cols="12" md="6"><VTextField v-model="form.name" :label="t('links.l4.common.name')" data-testid="l4-campaign-name" /></VCol>
        <VCol cols="12" md="6"><VTextField v-model="form.owner" :label="t('links.l4.campaigns.owner')" /></VCol>
        <VCol cols="12"><VTextField v-model="form.description" :label="t('links.l4.campaigns.description')" /></VCol>
        <VCol cols="6" md="3"><TaraDatePicker v-model="form.startUtc" type="datetime-local" :label="t('links.l4.campaigns.start')" /></VCol>
        <VCol cols="6" md="3"><TaraDatePicker v-model="form.endUtc" type="datetime-local" :label="t('links.l4.campaigns.end')" /></VCol>
        <VCol cols="6" md="3"><VTextField v-model="form.tags" :label="t('links.l4.campaigns.tags')" /></VCol>
        <VCol cols="6" md="3"><VTextField v-model="form.goals" :label="t('links.l4.campaigns.goals')" /></VCol>
        <VCol cols="12"><div class="text-subtitle-2">{{ t('links.l4.campaigns.defaultUtm') }}</div></VCol>
        <VCol cols="6" md="4"><VTextField v-model="form.source" label="utm_source" dir="ltr" data-testid="l4-campaign-utm-source" /></VCol>
        <VCol cols="6" md="4"><VTextField v-model="form.medium" label="utm_medium" dir="ltr" data-testid="l4-campaign-utm-medium" /></VCol>
        <VCol cols="6" md="4"><VTextField v-model="form.campaign" label="utm_campaign" dir="ltr" data-testid="l4-campaign-utm-campaign" /></VCol>
        <VCol cols="6" md="4"><VTextField v-model="form.term" label="utm_term" dir="ltr" /></VCol>
        <VCol cols="6" md="4"><VTextField v-model="form.content" label="utm_content" dir="ltr" /></VCol>
      </VRow></VCardText>
      <VCardActions><VSpacer /><VBtn variant="text" @click="dialog = false">{{ t('links.l4.common.cancel') }}</VBtn><VBtn color="primary" :loading="busy" data-testid="l4-campaign-save" @click="save">{{ t('links.l4.common.save') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>
</template>
