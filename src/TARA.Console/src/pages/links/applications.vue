<script setup lang="ts">
import { toL4Iso, useLinkL4Base, formatL4Date } from '@/composables/useLinkL4'

const { linkCaps, loading, t, environmentId, whenReady, watchEnvironment, error, notice, canView, canUpdate, enterprise, feature, envBase, init, busy, links, loadLinks, showNotice, handleError } = useLinkL4Base()
const applications = ref<any[]>([])
const domains = ref<any[]>([])
const filteredLinks = ref<any[]>([])
const filter = reactive({ applicationId: '', owner: '' })
const dialog = ref(false)
const editing = ref<any>(null)
const assignDialog = ref(false)
const assignTarget = ref<any>(null)
const assignForm = reactive({ applicationId: '', owner: '', etag: '' })
const appEnabled = feature('applications')
const form = reactive<any>(empty())

function empty() { return { name: '', externalKey: '', owner: '', defaultDomainId: '', defaultPolicyId: '' } }

async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => {
      if (!appEnabled.value) return
      applications.value = await $api(`${envBase.value}/link-applications`)
      domains.value = await $api(`${envBase.value}/link-domains`).catch(() => [])
      await filterLinks()
    })
  }
  catch (e) { handleError(e) }
}
async function filterLinks() {
  if (!environmentId.value) return
  const query: Record<string, unknown> = { status: 'all', page: 1, pageSize: 100 }
  if (filter.applicationId) query.applicationId = filter.applicationId
  if (filter.owner) query.owner = filter.owner
  const page = await $api<{ items: any[] }>(`${envBase.value}/links`, { query })
  filteredLinks.value = page.items ?? []
}
function openCreate() { editing.value = null; Object.assign(form, empty()); dialog.value = true }
function openEdit(row: any) {
  editing.value = row
  Object.assign(form, { name: row.name, externalKey: row.externalKey ?? '', owner: row.owner, defaultDomainId: row.defaultDomainId ?? '', defaultPolicyId: row.defaultPolicyId ?? '' })
  dialog.value = true
}
async function save() {
  if (busy.value) return
  busy.value = true; error.value = null
  try {
    const body = { name: form.name.trim(), externalKey: form.externalKey.trim() || null, owner: form.owner.trim() || null,
      defaultDomainId: form.defaultDomainId || null, defaultPolicyId: form.defaultPolicyId || null }
    if (editing.value) await $api(`${envBase.value}/link-applications/${editing.value.id}`, { method: 'PUT', headers: { 'If-Match': editing.value.etag }, body })
    else await $api(`${envBase.value}/link-applications`, { method: 'POST', body })
    dialog.value = false; showNotice(t('links.l4.applications.saved')); await load()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function openAssign(link: any) {
  error.value = null
  try {
    const ownership = await $api<any>(`${envBase.value}/links/${link.id}/ownership`)
    assignTarget.value = link
    assignForm.applicationId = ownership.applicationId ?? ''
    assignForm.owner = ownership.owner ?? ''
    assignForm.etag = ownership.etag
    assignDialog.value = true
  }
  catch (e) { handleError(e) }
}
async function saveAssign() {
  if (busy.value || !assignTarget.value) return
  busy.value = true; error.value = null
  try {
    await $api(`${envBase.value}/links/${assignTarget.value.id}/ownership`, { method: 'PUT', headers: { 'If-Match': assignForm.etag },
      body: { applicationId: assignForm.applicationId || null, clearApplication: !assignForm.applicationId, owner: assignForm.owner.trim() || null } })
    assignDialog.value = false; showNotice(t('links.l4.applications.assigned')); await load()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
function applicationName(id?: string | null) { return applications.value.find(a => a.id === id)?.name ?? '—' }
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.applications.title')" :subtitle="t('links.l4.applications.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l4.common.refresh') }}</VBtn>
      <VBtn v-if="canUpdate && enterprise" color="primary" class="ms-2" prepend-icon="ri-add-line" data-testid="l4-app-create" @click="openCreate">{{ t('links.l4.applications.add') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !appEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-apps-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canView" type="warning" variant="tonal" class="mb-3">{{ t('links.l4.common.forbidden') }}</VAlert>

    <template v-if="canView && enterprise && appEnabled">
      <TaraPageCard :title="t('links.l4.applications.listTitle')" class="mb-4">
        <div class="tara-table-responsive">
          <VTable density="compact" data-testid="l4-apps-table">
            <thead><tr><th scope="col">{{ t('links.l4.common.name') }}</th><th scope="col">{{ t('links.l4.applications.externalKey') }}</th><th scope="col">{{ t('links.l4.applications.owner') }}</th><th scope="col">{{ t('links.l4.applications.defaultDomain') }}</th><th scope="col" /></tr></thead>
            <tbody>
              <tr v-for="app in applications" :key="app.id" :data-testid="`l4-app-row-${app.name}`">
                <td>{{ app.name }}</td><td dir="ltr">{{ app.externalKey ?? '—' }}</td><td>{{ app.owner }}</td><td>{{ domains.find(d => d.id === app.defaultDomainId)?.host ?? '—' }}</td>
                <td class="text-end"><VBtn size="small" variant="text" :disabled="!canUpdate" data-testid="l4-app-edit" @click="openEdit(app)">{{ t('links.l4.common.edit') }}</VBtn></td>
              </tr>
              <tr v-if="!applications.length"><td colspan="5" class="text-center text-medium-emphasis">{{ t('links.l4.common.empty') }}</td></tr>
            </tbody>
          </VTable>
        </div>
      </TaraPageCard>

      <TaraPageCard :title="t('links.l4.applications.linksTitle')">
        <VRow class="mb-2">
          <VCol cols="12" md="4"><VSelect v-model="filter.applicationId" :items="[{ title: t('links.l4.applications.allApps'), value: '' }, ...applications.map(a => ({ title: a.name, value: a.id }))]" :label="t('links.l4.common.application')" data-testid="l4-app-filter" /></VCol>
          <VCol cols="12" md="4"><VTextField v-model="filter.owner" :label="t('links.l4.applications.owner')" data-testid="l4-owner-filter" /></VCol>
          <VCol cols="12" md="4" class="d-flex align-center"><VBtn color="primary" data-testid="l4-apps-filter-apply" @click="filterLinks">{{ t('links.l4.common.filter') }}</VBtn></VCol>
        </VRow>
        <div class="tara-table-responsive">
          <VTable density="compact" data-testid="l4-app-links-table">
            <thead><tr><th scope="col">{{ t('links.l4.applications.link') }}</th><th scope="col">{{ t('links.l4.common.application') }}</th><th scope="col">{{ t('links.l4.applications.owner') }}</th><th scope="col">{{ t('links.l4.applications.status') }}</th><th scope="col" /></tr></thead>
            <tbody>
              <tr v-for="link in filteredLinks" :key="link.id">
                <td>{{ link.title }}</td><td>{{ applicationName(link.applicationId) }}</td><td>{{ link.owner ?? '—' }}</td><td>{{ link.status }}</td>
                <td class="text-end"><VBtn size="small" variant="text" :disabled="!canUpdate" data-testid="l4-ownership-edit" @click="openAssign(link)">{{ t('links.l4.applications.assign') }}</VBtn></td>
              </tr>
              <tr v-if="!filteredLinks.length"><td colspan="5" class="text-center text-medium-emphasis">{{ t('links.l4.common.empty') }}</td></tr>
            </tbody>
          </VTable>
        </div>
      </TaraPageCard>
    </template>
  </TaraPageCard>

  <VDialog v-model="dialog" max-width="620">
    <VCard :title="editing ? t('links.l4.applications.editTitle') : t('links.l4.applications.addTitle')">
      <VCardText><VRow>
        <VCol cols="12" md="6"><VTextField v-model="form.name" :label="t('links.l4.common.name')" data-testid="l4-app-name" /></VCol>
        <VCol cols="12" md="6"><VTextField v-model="form.externalKey" :label="t('links.l4.applications.externalKey')" dir="ltr" data-testid="l4-app-external-key" /></VCol>
        <VCol cols="12" md="6"><VTextField v-model="form.owner" :label="t('links.l4.applications.owner')" data-testid="l4-app-owner" /></VCol>
        <VCol cols="12" md="6"><VSelect v-model="form.defaultDomainId" :items="domains.map(d => ({ title: d.host, value: d.id }))" :label="t('links.l4.applications.defaultDomain')" clearable /></VCol>
      </VRow></VCardText>
      <VCardActions><VSpacer /><VBtn variant="text" @click="dialog = false">{{ t('links.l4.common.cancel') }}</VBtn><VBtn color="primary" :loading="busy" data-testid="l4-app-save" @click="save">{{ t('links.l4.common.save') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>

  <VDialog v-model="assignDialog" max-width="560">
    <VCard :title="t('links.l4.applications.assignTitle')">
      <VCardText>
        <div class="text-body-2 mb-2">{{ assignTarget?.title }}</div>
        <VSelect v-model="assignForm.applicationId" :items="[{ title: t('links.l4.common.none'), value: '' }, ...applications.map(a => ({ title: a.name, value: a.id }))]" :label="t('links.l4.common.application')" data-testid="l4-ownership-app" />
        <VTextField v-model="assignForm.owner" :label="t('links.l4.applications.owner')" data-testid="l4-ownership-owner" />
      </VCardText>
      <VCardActions><VSpacer /><VBtn variant="text" @click="assignDialog = false">{{ t('links.l4.common.cancel') }}</VBtn><VBtn color="primary" :loading="busy" data-testid="l4-ownership-save" @click="saveAssign">{{ t('links.l4.common.save') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>
</template>
