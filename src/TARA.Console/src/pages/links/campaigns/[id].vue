<script setup lang="ts">
import { formatL4Date, useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, router, environmentId, whenReady, watchEnvironment, error, notice, canCampaigns, enterprise, feature, envBase, links, init, busy, showNotice, handleError } = useLinkL4Base()
const route = useRoute()
const campaignId = String((route.params as { id?: string }).id ?? '')
const campaign = ref<any>(null)
const campaignLinks = ref<any[]>([])
const analytics = ref<any>(null)
const attachLinkId = ref('')
const applyUtm = ref(true)
const campaignsEnabled = feature('campaigns')

async function load() {
  if (!environmentId.value) return
  error.value = null
  try {
    await init(async () => {
      if (!campaignsEnabled.value || !canCampaigns.value) return
      campaign.value = await $api(`${envBase.value}/link-campaigns/${campaignId}`)
      campaignLinks.value = await $api(`${envBase.value}/link-campaigns/${campaignId}/links`)
      analytics.value = await $api(`${envBase.value}/link-campaigns/${campaignId}/analytics`)
    })
  }
  catch (e) { handleError(e) }
}
const linkItems = computed(() => links.value.filter(l => !campaignLinks.value.some(cl => cl.linkId === l.id)).map(l => ({ title: `${l.title} — ${l.shortUrl}`, value: l.id })))
async function attach() {
  if (busy.value || !attachLinkId.value) return
  busy.value = true; error.value = null
  try {
    await $api(`${envBase.value}/link-campaigns/${campaignId}/links`, { method: 'POST', body: { linkIds: [attachLinkId.value], applyDefaultUtm: applyUtm.value } })
    attachLinkId.value = ''; showNotice(t('links.l4.campaigns.linkAttached')); await load()
  }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function detach(linkId: string) {
  if (busy.value) return
  busy.value = true; error.value = null
  try { await $api(`${envBase.value}/link-campaigns/${campaignId}/links/${linkId}`, { method: 'DELETE' }); await load() }
  catch (e) { handleError(e) } finally { busy.value = false }
}
async function applyDefaultUtm() {
  if (busy.value) return
  busy.value = true; error.value = null
  try { await $api(`${envBase.value}/link-campaigns/${campaignId}/utm/apply`, { method: 'POST' }); showNotice(t('links.l4.campaigns.utmApplied')); await load() }
  catch (e) { handleError(e) } finally { busy.value = false }
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="campaign?.name ?? t('links.l4.campaigns.detailsTitle')" :subtitle="t('links.l4.campaigns.detailsSubtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-arrow-go-back-line" @click="router.push({ name: 'links-campaigns' })">{{ t('links.l4.common.back') }}</VBtn>
      <VBtn variant="tonal" class="ms-2" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l4.common.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !campaignsEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-campaign-details-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canCampaigns" type="warning" variant="tonal" class="mb-3">{{ t('links.l4.common.forbidden') }}</VAlert>

    <template v-if="canCampaigns && enterprise && campaignsEnabled && campaign">
      <VRow class="mb-3">
        <VCol cols="12" md="8"><VCard variant="tonal" class="pa-4 h-100">
          <div class="d-flex flex-wrap align-center ga-2"><VChip variant="tonal" color="primary">{{ campaign.status }}</VChip><strong>{{ campaign.name }}</strong></div>
          <div class="text-body-2 mt-2">{{ campaign.description }}</div>
          <div class="text-caption mt-2">{{ t('links.l4.campaigns.owner') }}: {{ campaign.owner }} · {{ formatL4Date(campaign.startUtc) }} → {{ formatL4Date(campaign.endUtc) }}</div>
          <div class="text-caption" dir="ltr">UTM: {{ [campaign.defaultUtm?.source, campaign.defaultUtm?.medium, campaign.defaultUtm?.campaign, campaign.defaultUtm?.term, campaign.defaultUtm?.content].filter(Boolean).join(' / ') || '—' }}</div>
        </VCard></VCol>
        <VCol cols="12" md="4"><VCard variant="tonal" class="pa-4 h-100">
          <div class="text-caption">{{ t('links.l4.campaigns.attachLink') }}</div>
          <VSelect v-model="attachLinkId" :items="linkItems" :label="t('links.l4.common.link')" density="compact" class="mt-2" data-testid="l4-campaign-attach-select" />
          <VSwitch v-model="applyUtm" :label="t('links.l4.campaigns.applyUtm')" density="compact" hide-details />
          <VBtn color="primary" class="mt-2" :loading="busy" :disabled="!attachLinkId" data-testid="l4-campaign-attach" @click="attach">{{ t('links.l4.campaigns.attach') }}</VBtn>
          <VBtn variant="tonal" class="mt-2 ms-2" :loading="busy" data-testid="l4-campaign-apply-utm" @click="applyDefaultUtm">{{ t('links.l4.campaigns.applyUtmAll') }}</VBtn>
        </VCard></VCol>
      </VRow>

      <TaraPageCard :title="t('links.l4.campaigns.attachedLinks')" class="mb-4">
        <div class="tara-table-responsive">
          <VTable density="compact" data-testid="l4-campaign-links-table">
            <thead><tr><th scope="col">{{ t('links.l4.common.link') }}</th><th scope="col">{{ t('links.l4.campaigns.shortUrl') }}</th><th scope="col">{{ t('links.l4.campaigns.status') }}</th><th scope="col" /></tr></thead>
            <tbody>
              <tr v-for="l in campaignLinks" :key="l.linkId"><td>{{ l.title }}</td><td dir="ltr">{{ l.shortUrl }}</td><td>{{ l.status }}</td><td class="text-end"><VBtn size="small" variant="text" color="error" @click="detach(l.linkId)">{{ t('links.l4.campaigns.detach') }}</VBtn></td></tr>
              <tr v-if="!campaignLinks.length"><td colspan="4" class="text-center text-medium-emphasis">{{ t('links.l4.common.empty') }}</td></tr>
            </tbody>
          </VTable>
        </div>
      </TaraPageCard>

      <TaraPageCard v-if="analytics" :title="t('links.l4.campaigns.analytics')">
        <VAlert :type="analytics.conversionAvailable ? 'info' : 'warning'" variant="tonal" density="compact" class="mb-3" data-testid="l4-campaign-conversion-note">{{ analytics.conversionNote }}</VAlert>
        <VRow>
          <VCol v-for="card in [
            { label: t('links.l4.campaigns.totalClicks'), value: analytics.totalClicks, testid: 'l4-campaign-clicks' },
            { label: t('links.l4.campaigns.validRedirects'), value: analytics.validRedirects, testid: 'l4-campaign-redirects' },
            { label: t('links.l4.campaigns.uniqueVisitors'), value: analytics.estimatedUniqueVisitors, testid: 'l4-campaign-unique' },
            { label: t('links.l4.campaigns.conversions'), value: analytics.conversionAvailable ? analytics.conversions : t('links.l4.common.notAvailable'), testid: 'l4-campaign-conversions' },
            { label: t('links.l4.campaigns.conversionRate'), value: analytics.conversionRatePercent != null ? `${analytics.conversionRatePercent}%` : t('links.l4.common.notAvailable'), testid: 'l4-campaign-conversion-rate' },
            { label: t('links.l4.campaigns.activeLinks'), value: `${analytics.activeLinks}/${analytics.totalLinks}`, testid: 'l4-campaign-active-links' },
          ]" :key="card.testid" cols="6" md="2">
            <VCard variant="tonal" class="pa-3 h-100"><div class="text-caption">{{ card.label }}</div><div class="text-h6" :data-testid="card.testid">{{ card.value }}</div></VCard>
          </VCol>
        </VRow>
        <VRow class="mt-3">
          <VCol v-for="section in [
            { title: t('links.l4.campaigns.byDevice'), rows: analytics.byDevice, testid: 'l4-campaign-by-device' },
            { title: t('links.l4.campaigns.byReferrer'), rows: analytics.byReferrer, testid: 'l4-campaign-by-referrer' },
            { title: t('links.l4.campaigns.byUtm'), rows: analytics.byUtmCampaign, testid: 'l4-campaign-by-utm' },
            { title: t('links.l4.campaigns.byCountry'), rows: analytics.byCountry, testid: 'l4-campaign-by-country' },
          ]" :key="section.testid" cols="12" md="3">
            <div class="text-subtitle-2 mb-1">{{ section.title }}</div>
            <div v-for="row in section.rows" :key="row.name" class="d-flex justify-space-between text-caption" :data-testid="section.testid"><span>{{ row.name }}</span><span>{{ row.clicks }}</span></div>
            <div v-if="!section.rows.length" class="text-caption text-medium-emphasis">{{ t('links.l4.common.empty') }}</div>
          </VCol>
        </VRow>
      </TaraPageCard>
    </template>
  </TaraPageCard>
</template>
