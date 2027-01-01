<script setup lang="ts">
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

const { t } = useI18n()
const { formatDate } = useTaraLocaleFormat()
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
interface DomainDto { id: string; host: string }
interface CategoryDto { id: string; name: string }
interface TagDto { id: string; name: string }
interface Breakdown { name: string; clicks: number }
interface AdvancedAnalytics {
  totalClicks: number
  approxUniqueVisitors: number
  errorRequests: number
  errorRatePercent: number
  p95ResolutionMs: number
  p99ResolutionMs: number
  includesRawEvents: boolean
  byDomain: Breakdown[]
  byTenant: Breakdown[]
  byCategory: Breakdown[]
  byTag: Breakdown[]
  byBrowser: Breakdown[]
  byOperatingSystem: Breakdown[]
  byDevice: Breakdown[]
  byBot: Breakdown[]
  byReferrer: Breakdown[]
  byUtmSource: Breakdown[]
  byUtmMedium: Breakdown[]
  byUtmCampaign: Breakdown[]
  byCountry: Breakdown[]
  errorsByCode: Breakdown[]
}

const summary = ref<Summary | null>(null)
const advanced = ref<AdvancedAnalytics | null>(null)
const exporting = ref(false)
const domains = ref<DomainDto[]>([])
const categories = ref<CategoryDto[]>([])
const tags = ref<TagDto[]>([])
const filters = reactive({ from: '', to: '', domainId: '', categoryId: '', tagId: '' })
const loading = ref(false)
const error = ref<string | null>(null)

function toIso(value: string) {
  if (!value) return undefined
  const d = new Date(value)
  return Number.isNaN(d.getTime()) ? undefined : d.toISOString()
}

async function load() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled)
      return
    const query = {
      fromUtc: toIso(filters.from),
      toUtc: toIso(filters.to),
      domainId: filters.domainId || undefined,
      categoryId: filters.categoryId || undefined,
      tagId: filters.tagId || undefined,
    }
    const [s, d, c, tg, adv] = await Promise.all([
      $api<Summary>(`/environments/${environmentId.value}/link-analytics/summary`, { query }),
      $api<DomainDto[]>(`/environments/${environmentId.value}/link-domains`),
      $api<CategoryDto[]>(`/environments/${environmentId.value}/link-categories`),
      $api<TagDto[]>(`/environments/${environmentId.value}/link-tags`),
      $api<AdvancedAnalytics>(`/environments/${environmentId.value}/link-analytics/advanced`, { query }),
    ])
    summary.value = s
    domains.value = d ?? []
    categories.value = c ?? []
    tags.value = tg ?? []
    advanced.value = adv
  }
  catch (e) { error.value = parseApiError(e) }
  finally { loading.value = false }
}

const breakdowns = computed(() => {
  if (!advanced.value) return []
  return [
    { key: 'browser', label: t('links.l2.analytics.byBrowser'), rows: advanced.value.byBrowser },
    { key: 'os', label: t('links.l2.analytics.byOperatingSystem'), rows: advanced.value.byOperatingSystem },
    { key: 'device', label: t('links.l2.analytics.byDevice'), rows: advanced.value.byDevice },
    { key: 'bot', label: t('links.l2.analytics.byBot'), rows: advanced.value.byBot },
    { key: 'referrer', label: t('links.l2.analytics.byReferrer'), rows: advanced.value.byReferrer },
    { key: 'utmSource', label: t('links.l2.analytics.byUtmSource'), rows: advanced.value.byUtmSource },
    { key: 'utmMedium', label: t('links.l2.analytics.byUtmMedium'), rows: advanced.value.byUtmMedium },
    { key: 'utmCampaign', label: t('links.l2.analytics.byUtmCampaign'), rows: advanced.value.byUtmCampaign },
    { key: 'country', label: t('links.l2.analytics.byCountry'), rows: advanced.value.byCountry },
    { key: 'errors', label: t('links.l2.analytics.errorsByCode'), rows: advanced.value.errorsByCode },
  ]
})

async function exportReport(format: 'csv' | 'xlsx') {
  if (!environmentId.value || exporting.value) return
  exporting.value = true
  error.value = null
  try {
    const blob = await $api<Blob, 'blob'>(`/environments/${environmentId.value}/link-analytics/advanced/export`, {
      query: {
        format,
        fromUtc: toIso(filters.from),
        toUtc: toIso(filters.to),
        domainId: filters.domainId || undefined,
        categoryId: filters.categoryId || undefined,
        tagId: filters.tagId || undefined,
      },
      responseType: 'blob',
    })
    const url = URL.createObjectURL(blob)
    const anchor = document.createElement('a')
    anchor.href = url
    anchor.download = `tara-link-analytics.${format}`
    document.body.appendChild(anchor)
    anchor.click()
    anchor.remove()
    setTimeout(() => URL.revokeObjectURL(url), 1000)
  }
  catch (e) { error.value = parseApiError(e) }
  finally { exporting.value = false }
}

watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.menu.analytics')" :subtitle="t('links.analyticsPage.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.common.refresh') }}</VBtn>
      <VBtn
        v-if="linkCaps.can('links.analytics.export')"
        variant="tonal"
        prepend-icon="ri-file-text-line"
        :loading="exporting"
        @click="exportReport('csv')"
      >
        {{ t('links.l2.analytics.exportCsv') }}
      </VBtn>
      <VBtn
        v-if="linkCaps.can('links.analytics.export')"
        variant="tonal"
        prepend-icon="ri-file-excel-2-line"
        :loading="exporting"
        @click="exportReport('xlsx')"
      >
        {{ t('links.l2.analytics.exportXlsx') }}
      </VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VRow class="mb-3">
      <VCol cols="12" md="3"><TaraDatePicker v-model="filters.from" type="datetime-local" :label="t('links.analyticsPage.from')" density="compact" hide-details /></VCol>
      <VCol cols="12" md="3"><TaraDatePicker v-model="filters.to" type="datetime-local" :label="t('links.analyticsPage.to')" density="compact" hide-details /></VCol>
      <VCol cols="12" md="2">
        <VSelect v-model="filters.domainId" :items="[{ title: t('links.status.all'), value: '' }, ...domains.map(x => ({ title: x.host, value: x.id }))]" :label="t('links.table.domain')" density="compact" hide-details />
      </VCol>
      <VCol cols="12" md="2">
        <VSelect v-model="filters.categoryId" :items="[{ title: t('links.status.all'), value: '' }, ...categories.map(x => ({ title: x.name, value: x.id }))]" :label="t('links.form.category')" density="compact" hide-details />
      </VCol>
      <VCol cols="12" md="2">
        <VSelect v-model="filters.tagId" :items="[{ title: t('links.status.all'), value: '' }, ...tags.map(x => ({ title: x.name, value: x.id }))]" :label="t('links.menu.tags')" density="compact" hide-details />
      </VCol>
    </VRow>
    <template v-if="summary">
      <VRow class="mb-3">
        <VCol cols="6" md="2"><VChip variant="tonal">{{ t('links.dashboard.totalLinks') }}: {{ summary.totalLinks }}</VChip></VCol>
        <VCol cols="6" md="2"><VChip variant="tonal">{{ t('links.dashboard.clicksToday') }}: {{ summary.clicksToday }}</VChip></VCol>
        <VCol cols="6" md="2"><VChip variant="tonal">{{ t('links.dashboard.totalClicks') }}: {{ summary.totalClicks }}</VChip></VCol>
        <VCol cols="6" md="2"><VChip variant="tonal">{{ t('links.dashboard.errorRate') }}: {{ summary.errorRatePercent }}%</VChip></VCol>
      </VRow>
      <VRow>
        <VCol cols="12" md="6">
          <h3 class="text-subtitle-1 mb-2">{{ t('links.dashboard.topLinks') }}</h3>
          <VTable density="compact">
            <thead><tr><th scope="col">{{ t('links.table.title') }}</th><th scope="col">{{ t('links.table.shortUrl') }}</th><th scope="col" class="text-end">{{ t('links.table.clicks') }}</th></tr></thead>
            <tbody>
              <tr v-for="row in summary.topLinks" :key="row.linkId">
                <td><RouterLink :to="`/links/${row.linkId}`">{{ row.title }}</RouterLink></td>
                <td dir="ltr">{{ row.shortUrl }}</td>
                <td class="text-end">{{ row.clicks }}</td>
              </tr>
              <tr v-if="!summary.topLinks.length"><td colspan="3" class="text-center text-medium-emphasis">{{ t('links.common.empty') }}</td></tr>
            </tbody>
          </VTable>
        </VCol>
        <VCol cols="12" md="6">
          <h3 class="text-subtitle-1 mb-2">{{ t('links.dashboard.timeline') }}</h3>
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
          <h3 class="text-subtitle-1 mt-4 mb-2">{{ t('links.dashboard.topDomains') }}</h3>
          <VTable density="compact">
            <thead><tr><th scope="col">{{ t('links.table.domain') }}</th><th scope="col" class="text-end">{{ t('links.table.clicks') }}</th></tr></thead>
            <tbody>
              <tr v-for="row in summary.topDomains" :key="row.name"><td dir="ltr">{{ row.name }}</td><td class="text-end">{{ row.clicks }}</td></tr>
            </tbody>
          </VTable>
        </VCol>
      </VRow>
    </template>

    <TaraPageCard v-if="advanced" class="mt-4" :title="t('links.l2.analytics.advanced')">
      <VAlert type="info" variant="tonal" density="compact" class="mb-3">{{ t('links.l2.analytics.approxHint') }}</VAlert>
      <VRow class="mb-3">
        <VCol cols="6" md="2"><VChip variant="tonal">{{ t('links.l2.analytics.totalClicks') }}: {{ advanced.totalClicks }}</VChip></VCol>
        <VCol cols="6" md="2"><VChip variant="tonal">{{ t('links.l2.analytics.uniqueVisitors') }}: {{ advanced.approxUniqueVisitors }}</VChip></VCol>
        <VCol cols="6" md="2"><VChip variant="tonal">{{ t('links.l2.analytics.errors') }}: {{ advanced.errorRequests }}</VChip></VCol>
        <VCol cols="6" md="2"><VChip variant="tonal">{{ t('links.l2.analytics.errorRate') }}: {{ advanced.errorRatePercent }}%</VChip></VCol>
        <VCol cols="6" md="2"><VChip variant="tonal">{{ t('links.l2.analytics.p95') }}: {{ advanced.p95ResolutionMs }}</VChip></VCol>
        <VCol cols="6" md="2"><VChip variant="tonal">{{ t('links.l2.analytics.p99') }}: {{ advanced.p99ResolutionMs }}</VChip></VCol>
      </VRow>
      <VAlert v-if="advanced.includesRawEvents" type="info" variant="tonal" density="compact" class="mb-3">{{ t('links.l2.analytics.includesRaw') }}</VAlert>
      <VRow>
        <VCol v-for="section in breakdowns" :key="section.key" cols="12" md="4" class="mb-3">
          <h3 class="text-subtitle-2 mb-2">{{ section.label }}</h3>
          <VTable density="compact">
            <thead><tr><th scope="col">{{ t('links.table.title') }}</th><th scope="col" class="text-end">{{ t('links.table.clicks') }}</th></tr></thead>
            <tbody>
              <tr v-for="row in section.rows.slice(0, 12)" :key="`${section.key}-${row.name}`">
                <td dir="ltr">{{ row.name }}</td>
                <td class="text-end">{{ row.clicks }}</td>
              </tr>
              <tr v-if="!section.rows.length"><td colspan="2" class="text-center text-medium-emphasis">{{ t('links.common.empty') }}</td></tr>
            </tbody>
          </VTable>
        </VCol>
      </VRow>
      <template v-if="advanced.totalClicks + advanced.errorRequests === 0">
        <div class="text-center text-medium-emphasis">{{ t('links.l2.analytics.empty') }}</div>
      </template>
    </TaraPageCard>
  </TaraPageCard>
</template>
