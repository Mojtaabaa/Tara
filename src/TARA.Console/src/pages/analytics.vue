<script setup lang="ts">
import { defineAsyncComponent } from 'vue'
import { useTheme } from 'vuetify'
import { darkColors, lightColors } from '@/design-system/tokens/colors'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { downloadCsv } from '@/utils/downloadCsv'
import { parseApiError } from '@/utils/parseApiError'

// Charting library is heavy (~500 KB); keep it out of the analytics route shell.
const VueApexCharts = defineAsyncComponent({
  loader: () => import('vue3-apexcharts').then(module => module.default),
  delay: 120,
})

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
const theme = useTheme()

const chartTheme = computed(() => {
  const current = theme.current.value
  const colors = current.colors as Record<string, string | undefined>
  const fallback = current.dark ? darkColors : lightColors
  return {
    dark: current.dark,
    label: colors['chart-label'] ?? fallback['chart-label'],
    grid: colors['chart-grid'] ?? fallback['chart-grid'],
    primary: colors.primary ?? fallback.primary,
    error: colors.error ?? fallback.error,
    tooltipTheme: current.dark ? 'dark' : 'light',
  }
})

const baseChartOptions = computed(() => ({
  chart: {
    toolbar: { show: false },
    background: 'transparent',
    foreColor: chartTheme.value.label,
    fontFamily: 'Vazirmatn, Tahoma, "Segoe UI", sans-serif',
  },
  dataLabels: { enabled: false },
  stroke: { curve: 'smooth' as const, width: 2 },
  grid: {
    borderColor: chartTheme.value.grid,
    strokeDashArray: 4,
  },
  legend: {
    labels: { colors: chartTheme.value.label },
    markers: { size: 5, strokeWidth: 0 },
  },
  tooltip: {
    theme: chartTheme.value.tooltipTheme,
  },
  xaxis: {
    axisBorder: { color: chartTheme.value.grid },
    axisTicks: { color: chartTheme.value.grid },
    labels: { style: { colors: chartTheme.value.label } },
  },
  yaxis: {
    labels: { style: { colors: chartTheme.value.label } },
  },
}))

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
    ...baseChartOptions.value,
    colors: [chartTheme.value.primary, chartTheme.value.error],
    xaxis: {
      ...baseChartOptions.value.xaxis,
      categories: chartCategories.value,
    },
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
    ...baseChartOptions.value,
    colors: [chartTheme.value.primary],
    xaxis: {
      ...baseChartOptions.value.xaxis,
      categories: chartCategories.value,
    },
    yaxis: {
      ...baseChartOptions.value.yaxis,
      min: 0,
      max: 100,
      labels: {
        ...baseChartOptions.value.yaxis.labels,
        formatter: (v: number) => `${v}%`,
      },
    },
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
    ...baseChartOptions.value,
    colors: [chartTheme.value.primary],
    xaxis: {
      ...baseChartOptions.value.xaxis,
      categories: chartCategories.value,
    },
    yaxis: {
      ...baseChartOptions.value.yaxis,
      labels: {
        ...baseChartOptions.value.yaxis.labels,
        formatter: (v: number) => `${v} ms`,
      },
    },
  },
}))

let activeController: AbortController | null = null
let historyController: AbortController | null = null

async function fetchSummary(signal: AbortSignal) {
  const envId = environmentId.value
  if (!envId)
    return
  summary.value = await $api(`/environments/${envId}/analytics/summary`, { signal })
}

async function fetchTenants(signal: AbortSignal) {
  const envId = environmentId.value
  if (!envId)
    return
  tenants.value = await $api(`/environments/${envId}/analytics/tenants/usage`, { signal })
}

async function fetchHistory(signal: AbortSignal) {
  const envId = environmentId.value
  if (!envId)
    return
  history.value = await $api(
    `/environments/${envId}/analytics/history?hours=${historyHours.value}`,
    { signal },
  )
}

async function load() {
  if (!environmentId.value)
    return
  activeController?.abort()
  historyController?.abort()
  const controller = new AbortController()
  activeController = controller
  error.value = null
  loading.value = true
  const results = await Promise.allSettled([
    fetchSummary(controller.signal),
    fetchTenants(controller.signal),
    fetchHistory(controller.signal),
  ])
  if (controller.signal.aborted || activeController !== controller)
    return
  const failed = results.find(result => result.status === 'rejected')
  if (failed && failed.status === 'rejected')
    error.value = parseApiError(failed.reason)
  loading.value = false
}

async function reloadHistory() {
  if (!environmentId.value)
    return
  historyController?.abort()
  const controller = new AbortController()
  historyController = controller
  try {
    await fetchHistory(controller.signal)
    if (historyController === controller)
      error.value = null
  }
  catch (e) {
    if (!controller.signal.aborted && historyController === controller)
      error.value = parseApiError(e)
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

onBeforeUnmount(() => {
  activeController?.abort()
  historyController?.abort()
})
whenReady(load)
watchEnvironment(load)
watch(historyHours, () => reloadHistory())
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
      <VCol cols="6" md="3">
        <VCard class="h-100">
          <VCardText>
            <div class="d-flex align-center gap-2 text-medium-emphasis text-caption mb-1">
              <VIcon icon="ri-traffic-light-line" size="18" aria-hidden="true" />
              <span>{{ t('analytics.requests') }}</span>
            </div>
            <div class="text-h5">{{ summary.requestCount.toLocaleString() }}</div>
          </VCardText>
        </VCard>
      </VCol>
      <VCol cols="6" md="3">
        <VCard class="h-100">
          <VCardText>
            <div class="d-flex align-center gap-2 text-medium-emphasis text-caption mb-1">
              <VIcon icon="ri-error-warning-line" size="18" aria-hidden="true" />
              <span>{{ t('analytics.serverErrors') }}</span>
            </div>
            <div class="text-h5">{{ summary.serverErrorCount.toLocaleString() }}</div>
          </VCardText>
        </VCard>
      </VCol>
      <VCol cols="6" md="3">
        <VCard class="h-100">
          <VCardText>
            <div class="d-flex align-center gap-2 text-medium-emphasis text-caption mb-1">
              <VIcon icon="ri-shield-check-line" size="18" aria-hidden="true" />
              <span>{{ t('analytics.availability') }}</span>
            </div>
            <div class="text-h5">{{ summary.availabilityPercent }}%</div>
          </VCardText>
        </VCard>
      </VCol>
      <VCol cols="6" md="3">
        <VCard class="h-100">
          <VCardText>
            <div class="d-flex align-center gap-2 text-medium-emphasis text-caption mb-1">
              <VIcon icon="ri-speed-line" size="18" aria-hidden="true" />
              <span>{{ t('analytics.latencyP95') }}</span>
            </div>
            <div class="text-h5">{{ summary.latencyP95Ms }} <span class="text-body-2 text-medium-emphasis">ms</span></div>
          </VCardText>
        </VCard>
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
            <div
              role="img"
              :aria-label="t('analytics.chartRequests')"
              class="tara-chart-frame"
            >
              <VueApexCharts
                type="line"
                height="280"
                :options="requestsChart.options"
                :series="requestsChart.series"
              />
            </div>
          </VCardText>
        </VCard>
      </VCol>
      <VCol cols="12" md="6">
        <VCard>
          <VCardTitle class="text-subtitle-1">
            {{ t('analytics.chartSla') }}
          </VCardTitle>
          <VCardText>
            <div
              role="img"
              :aria-label="t('analytics.chartSla')"
              class="tara-chart-frame"
            >
              <VueApexCharts
                type="line"
                height="280"
                :options="slaChart.options"
                :series="slaChart.series"
              />
            </div>
          </VCardText>
        </VCard>
      </VCol>
      <VCol cols="12">
        <VCard>
          <VCardTitle class="text-subtitle-1">
            {{ t('analytics.chartLatency') }}
          </VCardTitle>
          <VCardText>
            <div
              role="img"
              :aria-label="t('analytics.chartLatency')"
              class="tara-chart-frame"
            >
              <VueApexCharts
                type="line"
                height="280"
                :options="latencyChart.options"
                :series="latencyChart.series"
              />
            </div>
          </VCardText>
        </VCard>
      </VCol>
    </VRow>
    <div
      v-if="history.length"
      class="tara-table-responsive mb-6"
    >
    <VTable density="compact" :aria-label="t('analytics.historyTitle')">
      <thead>
        <tr>
          <th scope="col">{{ t('analytics.bucket') }}</th>
          <th scope="col">{{ t('analytics.requests') }}</th>
          <th scope="col">{{ t('analytics.serverErrors') }}</th>
          <th scope="col">{{ t('analytics.availability') }}</th>
          <th scope="col">{{ t('analytics.latencyP95') }}</th>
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
    <VTable :aria-label="t('analytics.tenant')">
      <thead>
        <tr><th scope="col">{{ t('analytics.tenant') }}</th><th scope="col">{{ t('analytics.requests') }}</th></tr>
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