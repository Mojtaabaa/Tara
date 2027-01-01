<script setup lang="ts">
import { useTaraNotify } from '@/composables/useTaraNotify'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useAdaptivePolling } from '@/composables/useAdaptivePolling'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

interface JobDto {
  id: string
  jobType: string
  status: string
  total: number
  processed: number
  succeeded: number
  failed: number
  cancelRequested: boolean
  errorMessage?: string | null
  createdUtc: string
  startedUtc?: string | null
  completedUtc?: string | null
  resultFileName?: string | null
  resultSizeBytes?: number | null
}

const { t } = useI18n()
const { formatDateTime } = useTaraLocaleFormat()
const linkCaps = useLinkCapabilitiesStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

const jobs = ref<JobDto[]>([])
const total = ref(0)
const page = ref(1)
const pageSize = ref(20)
const loading = ref(false)
const busy = ref(false)
const error = ref<string | null>(null)
const notice = ref<string | null>(null)
let requestInFlight: Promise<boolean> | null = null

const allowed = computed(() => linkCaps.can('links.bulk.manage') && linkCaps.feature('bulk'))
const pageCount = computed(() => Math.max(1, Math.ceil(total.value / pageSize.value)))
const hasActive = computed(() => jobs.value.some(j => j.status === 'Pending' || j.status === 'Running'))

function showNotice(message: string) {
  useTaraNotify().success(message)
}

function statusColor(status: string) {
  if (status === 'Completed') return 'success'
  if (status === 'Failed') return 'error'
  if (status === 'Cancelled') return 'default'
  return 'info'
}

function progressPercent(job: JobDto) {
  if (!job.total) return job.status === 'Completed' ? 100 : 0
  return Math.min(100, Math.round(job.processed * 100 / job.total))
}

async function load(silent = false): Promise<boolean> {
  if (!environmentId.value)
    return true
  if (silent && requestInFlight)
    return requestInFlight
  if (!silent)
    loading.value = true
  if (!silent)
    error.value = null
  const run = (async () => {
    try {
      await linkCaps.ensureLoaded()
      if (!linkCaps.enabled || !allowed.value)
        return true
      const data = await $api<{ items: JobDto[]; total: number }>(`/environments/${environmentId.value}/links/bulk/jobs`, {
        query: { page: page.value, pageSize: pageSize.value },
      })
      jobs.value = data.items ?? []
      total.value = data.total ?? 0
      if (silent)
        error.value = null
      return true
    }
    catch (e) {
      if (!silent)
        error.value = parseApiError(e)
      return false
    }
    finally {
      if (!silent)
        loading.value = false
    }
  })()
  if (silent) {
    requestInFlight = run
    run.finally(() => {
      if (requestInFlight === run)
        requestInFlight = null
    })
  }
  return run
}

function saveBlob(blob: Blob, name: string) {
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = name
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}

async function download(job: JobDto) {
  if (!environmentId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    const blob = await $api<Blob, 'blob'>(`/environments/${environmentId.value}/links/bulk/jobs/${job.id}/download`, { responseType: 'blob' })
    saveBlob(blob, job.resultFileName || `link-job-${job.id}`)
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function downloadErrors(job: JobDto) {
  if (!environmentId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    const raw = await $api<string, 'text'>(`/environments/${environmentId.value}/links/bulk/jobs/${job.id}/errors`, { responseType: 'text' })
    saveBlob(new Blob([raw], { type: 'application/json' }), `link-job-${job.id}-errors.json`)
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function cancel(job: JobDto) {
  if (!environmentId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/links/bulk/jobs/${job.id}/cancel`, { method: 'POST' })
    showNotice(t('links.l2.jobs.cancelRequested'))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

watch(page, () => { void load() })
watch(environmentId, () => { page.value = 1; void load() })
useAdaptivePolling(
  async () => {
    if (!hasActive.value)
      return true
    return load(true)
  },
  {
    // Poll quickly only while a job is active; idle page refreshes less often.
    intervalMs: () => hasActive.value ? 3000 : 15000,
    maxBackoffMs: 30_000,
    enabled: () => allowed.value,
  },
)
whenReady(() => { void load() })
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l2.jobs.title')" :subtitle="t('links.l2.jobs.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-upload-2-line" :to="'/links/import'">{{ t('links.l2.bulk.title') }}</VBtn>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load()">{{ t('links.l2.jobs.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="jobs-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !allowed" type="warning" variant="tonal" class="mb-3">{{ t('links.l2.common.forbidden') }}</VAlert>
    <template v-if="allowed">
      <VTable density="compact">
        <thead>
          <tr>
            <th scope="col">{{ t('links.l2.jobs.jobType') }}</th>
            <th scope="col">{{ t('links.l2.jobs.status') }}</th>
            <th scope="col">{{ t('links.l2.jobs.progress') }}</th>
            <th scope="col">{{ t('links.l2.jobs.created') }}</th>
            <th scope="col">{{ t('links.l2.jobs.actions') }}</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="job in jobs" :key="job.id">
            <td>{{ job.jobType }}</td>
            <td><VChip size="small" :color="statusColor(job.status)" variant="tonal">{{ job.status }}</VChip></td>
            <td style="min-width: 180px">
              <VProgressLinear :model-value="progressPercent(job)" height="6" rounded />
              <span class="text-caption">{{ job.processed }}/{{ job.total }} · ✓ {{ job.succeeded }} · ✗ {{ job.failed }}</span>
              <div v-if="job.errorMessage" class="text-caption text-error">{{ job.errorMessage }}</div>
            </td>
            <td>{{ formatDateTime(job.createdUtc) }}</td>
            <td>
              <div class="d-flex flex-wrap ga-1">
                <VBtn v-if="job.resultFileName" size="small" variant="tonal" :loading="busy" @click="download(job)">{{ t('links.l2.jobs.download') }}</VBtn>
                <VBtn v-if="job.jobType === 'Import'" size="small" variant="tonal" @click="downloadErrors(job)">{{ t('links.l2.jobs.errorReport') }}</VBtn>
                <VBtn v-if="job.status === 'Pending' || job.status === 'Running'" size="small" variant="tonal" color="error" :loading="busy" :disabled="job.cancelRequested" @click="cancel(job)">
                  {{ t('links.l2.jobs.cancel') }}
                </VBtn>
              </div>
            </td>
          </tr>
          <tr v-if="!jobs.length"><td colspan="5" class="text-center text-medium-emphasis">{{ t('links.l2.jobs.empty') }}</td></tr>
        </tbody>
      </VTable>
      <div class="d-flex justify-center mt-3">
        <VPagination v-model="page" :length="pageCount" :total-visible="7" />
      </div>
    </template>
  </TaraPageCard>
</template>
