<script setup lang="ts">
import { useTaraNotify } from '@/composables/useTaraNotify'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

interface LinkRow { id: string; title: string; shortUrl: string; status: string; isQuarantined?: boolean; quarantinedReason?: string | null }
interface BlocklistEntry { id: string; kind: string; pattern: string; reason?: string | null; createdAt: string; createdBy: string }
interface AbuseReport { id: string; linkId?: string | null; reportedUrl?: string | null; category: string; message: string; status: string; createdUtc: string; resolutionNote?: string | null }

const { t } = useI18n()
const linkCaps = useLinkCapabilitiesStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

const links = ref<LinkRow[]>([])
const selectedLinkId = ref('')
const quarantineReason = ref('')
const blocklist = ref<BlocklistEntry[]>([])
const reports = ref<AbuseReport[]>([])
const loading = ref(false)
const busy = ref(false)
const error = ref<string | null>(null)
const notice = ref<string | null>(null)
const newEntry = reactive({ kind: 'Domain', pattern: '', reason: '' })
const newReport = reactive({ linkId: '', reportedUrl: '', category: 'Spam', message: '' })
const categories = ['Spam', 'Phishing', 'Malware', 'Copyright', 'Other']

const allowed = computed(() => linkCaps.can('links.security.manage'))
const linkItems = computed(() => links.value.map(l => ({ title: `${l.title} — ${l.shortUrl}`, value: l.id })))
const selectedLink = computed(() => links.value.find(l => l.id === selectedLinkId.value) ?? null)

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
    const [linkList, entries, reportList] = await Promise.all([
      $api<{ items: LinkRow[] }>(`/environments/${environmentId.value}/links`, { query: { status: 'all', page: 1, pageSize: 100 } }),
      $api<BlocklistEntry[]>(`/environments/${environmentId.value}/link-security/blocklist`),
      $api<AbuseReport[]>(`/environments/${environmentId.value}/link-abuse-reports`),
    ])
    links.value = linkList.items ?? []
    blocklist.value = entries ?? []
    reports.value = reportList ?? []
    if (!selectedLinkId.value || !links.value.some(l => l.id === selectedLinkId.value))
      selectedLinkId.value = links.value[0]?.id ?? ''
  }
  catch (e) { error.value = parseApiError(e) }
  finally { loading.value = false }
}

async function quarantine() {
  if (!environmentId.value || !selectedLinkId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/links/${selectedLinkId.value}/quarantine`, {
      method: 'POST',
      body: { reason: quarantineReason.value.trim() || 'Quarantined from moderation UI' },
    })
    quarantineReason.value = ''
    showNotice(t('links.l2.moderation.quarantined'))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function release() {
  if (!environmentId.value || !selectedLinkId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/links/${selectedLinkId.value}/release`, { method: 'POST' })
    showNotice(t('links.l2.moderation.released'))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function addBlocklist() {
  if (!environmentId.value || !newEntry.pattern.trim() || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-security/blocklist`, {
      method: 'POST',
      body: { kind: newEntry.kind, pattern: newEntry.pattern.trim(), reason: newEntry.reason.trim() || null },
    })
    newEntry.pattern = ''
    newEntry.reason = ''
    showNotice(t('links.l2.moderation.blocklistAdded'))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function deleteEntry(entry: BlocklistEntry) {
  if (!environmentId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-security/blocklist/${entry.id}`, { method: 'DELETE' })
    showNotice(t('links.l2.moderation.blocklistDeleted'))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function createReport() {
  if (!environmentId.value || !newReport.message.trim() || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-abuse-reports`, {
      method: 'POST',
      body: {
        linkId: newReport.linkId || selectedLinkId.value || null,
        reportedUrl: newReport.reportedUrl.trim() || null,
        category: newReport.category,
        message: newReport.message.trim(),
      },
    })
    newReport.message = ''
    newReport.reportedUrl = ''
    showNotice(t('links.l2.moderation.reportCreated'))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function resolveReport(report: AbuseReport, status: 'Reviewed' | 'Dismissed') {
  if (!environmentId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-abuse-reports/${report.id}/resolve`, {
      method: 'POST',
      body: { status, resolutionNote: 'Handled from moderation UI' },
    })
    showNotice(t('links.l2.moderation.reportResolved'))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l2.moderation.title')" :subtitle="t('links.l2.moderation.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l2.jobs.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="moderation-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !allowed" type="warning" variant="tonal" class="mb-3">{{ t('links.l2.common.forbidden') }}</VAlert>

    <template v-if="allowed">
      <VRow>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l2.moderation.quarantineSection')">
            <VSelect v-model="selectedLinkId" :items="linkItems" :label="t('links.l2.common.selectLink')" class="mb-2" data-testid="moderation-link-select" />
            <div v-if="selectedLink" class="mb-3">
              <VChip :color="selectedLink.isQuarantined || selectedLink.status === 'Quarantined' ? 'error' : 'success'" variant="tonal">
                {{ selectedLink.status }}
              </VChip>
              <span v-if="selectedLink.quarantinedReason" class="text-caption ms-2">{{ selectedLink.quarantinedReason }}</span>
            </div>
            <VTextField v-model="quarantineReason" :label="t('links.l2.moderation.reason')" class="mb-2" data-testid="quarantine-reason" />
            <div class="d-flex flex-wrap ga-2">
              <VBtn color="error" variant="tonal" :loading="busy" :disabled="!selectedLinkId" prepend-icon="ri-forbid-2-line" data-testid="quarantine-submit" @click="quarantine">
                {{ t('links.l2.moderation.quarantine') }}
              </VBtn>
              <VBtn variant="tonal" color="success" :loading="busy" :disabled="!selectedLinkId" prepend-icon="ri-check-line" data-testid="release-submit" @click="release">
                {{ t('links.l2.moderation.release') }}
              </VBtn>
            </div>
            <VAlert type="info" variant="tonal" density="compact" class="mt-3">{{ t('links.l2.moderation.publishHint') }}</VAlert>
          </TaraPageCard>
        </VCol>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l2.moderation.blocklistSection')">
            <VRow>
              <VCol cols="6" md="4"><VSelect v-model="newEntry.kind" :items="['Domain', 'UrlPrefix']" :label="t('links.l2.moderation.kind')" /></VCol>
              <VCol cols="12" md="8"><VTextField v-model="newEntry.pattern" :label="t('links.l2.moderation.pattern')" dir="ltr" data-testid="blocklist-pattern" /></VCol>
              <VCol cols="12" md="8"><VTextField v-model="newEntry.reason" :label="t('links.l2.moderation.reason')" /></VCol>
              <VCol cols="12" md="4" class="d-flex align-center">
                <VBtn color="primary" :loading="busy" :disabled="!newEntry.pattern.trim()" data-testid="blocklist-add" @click="addBlocklist">{{ t('links.l2.moderation.addBlocklist') }}</VBtn>
              </VCol>
            </VRow>
            <VTable density="compact">
              <thead><tr><th scope="col">{{ t('links.l2.moderation.kind') }}</th><th scope="col">{{ t('links.l2.moderation.pattern') }}</th><th scope="col" /></tr></thead>
              <tbody>
                <tr v-for="entry in blocklist" :key="entry.id">
                  <td>{{ entry.kind }}</td>
                  <td dir="ltr">{{ entry.pattern }}</td>
                  <td class="text-end"><VBtn size="small" variant="text" color="error" @click="deleteEntry(entry)">{{ t('links.l2.moderation.delete') }}</VBtn></td>
                </tr>
                <tr v-if="!blocklist.length"><td colspan="3" class="text-center text-medium-emphasis">{{ t('links.common.empty') }}</td></tr>
              </tbody>
            </VTable>
          </TaraPageCard>
        </VCol>
      </VRow>

      <TaraPageCard class="mt-4" :title="t('links.l2.moderation.abuseSection')">
        <VRow>
          <VCol cols="12" md="3">
            <VSelect v-model="newReport.category" :items="categories" :label="t('links.l2.moderation.category')" />
          </VCol>
          <VCol cols="12" md="4"><VTextField v-model="newReport.reportedUrl" :label="t('links.l2.moderation.reportedUrl')" dir="ltr" /></VCol>
          <VCol cols="12" md="5"><VTextField v-model="newReport.message" :label="t('links.l2.moderation.message')" data-testid="report-message" /></VCol>
        </VRow>
        <VBtn color="primary" class="mb-4" :loading="busy" :disabled="!newReport.message.trim()" data-testid="report-create" @click="createReport">
          {{ t('links.l2.moderation.createReport') }}
        </VBtn>
        <VTable density="compact">
          <thead>
            <tr><th scope="col">{{ t('links.l2.moderation.category') }}</th><th scope="col">{{ t('links.l2.moderation.message') }}</th><th scope="col">{{ t('links.l2.jobs.status') }}</th><th scope="col" /></tr>
          </thead>
          <tbody>
            <tr v-for="report in reports" :key="report.id">
              <td>{{ report.category }}</td>
              <td>{{ report.message }}</td>
              <td><VChip size="small" variant="tonal" :color="report.status === 'Open' ? 'warning' : 'success'">{{ report.status }}</VChip></td>
              <td class="text-end">
                <template v-if="report.status === 'Open'">
                  <VBtn size="small" variant="tonal" :loading="busy" @click="resolveReport(report, 'Reviewed')">{{ t('links.l2.moderation.review') }}</VBtn>
                  <VBtn size="small" variant="text" :loading="busy" @click="resolveReport(report, 'Dismissed')">{{ t('links.l2.moderation.dismiss') }}</VBtn>
                </template>
              </td>
            </tr>
            <tr v-if="!reports.length"><td colspan="4" class="text-center text-medium-emphasis">{{ t('links.common.empty') }}</td></tr>
          </tbody>
        </VTable>
      </TaraPageCard>
    </template>
  </TaraPageCard>
</template>
