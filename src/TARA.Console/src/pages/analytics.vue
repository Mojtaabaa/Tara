<script setup lang="ts">
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { downloadCsv } from '@/utils/downloadCsv'
import { parseApiError } from '@/utils/parseApiError'

const { t } = useI18n()
const { formatDateTime } = useTaraLocaleFormat()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()
const summary = ref<{
  requestCount: number
  serverErrorCount: number
  availabilityPercent: number
  latencyP95Ms: number
} | null>(null)
const tenants = ref<{ tenantExternalKey: string; requestCount: number }[]>([])
const history = ref<{
  bucketStartUtc: string
  requestCount: number
  serverErrorCount: number
  availabilityPercent: number
  latencyP95Ms: number
}[]>([])
const historyHours = ref(24)
const historyHourChoices = [6, 12, 24, 48, 72]
const error = ref<string | null>(null)
const loading = ref(false)

const historyChronological = computed(() =>
  [...history.value].sort(
    (a, b) => new Date(a.bucketStartUtc).getTime() - new Date(b.bucketStartUtc).getTime(),
  ),
)

const chartCategories = computed(() =>
  historyChronological.value.map(row => formatDateTime(row.bucketStartUtc)),
)

const requestsChart = computed(() => ({
  series: [
    {
      name: t('analytics.requests'),
      data: historyChronological.value.map(row => row.requestCount),
    },
    {
      name: t('analytics.serverErrors'),
      data: historyChronological.value.map(row => row.serverErrorCount),
    },
  ],
  options: {
    chart: { toolbar: { show: false } },
    xaxis: { categories: chartCategories.value },
    stroke: { curve: 'smooth' as const, width: 2 },
    dataLabels: { enabled: false },
  },
}))

const slaChart = computed(() => ({
  series: [
    {
      name: t('analytics.availability'),
      data: historyChronological.value.map(row => row.availabilityPercent),
    },
  ],
  options: {
    chart: { toolbar: { show: false } },
    xaxis: { categories: chartCategories.value },
    stroke: { curve: 'smooth' as const, width: 2 },
    dataLabels: { enabled: false },
    yaxis: { min: 0, max: 100, labels: { formatter: (v: number) => `${v}%` } },
  },
}))

const latencyChart = computed(() => ({
  series: [
    {
      name: t('analytics.latencyP95'),
      data: historyChronological.value.map(row => row.latencyP95Ms),
    },
  ],
  options: {
    chart: { toolbar: { show: false } },
    xaxis: { categories: chartCategories.value },
    stroke: { curve: 'smooth' as const, width: 2 },
    dataLabels: { enabled: false },
    yaxis: { labels: { formatter: (v: number) => `${v} ms` } },
  },
}))

async function load() {
  if (!environmentId.value)
    return
  error.value = null
  loading.value = true
  try {
    summary.value = await $api(`/environments/${environmentId.value}/analytics/summary`)
    tenants.value = await $api(`/environments/${environmentId.value}/analytics/tenants/usage`)
    history.value = await $api(
      `/environments/${environmentId.value}/analytics/history?hours=${historyHours.value}`,
    )
  }
  catch (e: unknown) {
    error.value = parseApiError(e)
    summary.value = null
    tenants.value = []
    history.value = []
  }
  finally {
    loading.value = false
  }
}

function exportHistoryCsv() {
  const rows = historyChronological.value.map(row => [
    row.bucketStartUtc,
    row.requestCount,
    row.serverErrorCount,
    row.availabilityPercent,
    row.latencyP95Ms,
  ])
  downloadCsv(
    `tara-analytics-${environmentId.value ?? 'env'}.csv`,
    [
      t('analytics.bucket'),
      t('analytics.requests'),
      '5xx',
      'SLA %',
      'P95 ms',
    ],
    rows,
  )
}

whenReady(load)
watchEnvironment(load)
watch(historyHours, () => load())
</script>

<template>
  <TaraEnvironmentBar />
  <TaraConsoleHelp
    guide-anchor="#scenario-step-reports"
    text-key="consoleHelp.analytics"
  />
  <div>
    <div class="d-flex flex-wrap gap-3 align-center justify-end mb-4">
      <div class="d-flex flex-wrap gap-2 align-center ms-auto">
        <VSelect
          v-model="historyHours"
          :items="historyHourChoices"
          density="compact"
          style="max-width: 12rem"
          hide-details
        >
          <template #label>
            <TaraFieldLabel
              :label="t('analytics.historyHours')"
              hint-key="analytics.fieldHints.historyHours"
            />
          </template>
        </VSelect>
        <VBtn
          variant="tonal"
          :disabled="!history.length"
          @click="exportHistoryCsv"
        >
          {{ t('export.csv') }}
        </VBtn>
        <VBtn
          :loading="loading"
          @click="load"
        >
          {{ t('analytics.refresh') }}
        </VBtn>
      </div>
    </div>
    <TaraAnalyticsSetupBanner
      v-if="!summary && !error && !loading"
      compact
    />
    <VAlert v-if="error" type="error" class="mb-4">
      {{ error }}
    </VAlert>
    <VRow v-if="summary">
      <VCol cols="12" md="3">
        <VCard><VCardText>{{ t('analytics.requests') }}: {{ summary.requestCount }}</VCardText></VCard>
      </VCol>
      <VCol cols="12" md="3">
        <VCard><VCardText>5xx: {{ summary.serverErrorCount }}</VCardText></VCard>
      </VCol>
      <VCol cols="12" md="3">
        <VCard><VCardText>SLA %: {{ summary.availabilityPercent }}</VCardText></VCard>
      </VCol>
      <VCol cols="12" md="3">
        <VCard><VCardText>P95 ms: {{ summary.latencyP95Ms }}</VCardText></VCard>
      </VCol>
    </VRow>
    <h3 class="text-h6 mt-6 mb-2">
      {{ t('analytics.historyTitle') }}
    </h3>
    <p class="text-body-2 text-medium-emphasis mb-2">
      {{ t('analytics.historyHint') }}
    </p>
    <VRow v-if="historyChronological.length" class="mb-4">
      <VCol cols="12" md="6">
        <VCard>
          <VCardTitle class="text-subtitle-1">
            {{ t('analytics.chartRequests') }}
          </VCardTitle>
          <VCardText>
            <VueApexCharts
              type="line"
              height="280"
              :options="requestsChart.options"
              :series="requestsChart.series"
            />
          </VCardText>
        </VCard>
      </VCol>
      <VCol cols="12" md="6">
        <VCard>
          <VCardTitle class="text-subtitle-1">
            {{ t('analytics.chartSla') }}
          </VCardTitle>
          <VCardText>
            <VueApexCharts
              type="line"
              height="280"
              :options="slaChart.options"
              :series="slaChart.series"
            />
          </VCardText>
        </VCard>
      </VCol>
      <VCol cols="12">
        <VCard>
          <VCardTitle class="text-subtitle-1">
            {{ t('analytics.chartLatency') }}
          </VCardTitle>
          <VCardText>
            <VueApexCharts
              type="line"
              height="280"
              :options="latencyChart.options"
              :series="latencyChart.series"
            />
          </VCardText>
        </VCard>
      </VCol>
    </VRow>
    <div
      v-if="history.length"
      class="tara-table-responsive mb-6"
    >
    <VTable density="compact">
      <thead>
        <tr>
          <th>{{ t('analytics.bucket') }}</th>
          <th>{{ t('analytics.requests') }}</th>
          <th>5xx</th>
          <th>SLA %</th>
          <th>P95</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="(row, i) in history" :key="i">
          <td>{{ formatDateTime(row.bucketStartUtc) }}</td>
          <td>{{ row.requestCount }}</td>
          <td>{{ row.serverErrorCount }}</td>
          <td>{{ row.availabilityPercent }}</td>
          <td>{{ row.latencyP95Ms }}</td>
        </tr>
      </tbody>
    </VTable>
    </div>
    <p v-else class="text-medium-emphasis mb-6">
      {{ t('analytics.historyEmpty') }}
    </p>

    <div
      v-if="tenants.length"
      class="tara-table-responsive mt-4"
    >
    <VTable>
      <thead>
        <tr><th>{{ t('analytics.tenant') }}</th><th>{{ t('analytics.requests') }}</th></tr>
      </thead>
      <tbody>
        <tr v-for="row in tenants" :key="row.tenantExternalKey">
          <td>{{ row.tenantExternalKey }}</td>
          <td>{{ row.requestCount }}</td>
        </tr>
      </tbody>
    </VTable>
    </div>
  </div>
</template>