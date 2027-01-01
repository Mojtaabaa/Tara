<script setup lang="ts">
import { splitL4, useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, environmentId, whenReady, watchEnvironment, error, notice, canTenantManage, enterprise, feature, envBase, init, busy, showNotice, handleError } = useLinkL4Base()
const policies = ref<any[]>([])
const history = ref<any[]>([])
const dialog = ref(false)
const editing = ref<any>(null)
const policiesEnabled = feature('enterprisePolicies')
const form = reactive<any>(emptyForm())
const historyDialog = ref(false)

function emptyForm() {
  return { id: '', etag: null, name: '', tenantId: '', serviceEnabled: true, defaultDomainId: '', defaultExpirationDays: null,
    maxActiveLinks: null, maxLinksPerMinute: null, maxCustomDomains: null, maxBulkImportRows: null, apiRequestsPerMinute: null,
    qrGenerationsPerMonth: null, analyticsExportsPerMonth: null, maxWebhooks: null, maxDestinationsPerLink: null,
    maxRulesPerLink: null, maxLinkLifetimeDays: null, allowedDestinationDomains: '', blockedDestinationDomains: '',
    allowedRedirectStatusCodes: '', allowedFeatures: '', analyticsEventsPerDay: null, analyticsRetentionDays: null }
}
function toForm(row: any) {
  return { ...row, etag: row.etag, tenantId: row.tenantId ?? '', defaultDomainId: row.defaultDomainId ?? '',
    allowedDestinationDomains: (row.allowedDestinationDomains ?? []).join(', '),
    blockedDestinationDomains: (row.blockedDestinationDomains ?? []).join(', '),
    allowedRedirectStatusCodes: (row.allowedRedirectStatusCodes ?? []).join(', '),
    allowedFeatures: (row.allowedFeatures ?? []).join(', ') }
}
function payload() {
  return {
    name: form.name || null, tenantId: form.tenantId || null, serviceEnabled: form.serviceEnabled,
    defaultDomainId: form.defaultDomainId || null, defaultExpirationDays: form.defaultExpirationDays ?? null,
    maxActiveLinks: form.maxActiveLinks ?? null, maxLinksPerMinute: form.maxLinksPerMinute ?? null,
    maxCustomDomains: form.maxCustomDomains ?? null, maxBulkImportRows: form.maxBulkImportRows ?? null,
    apiRequestsPerMinute: form.apiRequestsPerMinute ?? null, qrGenerationsPerMonth: form.qrGenerationsPerMonth ?? null,
    analyticsExportsPerMonth: form.analyticsExportsPerMonth ?? null, maxWebhooks: form.maxWebhooks ?? null,
    maxDestinationsPerLink: form.maxDestinationsPerLink ?? null, maxRulesPerLink: form.maxRulesPerLink ?? null,
    maxLinkLifetimeDays: form.maxLinkLifetimeDays ?? null,
    allowedDestinationDomains: splitL4(form.allowedDestinationDomains), blockedDestinationDomains: splitL4(form.blockedDestinationDomains),
    allowedRedirectStatusCodes: splitL4(form.allowedRedirectStatusCodes).map(Number).filter((n: number) => !Number.isNaN(n)),
    allowedFeatures: splitL4(form.allowedFeatures),
    analyticsEventsPerDay: form.analyticsEventsPerDay ?? null, analyticsRetentionDays: form.analyticsRetentionDays ?? null,
  }
}
async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => {
      if (!policiesEnabled.value || !canTenantManage.value) return
      policies.value = await $api(`${envBase.value}/link-enterprise-policies`)
      history.value = await $api(`${envBase.value}/link-routing/history`, { query: { page: 1, pageSize: 10 } }).catch(() => [])
    })
  }
  catch (e) { handleError(e) }
}
function openCreate() { editing.value = null; Object.assign(form, emptyForm()); dialog.value = true }
function openEdit(row: any) { editing.value = row; Object.assign(form, toForm(row)); dialog.value = true }
async function save() {
  if (busy.value) return
  busy.value = true; error.value = null
  try {
    if (editing.value) {
      await $api(`${envBase.value}/link-enterprise-policies/${form.id}`, { method: 'PUT', headers: { 'If-Match': form.etag }, body: payload() })
    }
    else {
      await $api(`${envBase.value}/link-enterprise-policies`, { method: 'POST', body: payload() })
    }
    dialog.value = false; showNotice(t('links.l4.policies.saved')); await load()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function remove(row: any) {
  if (busy.value) return
  busy.value = true; error.value = null
  try {
    await $api(`${envBase.value}/link-enterprise-policies/${row.id}`, { method: 'DELETE', headers: { 'If-Match': row.etag } })
    showNotice(t('links.l4.policies.deleted')); await load()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.policies.title')" :subtitle="t('links.l4.policies.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l4.common.refresh') }}</VBtn>
      <VBtn v-if="canTenantManage && enterprise" color="primary" class="ms-2" prepend-icon="ri-add-line" data-testid="l4-policy-create" @click="openCreate">{{ t('links.l4.policies.add') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="l4-policies-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !policiesEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-policies-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canTenantManage" type="warning" variant="tonal" class="mb-3" data-testid="l4-policies-forbidden">{{ t('links.l4.common.forbidden') }}</VAlert>

    <template v-if="canTenantManage && enterprise && policiesEnabled">
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="l4-policies-table">
          <thead><tr><th scope="col">{{ t('links.l4.common.name') }}</th><th scope="col">{{ t('links.l4.common.scope') }}</th><th scope="col">{{ t('links.l4.policies.service') }}</th><th scope="col">{{ t('links.l4.policies.maxActive') }}</th><th scope="col">{{ t('links.l4.policies.maxDest') }}</th><th scope="col">{{ t('links.l4.policies.maxRules') }}</th><th scope="col">{{ t('links.l4.policies.maxWebhooks') }}</th><th scope="col">{{ t('links.l4.policies.lifetime') }}</th><th scope="col" /></tr></thead>
          <tbody>
            <tr v-for="row in policies" :key="row.id" :data-testid="`l4-policy-row-${row.name}`">
              <td>{{ row.name ?? '—' }}</td><td>{{ row.tenantId ?? t('links.l4.common.environment') }}</td>
              <td><VChip size="small" :color="row.serviceEnabled ? 'success' : 'error'" variant="tonal">{{ row.serviceEnabled ? t('links.l4.common.enabled') : t('links.l4.common.disabledState') }}</VChip></td>
              <td>{{ row.maxActiveLinks ?? '∞' }}</td><td>{{ row.maxDestinationsPerLink ?? '∞' }}</td><td>{{ row.maxRulesPerLink ?? '∞' }}</td>
              <td>{{ row.maxWebhooks ?? '∞' }}</td><td>{{ row.maxLinkLifetimeDays ?? '∞' }}</td>
              <td class="text-end text-no-wrap">
                <VBtn size="small" variant="text" data-testid="l4-policy-edit" @click="openEdit(row)">{{ t('links.l4.common.edit') }}</VBtn>
                <VBtn size="small" variant="text" color="error" @click="remove(row)">{{ t('links.l4.common.delete') }}</VBtn>
              </td>
            </tr>
            <tr v-if="!policies.length"><td colspan="9" class="text-center text-medium-emphasis">{{ t('links.l4.common.empty') }}</td></tr>
          </tbody>
        </VTable>
      </div>
    </template>
  </TaraPageCard>

  <VDialog v-model="dialog" max-width="900">
    <VCard :title="editing ? t('links.l4.policies.editTitle') : t('links.l4.policies.addTitle')">
      <VCardText>
        <VRow>
          <VCol cols="12" md="6"><VTextField v-model="form.name" :label="t('links.l4.common.name')" data-testid="l4-policy-name" /></VCol>
          <VCol cols="12" md="6"><VTextField v-model="form.tenantId" :label="t('links.l4.policies.tenantIdOptional')" :disabled="!!editing" dir="ltr" /></VCol>
          <VCol cols="12" md="4"><VSwitch v-model="form.serviceEnabled" :label="t('links.l4.policies.service')" data-testid="l4-policy-service" /></VCol>
          <VCol cols="12" md="4"><VTextField v-model="form.defaultDomainId" :label="t('links.l4.policies.defaultDomain')" dir="ltr" /></VCol>
          <VCol cols="6" md="4"><VTextField v-model.number="form.defaultExpirationDays" type="number" :label="t('links.l4.policies.defaultExpiryDays')" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="form.maxActiveLinks" type="number" :label="t('links.l4.policies.maxActive')" data-testid="l4-policy-max-links" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="form.maxLinksPerMinute" type="number" :label="t('links.l4.policies.maxLinksPerMinute')" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="form.maxCustomDomains" type="number" :label="t('links.l4.policies.maxDomains')" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="form.maxBulkImportRows" type="number" :label="t('links.l4.policies.maxBulkRows')" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="form.apiRequestsPerMinute" type="number" :label="t('links.l4.policies.apiPerMinute')" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="form.qrGenerationsPerMonth" type="number" :label="t('links.l4.policies.qrPerMonth')" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="form.analyticsExportsPerMonth" type="number" :label="t('links.l4.policies.exportsPerMonth')" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="form.maxWebhooks" type="number" :label="t('links.l4.policies.maxWebhooks')" data-testid="l4-policy-max-webhooks" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="form.maxDestinationsPerLink" type="number" :label="t('links.l4.policies.maxDest')" data-testid="l4-policy-max-dest" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="form.maxRulesPerLink" type="number" :label="t('links.l4.policies.maxRules')" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model.number="form.maxLinkLifetimeDays" type="number" :label="t('links.l4.policies.lifetime')" /></VCol>
          <VCol cols="12" md="6"><VTextField v-model="form.allowedDestinationDomains" :label="t('links.l4.policies.allowedDomains')" dir="ltr" /></VCol>
          <VCol cols="12" md="6"><VTextField v-model="form.blockedDestinationDomains" :label="t('links.l4.policies.blockedDomains')" dir="ltr" data-testid="l4-policy-blocked" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model="form.allowedRedirectStatusCodes" :label="t('links.l4.policies.redirectCodes')" dir="ltr" /></VCol>
          <VCol cols="6" md="5"><VTextField v-model="form.allowedFeatures" :label="t('links.l4.policies.allowedFeatures')" dir="ltr" /></VCol>
          <VCol cols="6" md="2"><VTextField v-model.number="form.analyticsRetentionDays" type="number" :label="t('links.l4.policies.retentionDays')" /></VCol>
          <VCol cols="6" md="2"><VTextField v-model.number="form.analyticsEventsPerDay" type="number" :label="t('links.l4.policies.eventsPerDay')" /></VCol>
        </VRow>
      </VCardText>
      <VCardActions><VSpacer /><VBtn variant="text" @click="dialog = false">{{ t('links.l4.common.cancel') }}</VBtn><VBtn color="primary" :loading="busy" data-testid="l4-policy-save" @click="save">{{ t('links.l4.common.save') }}</VBtn></VCardActions>
    </VCard>
  </VDialog>

  <VDialog v-model="historyDialog" max-width="720">
    <VCard :title="t('links.l4.policies.history')"><VCardText>
      <div v-for="row in history" :key="row.id" class="text-caption py-1">{{ row.action }} — {{ row.summary }}</div>
    </VCardText><VCardActions><VSpacer /><VBtn variant="text" @click="historyDialog = false">{{ t('links.l4.common.close') }}</VBtn></VCardActions></VCard>
  </VDialog>
</template>
