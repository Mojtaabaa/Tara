<script setup lang="ts">
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

const { t } = useI18n()
const linkCaps = useLinkCapabilitiesStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

interface SettingsDto {
  slugDefaultLength: number
  slugMinLength: number
  slugMaxLength: number
  reservedSlugs: string[]
  defaultRedirectStatus: number
  expiredStatusCode: number
  analyticsRawRetentionDays: number
  rateLimitPerMinute: number
  analyticsAggregateRetentionMonths: number
  etag?: string | null
}

const settings = ref<SettingsDto | null>(null)
const etag = ref<string | null>(null)
const loading = ref(false)
const saving = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)
const form = reactive({
  slugDefaultLength: 8,
  slugMinLength: 8,
  slugMaxLength: 16,
  defaultRedirectStatus: 302,
  expiredStatusCode: 410,
  analyticsRawRetentionDays: 90,
  analyticsAggregateRetentionMonths: 24,
  rateLimitPerMinute: 600,
  reservedText: '',
})

async function load() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled)
      return
    const dto = await $api<SettingsDto>(`/environments/${environmentId.value}/link-settings`)
    settings.value = dto
    etag.value = dto.etag ?? null
    form.slugDefaultLength = dto.slugDefaultLength
    form.slugMinLength = dto.slugMinLength
    form.slugMaxLength = dto.slugMaxLength
    form.defaultRedirectStatus = dto.defaultRedirectStatus
    form.expiredStatusCode = dto.expiredStatusCode
    form.analyticsRawRetentionDays = dto.analyticsRawRetentionDays
    form.analyticsAggregateRetentionMonths = dto.analyticsAggregateRetentionMonths ?? 24
    form.rateLimitPerMinute = dto.rateLimitPerMinute
    form.reservedText = (dto.reservedSlugs ?? []).join(', ')
  }
  catch (e) { error.value = parseApiError(e) }
  finally { loading.value = false }
}

async function save() {
  if (!environmentId.value || saving.value)
    return
  saving.value = true
  error.value = null
  success.value = null
  try {
    const headers: Record<string, string> = {}
    if (etag.value)
      headers['If-Match'] = etag.value
    const updated = await $api<SettingsDto>(`/environments/${environmentId.value}/link-settings`, {
      method: 'PUT',
      headers,
      body: {
        slugDefaultLength: Number(form.slugDefaultLength),
        slugMinLength: Number(form.slugMinLength),
        slugMaxLength: Number(form.slugMaxLength),
        reservedSlugs: form.reservedText.split(',').map(x => x.trim()).filter(Boolean),
        defaultRedirectStatus: Number(form.defaultRedirectStatus),
        expiredStatusCode: Number(form.expiredStatusCode),
        analyticsRawRetentionDays: Number(form.analyticsRawRetentionDays),
        analyticsAggregateRetentionMonths: Number(form.analyticsAggregateRetentionMonths),
        rateLimitPerMinute: Number(form.rateLimitPerMinute),
      },
    })
    etag.value = updated.etag ?? null
    success.value = t('links.settings.saved')
  }
  catch (e) { error.value = parseApiError(e) }
  finally { saving.value = false }
}

watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.menu.settings')" :subtitle="t('links.settings.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.common.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VAlert v-if="success" type="success" variant="tonal" class="mb-3">{{ success }}</VAlert>
    <VAlert v-if="!linkCaps.can('links.settings.manage')" type="info" variant="tonal" class="mb-3">{{ t('links.settings.readOnly') }}</VAlert>
    <VForm @submit.prevent="save">
      <VRow>
        <VCol cols="12" md="4"><VTextField v-model.number="form.slugDefaultLength" type="number" :label="t('links.settings.slugDefault')" /></VCol>
        <VCol cols="12" md="4"><VTextField v-model.number="form.slugMinLength" type="number" :label="t('links.settings.slugMin')" /></VCol>
        <VCol cols="12" md="4"><VTextField v-model.number="form.slugMaxLength" type="number" :label="t('links.settings.slugMax')" /></VCol>
        <VCol cols="12" md="4">
          <VSelect
            v-model="form.defaultRedirectStatus"
            :items="[301, 302, 303, 307, 308]"
            :label="t('links.settings.defaultRedirect')"
          />
        </VCol>
        <VCol cols="12" md="4">
          <VSelect v-model="form.expiredStatusCode" :items="[404, 410]" :label="t('links.settings.expiredCode')" />
        </VCol>
        <VCol cols="12" md="4"><VTextField v-model.number="form.analyticsRawRetentionDays" type="number" :label="t('links.settings.retention')" /></VCol>
        <VCol cols="12" md="4"><VTextField v-model.number="form.analyticsAggregateRetentionMonths" type="number" :label="t('links.l2.settingsExtra.aggregateRetention')" /></VCol>
        <VCol cols="12" md="4"><VTextField v-model.number="form.rateLimitPerMinute" type="number" :label="t('links.settings.rateLimit')" /></VCol>
        <VCol cols="12" md="8"><VTextField v-model="form.reservedText" :label="t('links.settings.reserved')" dir="ltr" /></VCol>
      </VRow>
      <VBtn
        v-if="linkCaps.can('links.settings.manage')"
        type="submit"
        color="primary"
        :loading="saving"
        prepend-icon="ri-save-3-line"
        class="mt-3"
        data-testid="settings-save"
      >
        {{ t('links.common.save') }}
      </VBtn>
    </VForm>
  </TaraPageCard>
</template>
