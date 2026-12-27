<script setup lang="ts">
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

const { t } = useI18n()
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

const summary = ref<Summary | null>(null)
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
    const [s, d, c, tg] = await Promise.all([
      $api<Summary>(`/environments/${environmentId.value}/link-analytics/summary`, {
        query: {
          fromUtc: toIso(filters.from),
          toUtc: toIso(filters.to),
          domainId: filters.domainId || undefined,
          categoryId: filters.categoryId || undefined,
          tagId: filters.tagId || undefined,
        },
      }),
      $api<DomainDto[]>(`/environments/${environmentId.value}/link-domains`),
      $api<CategoryDto[]>(`/environments/${environmentId.value}/link-categories`),
      $api<TagDto[]>(`/environments/${environmentId.value}/link-tags`),
    ])
    summary.value = s
    domains.value = d ?? []
    categories.value = c ?? []
    tags.value = tg ?? []
  }
  catch (e) { error.value = parseApiError(e) }
  finally { loading.value = false }
}

watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.menu.analytics')" :subtitle="t('links.analyticsPage.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.common.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VRow class="mb-3">
      <VCol cols="12" md="3"><VTextField v-model="filters.from" type="datetime-local" :label="t('links.analyticsPage.from')" density="compact" hide-details /></VCol>
      <VCol cols="12" md="3"><VTextField v-model="filters.to" type="datetime-local" :label="t('links.analyticsPage.to')" density="compact" hide-details /></VCol>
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
            <thead><tr><th>{{ t('links.table.title') }}</th><th>{{ t('links.table.shortUrl') }}</th><th class="text-end">{{ t('links.table.clicks') }}</th></tr></thead>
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
            <thead><tr><th>{{ t('links.table.date') }}</th><th class="text-end">{{ t('links.table.clicks') }}</th><th class="text-end">{{ t('links.table.errors') }}</th></tr></thead>
            <tbody>
              <tr v-for="row in summary.timeline" :key="row.bucketStartUtc">
                <td>{{ new Date(row.bucketStartUtc).toLocaleDateString() }}</td>
                <td class="text-end">{{ row.clicks }}</td>
                <td class="text-end">{{ row.errors }}</td>
              </tr>
              <tr v-if="!summary.timeline.length"><td colspan="3" class="text-center text-medium-emphasis">{{ t('links.common.empty') }}</td></tr>
            </tbody>
          </VTable>
          <h3 class="text-subtitle-1 mt-4 mb-2">{{ t('links.dashboard.topDomains') }}</h3>
          <VTable density="compact">
            <thead><tr><th>{{ t('links.table.domain') }}</th><th class="text-end">{{ t('links.table.clicks') }}</th></tr></thead>
            <tbody>
              <tr v-for="row in summary.topDomains" :key="row.name"><td dir="ltr">{{ row.name }}</td><td class="text-end">{{ row.clicks }}</td></tr>
            </tbody>
          </VTable>
        </VCol>
      </VRow>
    </template>
  </TaraPageCard>
</template>
