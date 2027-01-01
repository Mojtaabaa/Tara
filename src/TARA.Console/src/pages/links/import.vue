<script setup lang="ts">
import { useTaraNotify } from '@/composables/useTaraNotify'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

interface DomainDto { id: string; host: string }
interface ImportError { rowNumber: number; field: string; message: string }
interface ImportRow { rowNumber: number; title?: string; slug?: string; host?: string; destinationUrl?: string; valid: boolean; error?: string }
interface PreviewDto { totalRows: number; validRows: number; invalidRows: number; rows: ImportRow[]; errors: ImportError[] }
interface JobCreated { id: string; status: string }

const { t } = useI18n()
const router = useRouter()
const linkCaps = useLinkCapabilitiesStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

const tab = ref<'import' | 'export'>('import')
const file = ref<File | null>(null)
const duplicatePolicy = ref<'Skip' | 'Update' | 'Fail'>('Skip')
const previewResult = ref<PreviewDto | null>(null)
const previewLoading = ref(false)
const busy = ref(false)
const loading = ref(false)
const error = ref<string | null>(null)
const notice = ref<string | null>(null)
const exportFormat = ref<'csv' | 'xlsx'>('csv')
const exportStatus = ref('all')
const exportDomainId = ref('')
const domains = ref<DomainDto[]>([])

const allowed = computed(() => linkCaps.can('links.bulk.manage') && linkCaps.feature('bulk'))

function showNotice(message: string) {
  useTaraNotify().success(message)
}

async function load() {
  if (!environmentId.value) return
  loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled || !allowed.value) return
    domains.value = await $api<DomainDto[]>(`/environments/${environmentId.value}/link-domains`)
  }
  catch (e) { error.value = parseApiError(e) }
  finally { loading.value = false }
}

function onFileChange(event: Event) {
  const input = event.target as HTMLInputElement
  file.value = input.files?.[0] ?? null
  previewResult.value = null
}

function buildImportForm(includePolicy: boolean) {
  const form = new FormData()
  if (file.value) form.append('file', file.value)
  if (includePolicy) form.append('duplicatePolicy', duplicatePolicy.value)
  return form
}

async function previewImport() {
  if (!environmentId.value || busy.value) return
  if (!file.value) { error.value = t('links.l2.bulk.fileRequired'); return }
  busy.value = true
  error.value = null
  previewLoading.value = true
  try {
    previewResult.value = await $api<PreviewDto>(`/environments/${environmentId.value}/links/bulk/import/preview`, {
      method: 'POST',
      body: buildImportForm(false),
    })
    showNotice(t('links.l2.bulk.previewDone'))
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false; previewLoading.value = false }
}

async function startImport() {
  if (!environmentId.value || busy.value) return
  if (!file.value) { error.value = t('links.l2.bulk.fileRequired'); return }
  busy.value = true
  error.value = null
  try {
    const job = await $api<JobCreated>(`/environments/${environmentId.value}/links/bulk/import`, {
      method: 'POST',
      body: buildImportForm(true),
    })
    showNotice(`${t('links.l2.bulk.jobCreated')}: ${job.id.slice(0, 8)}`)
    await router.push('/links/jobs')
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function startExport() {
  if (!environmentId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    const job = await $api<JobCreated>(`/environments/${environmentId.value}/links/bulk/export`, {
      method: 'POST',
      body: {
        format: exportFormat.value,
        status: exportStatus.value,
        domainId: exportDomainId.value || null,
      },
    })
    showNotice(`${t('links.l2.bulk.jobCreated')}: ${job.id.slice(0, 8)}`)
    await router.push('/links/jobs')
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l2.bulk.title')" :subtitle="t('links.l2.bulk.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-history-line" :to="'/links/jobs'">{{ t('links.l2.jobs.title') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="import-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !allowed" type="warning" variant="tonal" class="mb-3">
      {{ linkCaps.enabled && !linkCaps.feature('bulk') ? t('links.l2.common.forbidden') : t('links.l2.common.forbidden') }}
    </VAlert>

    <template v-if="allowed">
      <VTabs v-model="tab" class="mb-4">
        <VTab value="import">{{ t('links.l2.bulk.importTab') }}</VTab>
        <VTab value="export">{{ t('links.l2.bulk.exportTab') }}</VTab>
      </VTabs>
      <VTabsWindow v-model="tab">
        <VTabsWindowItem value="import">
          <VAlert type="info" variant="tonal" density="compact" class="mb-3">{{ t('links.l2.bulk.hint') }}</VAlert>
          <VRow>
            <VCol cols="12" md="5">
              <VFileInput :label="t('links.l2.bulk.file')" accept=".csv,.xlsx" prepend-icon="ri-upload-2-line" data-testid="import-file" @change="onFileChange" />
            </VCol>
            <VCol cols="12" md="3">
              <VSelect v-model="duplicatePolicy" :label="t('links.l2.bulk.duplicatePolicy')" data-testid="import-duplicate-policy" :items="[
                { title: t('links.l2.bulk.skip'), value: 'Skip' },
                { title: t('links.l2.bulk.update'), value: 'Update' },
                { title: t('links.l2.bulk.fail'), value: 'Fail' },
              ]" />
            </VCol>
            <VCol cols="12" md="4" class="d-flex align-center flex-wrap ga-2">
              <VBtn variant="tonal" :loading="previewLoading" :disabled="!file" prepend-icon="ri-eye-line" data-testid="import-preview" @click="previewImport">{{ t('links.l2.bulk.preview') }}</VBtn>
              <VBtn color="primary" :loading="busy" :disabled="!file" prepend-icon="ri-play-line" data-testid="import-start" @click="startImport">{{ t('links.l2.bulk.startImport') }}</VBtn>
            </VCol>
          </VRow>
          <template v-if="previewResult">
            <div class="d-flex flex-wrap ga-2 mb-3">
              <VChip variant="tonal" data-testid="import-valid-count">{{ t('links.l2.bulk.validRows') }}: {{ previewResult.validRows }}</VChip>
              <VChip variant="tonal" color="error" data-testid="import-invalid-count">{{ t('links.l2.bulk.invalidRows') }}: {{ previewResult.invalidRows }}</VChip>
              <VChip variant="tonal">Rows: {{ previewResult.totalRows }}</VChip>
            </div>
            <template v-if="previewResult.errors.length">
              <h3 class="text-subtitle-2 mb-2" data-testid="import-errors-title">{{ t('links.l2.bulk.errors') }}</h3>
              <VTable density="compact" class="mb-4">
                <thead><tr><th scope="col">#</th><th scope="col">{{ t('links.l2.bulk.errors') }}</th></tr></thead>
                <tbody>
                  <tr v-for="(err, idx) in previewResult.errors.slice(0, 50)" :key="idx">
                    <td>{{ err.rowNumber }}</td>
                    <td>{{ err.message }}</td>
                  </tr>
                </tbody>
              </VTable>
            </template>
            <VTable density="compact">
              <thead>
                <tr>
                  <th scope="col">#</th><th scope="col">{{ t('links.table.title') }}</th><th scope="col">{{ t('links.table.slug') }}</th>
                  <th scope="col">{{ t('links.table.domain') }}</th><th scope="col">{{ t('links.table.destination') }}</th><th scope="col">Valid</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="row in previewResult.rows.slice(0, 100)" :key="row.rowNumber">
                  <td>{{ row.rowNumber }}</td>
                  <td>{{ row.title || '—' }}</td>
                  <td dir="ltr">{{ row.slug || '—' }}</td>
                  <td dir="ltr">{{ row.host || '—' }}</td>
                  <td dir="ltr">{{ row.destinationUrl || '—' }}</td>
                  <td>
                    <VChip size="small" :color="row.valid ? 'success' : 'error'" variant="tonal">{{ row.valid ? '✓' : '✗' }}</VChip>
                  </td>
                </tr>
                <tr v-if="!previewResult.rows.length"><td colspan="6" class="text-center text-medium-emphasis">{{ t('links.common.empty') }}</td></tr>
              </tbody>
            </VTable>
          </template>
        </VTabsWindowItem>
        <VTabsWindowItem value="export">
          <VRow>
            <VCol cols="12" md="3">
              <VSelect v-model="exportFormat" :items="['csv', 'xlsx']" :label="t('links.l2.bulk.format')" data-testid="export-format" />
            </VCol>
            <VCol cols="12" md="3">
              <VSelect v-model="exportStatus" data-testid="export-status" :items="[
                { title: t('links.l2.common.all'), value: 'all' },
                { title: t('links.status.active'), value: 'active' },
                { title: t('links.status.disabled'), value: 'disabled' },
                { title: t('links.status.expired'), value: 'expired' },
                { title: t('links.status.deleted'), value: 'deleted' },
              ]" :label="t('links.l2.bulk.statusFilter')" />
            </VCol>
            <VCol cols="12" md="3">
              <VSelect v-model="exportDomainId" :items="[{ title: t('links.l2.common.all'), value: '' }, ...domains.map(d => ({ title: d.host, value: d.id }))]" :label="t('links.table.domain')" />
            </VCol>
            <VCol cols="12" md="3" class="d-flex align-center">
              <VBtn color="primary" :loading="busy" prepend-icon="ri-file-download-line" data-testid="export-start" @click="startExport">{{ t('links.l2.bulk.startExport') }}</VBtn>
            </VCol>
          </VRow>
        </VTabsWindowItem>
      </VTabsWindow>
    </template>
  </TaraPageCard>
</template>
