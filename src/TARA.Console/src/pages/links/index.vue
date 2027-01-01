<script setup lang="ts">
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

const { t } = useI18n()
const { formatDate } = useTaraLocaleFormat()
const router = useRouter()
const linkCaps = useLinkCapabilitiesStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

interface Summary {
  totalLinks: number
  activeLinks: number
  disabledLinks: number
  expiredLinks: number
  linksCreatedToday: number
  clicksToday: number
  totalClicks: number
  errorRatePercent: number
  topLinks: Array<{ linkId: string; title: string; shortUrl: string; clicks: number }>
  timeline: Array<{ bucketStartUtc: string; clicks: number; errors: number }>
  topDomains: Array<{ name: string; clicks: number }>
}

const loading = ref(false)
const error = ref<string | null>(null)
const summary = ref<Summary | null>(null)
const disabled = ref(false)

async function load() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded(true)
    disabled.value = !linkCaps.enabled
    if (!linkCaps.enabled)
      return
    summary.value = await $api<Summary>(`/environments/${environmentId.value}/link-analytics/summary`)
  }
  catch (e) {
    error.value = parseApiError(e)
  }
  finally {
    loading.value = false
  }
}

whenReady(load)
watchEnvironment(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.menu.dashboard')" :subtitle="t('links.dashboard.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" :loading="loading" @click="load">{{ t('links.common.refresh') }}</VBtn>
      <VBtn v-if="linkCaps.can('links.create')" color="primary" prepend-icon="ri-add-line" @click="router.push('/links/create')">
        {{ t('links.menu.create') }}
      </VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</VAlert>
    <VAlert v-if="disabled" type="info" variant="tonal">{{ t('links.common.disabled') }}</VAlert>
    <template v-else-if="summary">
      <VRow class="mb-2">
        <VCol cols="12" sm="6" md="3">
          <VCard variant="tonal"><VCardText>
            <div class="text-caption text-medium-emphasis">{{ t('links.dashboard.totalLinks') }}</div>
            <div class="text-h5">{{ summary.totalLinks }}</div>
          </VCardText></VCard>
        </VCol>
        <VCol cols="12" sm="6" md="3">
          <VCard variant="tonal"><VCardText>
            <div class="text-caption text-medium-emphasis">{{ t('links.dashboard.activeLinks') }}</div>
            <div class="text-h5 text-success">{{ summary.activeLinks }}</div>
          </VCardText></VCard>
        </VCol>
        <VCol cols="12" sm="6" md="3">
          <VCard variant="tonal"><VCardText>
            <div class="text-caption text-medium-emphasis">{{ t('links.dashboard.clicksToday') }}</div>
            <div class="text-h5">{{ summary.clicksToday }}</div>
          </VCardText></VCard>
        </VCol>
        <VCol cols="12" sm="6" md="3">
          <VCard variant="tonal"><VCardText>
            <div class="text-caption text-medium-emphasis">{{ t('links.dashboard.totalClicks') }}</div>
            <div class="text-h5">{{ summary.totalClicks }}</div>
          </VCardText></VCard>
        </VCol>
      </VRow>
      <VRow class="mb-2">
        <VCol cols="6" md="3"><VChip color="error" variant="tonal">{{ t('links.dashboard.disabledLinks') }}: {{ summary.disabledLinks }}</VChip></VCol>
        <VCol cols="6" md="3"><VChip color="warning" variant="tonal">{{ t('links.dashboard.expiredLinks') }}: {{ summary.expiredLinks }}</VChip></VCol>
        <VCol cols="6" md="3"><VChip variant="tonal">{{ t('links.dashboard.createdToday') }}: {{ summary.linksCreatedToday }}</VChip></VCol>
        <VCol cols="6" md="3"><VChip variant="tonal">{{ t('links.dashboard.errorRate') }}: {{ summary.errorRatePercent }}%</VChip></VCol>
      </VRow>

      <VRow>
        <VCol cols="12" md="6">
          <h3 class="text-subtitle-1 mb-2">{{ t('links.dashboard.topLinks') }}</h3>
          <VTable density="compact">
            <thead><tr><th scope="col">{{ t('links.table.title') }}</th><th scope="col">{{ t('links.table.shortUrl') }}</th><th scope="col" class="text-end">{{ t('links.table.clicks') }}</th></tr></thead>
            <tbody>
              <tr v-for="row in summary.topLinks" :key="row.linkId">
                <td><RouterLink :to="`/links/${row.linkId}`">{{ row.title }}</RouterLink></td>
                <td dir="ltr" class="text-no-wrap">{{ row.shortUrl }}</td>
                <td class="text-end">{{ row.clicks }}</td>
              </tr>
              <tr v-if="!summary.topLinks.length"><td colspan="3" class="text-center text-medium-emphasis">{{ t('links.common.empty') }}</td></tr>
            </tbody>
          </VTable>
        </VCol>
        <VCol cols="12" md="6">
          <h3 class="text-subtitle-1 mb-2">{{ t('links.dashboard.topDomains') }}</h3>
          <VTable density="compact">
            <thead><tr><th scope="col">{{ t('links.table.domain') }}</th><th scope="col" class="text-end">{{ t('links.table.clicks') }}</th></tr></thead>
            <tbody>
              <tr v-for="row in summary.topDomains" :key="row.name">
                <td dir="ltr">{{ row.name }}</td><td class="text-end">{{ row.clicks }}</td>
              </tr>
              <tr v-if="!summary.topDomains.length"><td colspan="2" class="text-center text-medium-emphasis">{{ t('links.common.empty') }}</td></tr>
            </tbody>
          </VTable>
          <h3 class="text-subtitle-1 mt-4 mb-2">{{ t('links.dashboard.timeline') }}</h3>
          <VTable density="compact">
            <thead><tr><th scope="col">{{ t('links.table.date') }}</th><th scope="col" class="text-end">{{ t('links.table.clicks') }}</th><th scope="col" class="text-end">{{ t('links.table.errors') }}</th></tr></thead>
            <tbody>
              <tr v-for="row in summary.timeline" :key="row.bucketStartUtc">
                <td>{{ formatDate(row.bucketStartUtc) }}</td>
                <td class="text-end">{{ row.clicks }}</td>
                <td class="text-end">{{ row.errors }}</td>
              </tr>
              <tr v-if="!summary.timeline.length"><td colspan="3" class="text-center text-medium-emphasis">{{ t('links.common.empty') }}</td></tr>
            </tbody>
          </VTable>
        </VCol>
      </VRow>
    </template>
  </TaraPageCard>
</template>
