<script setup lang="ts">
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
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
let timer: ReturnType<typeof setInterval> | null = null

const allowed = computed(() => linkCaps.can('links.bulk.manage') && linkCaps.feature('bulk'))
const pageCount = computed(() => Math.max(1, Math.ceil(total.value / pageSize.value)))
const hasActive = computed(() => jobs.value.some(j => j.status === 'Pending' || j.status === 'Running'))

function showNotice(message: string) {
  notice.value = message
  setTimeout(() => { if (notice.value === message) notice.value = null }, 3500)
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

async function load(silent = false) {
  if (!environmentId.value) return
  if (!silent) loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled || !allowed.value) return
    const data = await $api<{ items: JobDto[]; total: number }>(`/environments/${environmentId.value}/links/bulk/jobs`, {
      query: { page: page.value, pageSize: pageSize.value },
    })
    jobs.value = data.items ?? []
    total.value = data.total ?? 0
  }
  catch (e) { if (!silent) error.value = parseApiError(e) }
  finally { if (!silent) loading.value = false }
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
    const blob = await $api<Blob>(`/environments/${environmentId.value}/links/bulk/jobs/${job.id}/download`, { responseType: 'blob' })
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
    const raw = await $api<string>(`/environments/${environmentId.value}/links/bulk/jobs/${job.id}/errors`, { responseType: 'text' })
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
onMounted(() => {
  timer = setInterval(() => {
    if (document.visibilityState === 'visible' && hasActive.value) void load(true)
  }, 3000)
})
onBeforeUnmount(() => { if (timer) clearInterval(timer) })
whenReady(load)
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
            <th>{{ t('links.l2.jobs.jobType') }}</th>
            <th>{{ t('links.l2.jobs.status') }}</th>
            <th>{{ t('links.l2.jobs.progress') }}</th>
            <th>{{ t('links.l2.jobs.created') }}</th>
            <th>{{ t('links.l2.jobs.actions') }}</th>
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
            <td>{{ new Date(job.createdUtc).toLocaleString() }}</td>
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
