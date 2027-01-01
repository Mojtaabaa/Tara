<script setup lang="ts">
import { useTaraNotify } from '@/composables/useTaraNotify'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

interface LinkRow { id: string; title: string; shortUrl: string; status: string }
interface QrTemplate { id: string; name: string; options: QrOptions; etag?: string | null }
interface QrOptions {
  format: 'png' | 'svg'
  size: number
  foregroundColor: string
  backgroundColor: string
  transparentBackground: boolean
  quietZoneModules: number
  errorCorrectionLevel: 'L' | 'M' | 'Q' | 'H'
  logoBase64?: string | null
  logoSizePercent: number
}

const { t } = useI18n()
const linkCaps = useLinkCapabilitiesStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

const links = ref<LinkRow[]>([])
const selectedLinkId = ref('')
const selectedBulk = ref<string[]>([])
const templates = ref<QrTemplate[]>([])
const selectedTemplateId = ref('')
const templateName = ref('')
const loading = ref(false)
const busy = ref(false)
const error = ref<string | null>(null)
const notice = ref<string | null>(null)
const previewUrl = ref<string | null>(null)
const previewKind = ref<'png' | 'svg'>('png')
const previewBlob = ref<Blob | null>(null)

const options = reactive<QrOptions>({
  format: 'png',
  size: 512,
  foregroundColor: '#000000',
  backgroundColor: '#FFFFFF',
  transparentBackground: false,
  quietZoneModules: 4,
  errorCorrectionLevel: 'M',
  logoBase64: null,
  logoSizePercent: 20,
})

const canUse = computed(() => linkCaps.can('links.qrcode.generate') && linkCaps.feature('qr'))
const bulkAllowed = computed(() => canUse.value && linkCaps.can('links.bulk.manage') && linkCaps.feature('bulk'))
const linkItems = computed(() => links.value.map(l => ({ title: `${l.title} — ${l.shortUrl}`, value: l.id })))

function showNotice(message: string) {
  useTaraNotify().success(message)
}

function revokePreview() {
  if (previewUrl.value) {
    URL.revokeObjectURL(previewUrl.value)
    previewUrl.value = null
  }
  previewBlob.value = null
}

async function load() {
  if (!environmentId.value) return
  loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled) return
    if (!canUse.value) return
    const [list, templateList] = await Promise.all([
      $api<{ items: LinkRow[] }>(`/environments/${environmentId.value}/links`, { query: { status: 'all', page: 1, pageSize: 100 } }),
      $api<QrTemplate[]>(`/environments/${environmentId.value}/link-qr-templates`),
    ])
    links.value = list.items ?? []
    templates.value = templateList ?? []
    if (!selectedLinkId.value && links.value.length) selectedLinkId.value = links.value[0].id
  }
  catch (e) { error.value = parseApiError(e) }
  finally { loading.value = false }
}

async function generateBlob(): Promise<{ blob: Blob; format: 'png' | 'svg' }> {
  if (!environmentId.value || !selectedLinkId.value) throw new Error(t('links.l2.common.selectLink'))
  const blob = await $api<Blob, 'blob'>(`/environments/${environmentId.value}/links/${selectedLinkId.value}/qr`, {
    method: 'POST',
    body: { ...options, logoBase64: options.logoBase64 || null },
    responseType: 'blob',
  })
  return { blob, format: options.format }
}

async function preview() {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    const { blob, format } = await generateBlob()
    revokePreview()
    previewBlob.value = blob
    previewKind.value = format
    previewUrl.value = URL.createObjectURL(blob)
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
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

async function download() {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    const { blob, format } = await generateBlob()
    saveBlob(blob, `tara-link-qr.${format}`)
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

function onLogoSelected(event: Event) {
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) return
  if (file.type !== 'image/png' || file.size > 256 * 1024) {
    error.value = t('links.l2.qr.invalidLogo')
    input.value = ''
    return
  }
  const reader = new FileReader()
  reader.onload = () => { options.logoBase64 = String(reader.result ?? '') }
  reader.onerror = () => { error.value = t('links.l2.qr.invalidLogo') }
  reader.readAsDataURL(file)
}

function removeLogo() {
  options.logoBase64 = null
}

function applyTemplate() {
  const template = templates.value.find(x => x.id === selectedTemplateId.value)
  if (!template) return
  Object.assign(options, template.options, { logoBase64: options.logoBase64 })
}

async function saveTemplate() {
  if (!environmentId.value || !templateName.value.trim() || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-qr-templates`, {
      method: 'POST',
      body: { name: templateName.value.trim(), options: { ...options, logoBase64: null } },
    })
    templateName.value = ''
    showNotice(t('links.l2.qr.templateSaved'))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function deleteTemplate() {
  if (!environmentId.value || !selectedTemplateId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-qr-templates/${selectedTemplateId.value}`, { method: 'DELETE' })
    selectedTemplateId.value = ''
    showNotice(t('links.l2.qr.templateDeleted'))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

function toggleAllBulk(event: Event) {
  const checked = (event.target as HTMLInputElement).checked
  selectedBulk.value = checked ? links.value.map(l => l.id) : []
}

async function downloadBulkZip() {
  if (!environmentId.value || !selectedBulk.value.length || busy.value) return
  busy.value = true
  error.value = null
  try {
    const blob = await $api<Blob, 'blob'>(`/environments/${environmentId.value}/links/bulk/qr`, {
      method: 'POST',
      body: { linkIds: selectedBulk.value, options: { ...options, logoBase64: options.logoBase64 || null } },
      responseType: 'blob',
    })
    saveBlob(blob, 'tara-link-qr.zip')
    showNotice(t('links.l2.qr.downloadZipDone'))
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

onBeforeUnmount(revokePreview)
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l2.qr.title')" :subtitle="t('links.l2.qr.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l2.jobs.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="qr-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !canUse" type="warning" variant="tonal" class="mb-3">
      {{ linkCaps.enabled && !linkCaps.feature('qr') ? t('links.l2.qr.featureDisabled') : t('links.l2.common.forbidden') }}
    </VAlert>
    <template v-if="canUse">
      <VRow>
        <VCol cols="12" md="4">
          <VSelect v-model="selectedLinkId" :items="linkItems" :label="t('links.l2.common.selectLink')" :no-data-text="t('links.common.empty')" data-testid="qr-link-select" />
        </VCol>
        <VCol cols="6" md="2">
          <VSelect v-model="options.format" :items="['png', 'svg']" :label="t('links.l2.qr.format')" data-testid="qr-format" />
        </VCol>
        <VCol cols="6" md="2">
          <VTextField v-model.number="options.size" type="number" min="128" max="2048" :label="t('links.l2.qr.size')" data-testid="qr-size" />
        </VCol>
        <VCol cols="6" md="2">
          <VSelect v-model="options.errorCorrectionLevel" :items="['L', 'M', 'Q', 'H']" :label="t('links.l2.qr.ecc')" />
        </VCol>
        <VCol cols="6" md="2">
          <VTextField v-model.number="options.quietZoneModules" type="number" min="0" max="16" :label="t('links.l2.qr.quietZone')" />
        </VCol>
        <VCol cols="6" md="3">
          <VTextField v-model="options.foregroundColor" :label="t('links.l2.qr.foreground')" dir="ltr" />
        </VCol>
        <VCol cols="6" md="3">
          <VTextField v-model="options.backgroundColor" :label="t('links.l2.qr.background')" dir="ltr" />
        </VCol>
        <VCol cols="6" md="2">
          <VTextField v-model.number="options.logoSizePercent" type="number" min="10" max="30" :label="t('links.l2.qr.logoSize')" />
        </VCol>
        <VCol cols="6" md="2" class="d-flex align-center">
          <VSwitch v-model="options.transparentBackground" :label="t('links.l2.qr.transparent')" hide-details />
        </VCol>
        <VCol cols="12" md="4">
          <VFileInput
            :label="t('links.l2.qr.logo')"
            accept="image/png"
            :hint="t('links.l2.qr.logoHint')"
            prepend-icon="ri-image-add-line"
            @change="onLogoSelected"
          />
          <VBtn v-if="options.logoBase64" size="small" variant="text" class="mt-n2" @click="removeLogo">{{ t('links.l2.qr.removeLogo') }}</VBtn>
        </VCol>
      </VRow>

      <div class="d-flex flex-wrap ga-2 mb-4">
        <VBtn color="primary" :loading="busy" prepend-icon="ri-eye-line" data-testid="qr-preview" @click="preview">{{ t('links.l2.qr.preview') }}</VBtn>
        <VBtn variant="tonal" :loading="busy" prepend-icon="ri-download-2-line" data-testid="qr-download" @click="download">{{ t('links.l2.qr.download') }}</VBtn>
      </div>

      <VRow>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l2.qr.preview')">
            <div class="d-flex justify-center align-center" style="min-height: 260px">
              <template v-if="previewUrl">
                <img v-if="previewKind === 'png'" :src="previewUrl" :alt="t('links.l2.qr.preview')" style="max-height: 420px; max-width: 100%" data-testid="qr-preview-image">
                <object v-else :data="previewUrl" type="image/svg+xml" width="100%" height="420" data-testid="qr-preview-svg" />
              </template>
              <span v-else class="text-medium-emphasis">{{ t('links.l2.qr.previewEmpty') }}</span>
            </div>
          </TaraPageCard>
        </VCol>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l2.qr.templates')">
            <VSelect
              v-model="selectedTemplateId"
              :items="templates.map(x => ({ title: x.name, value: x.id }))"
              :label="t('links.l2.qr.templates')"
              class="mb-2"
            />
            <div class="d-flex flex-wrap ga-2 mb-4">
              <VBtn size="small" variant="tonal" :disabled="!selectedTemplateId" @click="applyTemplate">{{ t('links.l2.qr.loadTemplate') }}</VBtn>
              <VBtn size="small" variant="tonal" color="error" :disabled="!selectedTemplateId || busy" @click="deleteTemplate">{{ t('links.l2.qr.deleteTemplate') }}</VBtn>
            </div>
            <VTextField v-model="templateName" :label="t('links.l2.qr.templateName')" class="mb-2" data-testid="qr-template-name" />
            <VBtn size="small" color="primary" :loading="busy" :disabled="!templateName.trim()" data-testid="qr-template-save" @click="saveTemplate">{{ t('links.l2.qr.saveTemplate') }}</VBtn>
          </TaraPageCard>
        </VCol>
      </VRow>

      <TaraPageCard v-if="bulkAllowed" class="mt-4" :title="t('links.l2.qr.bulkZip')">
        <div class="d-flex align-center ga-2 mb-3 flex-wrap">
          <VCheckbox
            :model-value="selectedBulk.length === links.length && links.length > 0"
            :label="t('links.l2.qr.selectAll')"
            hide-details
            @change="toggleAllBulk"
          />
          <VBtn size="small" variant="text" @click="selectedBulk = []">{{ t('links.l2.qr.clearSelection') }}</VBtn>
          <VBtn color="primary" size="small" :loading="busy" :disabled="!selectedBulk.length" prepend-icon="ri-file-zip-line" data-testid="qr-bulk-download" @click="downloadBulkZip">
            {{ t('links.l2.qr.downloadZip') }}
          </VBtn>
        </div>
        <VTable density="compact">
          <thead><tr><th scope="col" /><th scope="col">{{ t('links.table.title') }}</th><th scope="col">{{ t('links.table.shortUrl') }}</th></tr></thead>
          <tbody>
            <tr v-for="row in links" :key="row.id">
              <td><VCheckbox v-model="selectedBulk" :value="row.id" hide-details data-testid="qr-bulk-check" /></td>
              <td>{{ row.title }}</td>
              <td dir="ltr">{{ row.shortUrl }}</td>
            </tr>
            <tr v-if="!links.length"><td colspan="3" class="text-center text-medium-emphasis">{{ t('links.common.empty') }}</td></tr>
          </tbody>
        </VTable>
      </TaraPageCard>
    </template>
  </TaraPageCard>
</template>
