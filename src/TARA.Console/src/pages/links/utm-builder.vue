<script setup lang="ts">
import { useLinkL4Base } from '@/composables/useLinkL4'

const { linkCaps, loading, t, environmentId, whenReady, watchEnvironment, error, canCampaigns, enterprise, feature, envBase, showNotice, handleError } = useLinkL4Base()
const campaigns = ref<any[]>([])
const campaignsEnabled = feature('campaigns')
const form = reactive({ baseUrl: 'https://dest.example.test/landing', existingQuery: '', preserveExisting: true,
  source: '', medium: '', campaign: '', term: '', content: '', override: false, templateId: '' })
const result = ref<any>(null)
const previewUrl = computed(() => {
  try { const u = new URL(form.baseUrl); return `${u.origin}${u.pathname}` } catch { return '' }
})
async function load() {
  if (!environmentId.value) return
  try {
    await linkCaps.ensureLoaded()
    if (canCampaigns.value && enterprise.value && campaignsEnabled.value)
      campaigns.value = await $api(`${envBase.value}/link-campaigns`).catch(() => [])
  }
  catch (e) { handleError(e) }
}
function applyCampaignDefaults(id: string) {
  const c = campaigns.value.find(x => x.id === id)
  if (!c) return
  form.source = c.defaultUtm?.source ?? ''; form.medium = c.defaultUtm?.medium ?? ''; form.campaign = c.defaultUtm?.campaign ?? ''
  form.term = c.defaultUtm?.term ?? ''; form.content = c.defaultUtm?.content ?? ''
  if (!form.campaign && c.name) form.campaign = c.name.toLowerCase().replace(/[^a-z0-9]+/g, '-')
}
async function preview() {
  error.value = null
  try {
    const existing: Record<string, string> = {}
    for (const pair of form.existingQuery.split(/[\n,]/).map(x => x.trim()).filter(Boolean)) {
      const idx = pair.indexOf('='); if (idx > 0) existing[pair.slice(0, idx).trim()] = pair.slice(idx + 1).trim()
    }
    result.value = await $api<any>(`${envBase.value}/link-campaigns/utm/preview`, { method: 'POST', body: {
      baseUrl: form.baseUrl, existingQuery: existing, preserveExisting: form.preserveExisting,
      utm: { source: form.source || null, medium: form.medium || null, campaign: form.campaign || null, term: form.term || null, content: form.content || null, override: form.override } } })
  }
  catch (e) { handleError(e) }
}
async function copyUrl() {
  if (!result.value?.url) return
  try { await navigator.clipboard.writeText(result.value.url); showNotice(t('links.l4.utm.copied')) } catch { showNotice(result.value.url) }
}
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l4.utm.title')" :subtitle="t('links.l4.utm.subtitle')">
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VAlert v-if="linkCaps.loaded && (!enterprise || !campaignsEnabled)" type="info" variant="tonal" class="mb-3" data-testid="l4-utm-disabled">{{ t('links.l4.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && enterprise && !canCampaigns" type="warning" variant="tonal" class="mb-3">{{ t('links.l4.common.forbidden') }}</VAlert>
    <template v-if="canCampaigns && enterprise && campaignsEnabled">
      <VRow>
        <VCol cols="12" md="6">
          <VCard variant="tonal" class="pa-4">
            <VTextField v-model="form.baseUrl" :label="t('links.l4.utm.baseUrl')" dir="ltr" data-testid="l4-utm-base" />
            <VSelect v-model="form.templateId" :items="[{ title: t('links.l4.utm.noTemplate'), value: '' }, ...campaigns.map(c => ({ title: c.name, value: c.id }))]" :label="t('links.l4.utm.template')" @update:model-value="applyCampaignDefaults" />
            <VRow>
              <VCol cols="12" md="6"><VTextField v-model="form.source" label="utm_source" dir="ltr" data-testid="l4-utm-source" /></VCol>
              <VCol cols="12" md="6"><VTextField v-model="form.medium" label="utm_medium" dir="ltr" data-testid="l4-utm-medium" /></VCol>
              <VCol cols="12" md="6"><VTextField v-model="form.campaign" label="utm_campaign" dir="ltr" data-testid="l4-utm-campaign" /></VCol>
              <VCol cols="12" md="6"><VTextField v-model="form.term" label="utm_term" dir="ltr" /></VCol>
              <VCol cols="12" md="6"><VTextField v-model="form.content" label="utm_content" dir="ltr" /></VCol>
              <VCol cols="12" md="6" class="d-flex align-center"><VSwitch v-model="form.override" :label="t('links.l4.utm.override')" data-testid="l4-utm-override" /></VCol>
              <VCol cols="12"><VTextField v-model="form.existingQuery" :label="t('links.l4.utm.existingQuery')" :hint="t('links.l4.utm.existingHint')" persistent-hint dir="ltr" data-testid="l4-utm-existing" /></VCol>
              <VCol cols="12"><VSwitch v-model="form.preserveExisting" :label="t('links.l4.utm.preserve')" /></VCol>
            </VRow>
            <VBtn color="primary" prepend-icon="ri-link" data-testid="l4-utm-generate" @click="preview">{{ t('links.l4.utm.generate') }}</VBtn>
          </VCard>
        </VCol>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l4.utm.result')">
            <template v-if="result">
              <VTextField :model-value="result.url" readonly dir="ltr" data-testid="l4-utm-result" />
              <div class="text-caption mt-2">{{ t('links.l4.utm.applied') }}: {{ result.appliedParameters.join(', ') || '—' }}</div>
              <div class="text-caption" data-testid="l4-utm-conflicts">{{ t('links.l4.utm.conflicts') }}: {{ result.conflictingParameters.join(', ') || '—' }}</div>
              <VAlert type="info" variant="tonal" density="compact" class="mt-3">{{ t('links.l4.utm.privacyHint') }}</VAlert>
              <VBtn variant="tonal" class="mt-3" prepend-icon="ri-file-copy-line" data-testid="l4-utm-copy" @click="copyUrl">{{ t('links.l4.utm.copy') }}</VBtn>
            </template>
            <div v-else class="text-medium-emphasis">{{ t('links.l4.utm.resultHint') }}</div>
            <div v-if="previewUrl" class="text-caption mt-3" dir="ltr">{{ previewUrl }}</div>
          </TaraPageCard>
        </VCol>
      </VRow>
    </template>
  </TaraPageCard>
</template>
