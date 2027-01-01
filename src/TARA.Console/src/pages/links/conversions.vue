<script setup lang="ts">
import { formatL4Date, useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, environmentId, whenReady, watchEnvironment, error, notice, canAnalytics, canUpdate, canCampaigns, enterprise, feature, envBase, init, busy, links, showNotice, handleError } = useLinkL4Base()
const conversions = ref<any[]>([])
const campaigns = ref<any[]>([])
const conversionsEnabled = feature('conversions')
const campaignsEnabled = feature('campaigns')
const form = reactive({ goalType: 'Registration', visitorKey: '', linkId: '', campaignId: '', externalConversionId: '', value: '', attributionModel: 'last_click', occurredUtc: '', idempotencyKey: '' })
const filter = reactive({ linkId: '', campaignId: '' })
const linkItems = computed(() => [{ title: t('links.l4.common.none'), value: '' }, ...links.value.map(l => ({ title: l.title, value: l.id }))])
const campaignItems = computed(() => [{ title: t('links.l4.common.none'), value: '' }, ...campaigns.value.map(c => ({ title: c.name, value: c.id }))])

async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => {
      if (!conversionsEnabled.value || !canAnalytics.value) return
      if (canCampaigns.value && campaignsEnabled.value) campaigns.value = await $api(`${envBase.value}/link-campaigns`).catch(() => [])
      await loadConversions()
    })
  }
  catch (e) { handleError(e) }
}
async function loadConversions() {
  const query: Record<string, unknown> = { page: 1, pageSize: 100 }
  if (filter.linkId) query.linkId = filter.linkId
  if (filter.campaignId) query.campaignId = filter.campaignId
  conversions.value = await $api(`${envBase.value}/link-conversions`, { query })
}
async function record() {
  if (busy.value) return
  busy.value = true; error.value = null
  try {
    await $api(`${envBase.value}/link-conversions`, { method: 'POST', body: {
      goalType: form.goalType.trim(), visitorKey: form.visitorKey.trim(), linkId: form.linkId || null, campaignId: form.campaignId || null,
      externalConversionId: form.externalConversionId.trim() || null, value: form.value.trim() || null,
      attributionModel: form.attributionModel, occurredUtc: form.occurredUtc ? new Date(form.occurredUtc).toISOString() : null,
      idempotencyKey: form.idempotencyKey.trim() || null } })
    showNotice(t('links.l4.conversions.recorded')); form.visitorKey = ''; form.externalConversionId = ''; form.value = ''; form.idempotencyKey = ''
    await loadConversions()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.conversions.title')" :subtitle="t('links.l4.conversions.subtitle')" :loading="loading">
    <template #actions><VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l4.common.refresh') }}</VBtn></template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="l4-conversions-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !conversionsEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-conversions-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canAnalytics" type="warning" variant="tonal" class="mb-3">{{ t('links.l4.common.forbidden') }}</VAlert>
    <VAlert v-if="canAnalytics && enterprise && conversionsEnabled" type="info" variant="tonal" density="compact" class="mb-3">{{ t('links.l4.conversions.hint') }}</VAlert>

    <template v-if="canAnalytics && enterprise && conversionsEnabled">
      <TaraPageCard v-if="canUpdate" :title="t('links.l4.conversions.recordTitle')" class="mb-4">
        <VRow>
          <VCol cols="6" md="2"><VTextField v-model="form.goalType" :label="t('links.l4.conversions.goalType')" data-testid="l4-conversion-goal" /></VCol>
          <VCol cols="6" md="2"><VTextField v-model="form.visitorKey" :label="t('links.l4.conversions.visitorKey')" dir="ltr" data-testid="l4-conversion-visitor" /></VCol>
          <VCol cols="6" md="2"><VSelect v-model="form.linkId" :items="linkItems" :label="t('links.l4.common.link')" density="compact" data-testid="l4-conversion-link" /></VCol>
          <VCol cols="6" md="2"><VSelect v-model="form.campaignId" :items="campaignItems" :label="t('links.l4.campaigns.campaign')" density="compact" data-testid="l4-conversion-campaign" /></VCol>
          <VCol cols="6" md="2"><VTextField v-model="form.externalConversionId" :label="t('links.l4.conversions.externalId')" dir="ltr" data-testid="l4-conversion-external" /></VCol>
          <VCol cols="6" md="2"><VTextField v-model="form.value" :label="t('links.l4.conversions.value')" dir="ltr" /></VCol>
          <VCol cols="6" md="3"><VSelect v-model="form.attributionModel" :items="['last_click', 'first_click']" :label="t('links.l4.conversions.attribution')" data-testid="l4-conversion-model" /></VCol>
          <VCol cols="6" md="3"><TaraDatePicker v-model="form.occurredUtc" type="datetime-local" :label="t('links.l4.conversions.occurred')" /></VCol>
          <VCol cols="6" md="3"><VTextField v-model="form.idempotencyKey" :label="t('links.l4.conversions.idempotency')" dir="ltr" /></VCol>
          <VCol cols="6" md="3" class="d-flex align-center"><VBtn color="primary" :loading="busy" data-testid="l4-conversion-record" @click="record">{{ t('links.l4.conversions.record') }}</VBtn></VCol>
        </VRow>
      </TaraPageCard>

      <TaraPageCard :title="t('links.l4.conversions.listTitle')">
        <VRow class="mb-2">
          <VCol cols="12" md="4"><VSelect v-model="filter.linkId" :items="linkItems" :label="t('links.l4.common.link')" data-testid="l4-conversion-filter-link" /></VCol>
          <VCol cols="12" md="4"><VSelect v-model="filter.campaignId" :items="campaignItems" :label="t('links.l4.campaigns.campaign')" /></VCol>
          <VCol cols="12" md="4"><VBtn variant="tonal" data-testid="l4-conversion-filter-apply" @click="loadConversions">{{ t('links.l4.common.filter') }}</VBtn></VCol>
        </VRow>
        <div class="tara-table-responsive">
          <VTable density="compact" data-testid="l4-conversions-table">
            <thead><tr><th scope="col">{{ t('links.l4.common.time') }}</th><th scope="col">{{ t('links.l4.conversions.goalType') }}</th><th scope="col">{{ t('links.l4.conversions.externalId') }}</th><th scope="col">{{ t('links.l4.common.link') }}</th><th scope="col">{{ t('links.l4.campaigns.campaign') }}</th><th scope="col">{{ t('links.l4.experiments.variant') }}</th><th scope="col">{{ t('links.l4.conversions.attribution') }}</th><th scope="col">{{ t('links.l4.conversions.late') }}</th></tr></thead>
            <tbody>
              <tr v-for="row in conversions" :key="row.id">
                <td class="text-caption">{{ formatL4Date(row.occurredUtc) }}</td><td>{{ row.goalType }}</td><td dir="ltr" class="text-caption">{{ row.externalConversionId ?? '—' }}</td>
                <td dir="ltr" class="text-caption">{{ row.linkId?.slice(0, 8) ?? '—' }}</td><td dir="ltr" class="text-caption">{{ row.campaignId?.slice(0, 8) ?? '—' }}</td>
                <td dir="ltr" class="text-caption">{{ row.variantId?.slice(0, 8) ?? '—' }}</td><td>{{ row.attributionModel }}</td>
                <td><VChip v-if="row.isLate" size="small" color="warning" variant="tonal">{{ t('links.l4.common.yes') }}</VChip><span v-else>—</span></td>
              </tr>
              <tr v-if="!conversions.length"><td colspan="8" class="text-center text-medium-emphasis">{{ t('links.l4.common.empty') }}</td></tr>
            </tbody>
          </VTable>
        </div>
      </TaraPageCard>
    </template>
  </TaraPageCard>
</template>
