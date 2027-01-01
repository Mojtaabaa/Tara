<script setup lang="ts">
import { useTaraNotify } from '@/composables/useTaraNotify'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

interface LinkRow { id: string; title: string; shortUrl: string; status: string }
interface LinkDetail {
  id: string; title: string; validFromUtc?: string | null; validUntilUtc?: string | null; etag?: string | null
}
interface AccessPolicy {
  allowedCidrs?: string[] | null
  deniedCidrs?: string[] | null
  allowedCountries?: string[] | null
  deniedCountries?: string[] | null
  allowedDevices?: string[] | null
  deniedDevices?: string[] | null
  allowedBrowsers?: string[] | null
  deniedBrowsers?: string[] | null
  allowedOperatingSystems?: string[] | null
  deniedOperatingSystems?: string[] | null
  blockBots?: boolean
}
interface SecurityDto {
  hasPassword: boolean
  passwordUpdatedUtc?: string | null
  usageLimit?: number | null
  usedCount: number
  accessPolicy?: AccessPolicy | null
  rateLimitPerMinute?: number | null
  rateLimitDistributed: boolean
  rateLimitFailOpen: boolean
  etag?: string | null
}

const { t } = useI18n()
const { formatDateTime } = useTaraLocaleFormat()
const linkCaps = useLinkCapabilitiesStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

const links = ref<LinkRow[]>([])
const selectedLinkId = ref('')
const linkDetail = ref<LinkDetail | null>(null)
const security = ref<SecurityDto | null>(null)
const loading = ref(false)
const busy = ref(false)
const error = ref<string | null>(null)
const notice = ref<string | null>(null)

const password = ref('')
const usageLimit = ref<number | null>(null)
const resetUsage = ref(false)
const scheduleFrom = ref('')
const scheduleUntil = ref('')
const policyForm = reactive({
  allowedCidrs: '',
  deniedCidrs: '',
  allowedCountries: '',
  deniedCountries: '',
  allowedDevices: [] as string[],
  deniedDevices: [] as string[],
  allowedBrowsers: '',
  deniedBrowsers: '',
  allowedOperatingSystems: '',
  deniedOperatingSystems: '',
  blockBots: false,
  rateLimitPerMinute: null as number | null,
  rateLimitDistributed: false,
  rateLimitFailOpen: false,
})

const deviceOptions = ['Desktop', 'Mobile', 'Tablet', 'Bot', 'Other', 'Unknown']
const linkItems = computed(() => links.value.map(l => ({ title: `${l.title} — ${l.shortUrl}`, value: l.id })))
const canEdit = computed(() => linkCaps.can('links.update'))
const passwordEnabled = computed(() => linkCaps.feature('password'))
const usageEnabled = computed(() => linkCaps.feature('usage'))
const accessPolicyEnabled = computed(() => linkCaps.feature('accessPolicy'))

function showNotice(message: string) {
  useTaraNotify().success(message)
}

function splitList(value: string) {
  return value.split(',').map(x => x.trim()).filter(Boolean)
}

function joinList(value?: string[] | null) {
  return (value ?? []).join(', ')
}

function toLocalInput(iso?: string | null) {
  if (!iso) return ''
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) return ''
  const pad = (n: number) => `${n}`.padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
}

function toIsoOrNull(value: string) {
  if (!value) return null
  const d = new Date(value)
  return Number.isNaN(d.getTime()) ? null : d.toISOString()
}

async function loadSecurity() {
  if (!environmentId.value || !selectedLinkId.value) return
  const targetLinkId = selectedLinkId.value
  const [detail, sec] = await Promise.all([
    $api<LinkDetail>(`/environments/${environmentId.value}/links/${targetLinkId}`),
    $api<SecurityDto>(`/environments/${environmentId.value}/links/${targetLinkId}/security`),
  ])
  if (selectedLinkId.value !== targetLinkId)
    return
  linkDetail.value = detail
  security.value = sec
  usageLimit.value = sec.usageLimit ?? null
  resetUsage.value = false
  scheduleFrom.value = toLocalInput(detail.validFromUtc)
  scheduleUntil.value = toLocalInput(detail.validUntilUtc)
  const p = sec.accessPolicy ?? {}
  policyForm.allowedCidrs = joinList(p.allowedCidrs)
  policyForm.deniedCidrs = joinList(p.deniedCidrs)
  policyForm.allowedCountries = joinList(p.allowedCountries)
  policyForm.deniedCountries = joinList(p.deniedCountries)
  policyForm.allowedDevices = [...(p.allowedDevices ?? [])]
  policyForm.deniedDevices = [...(p.deniedDevices ?? [])]
  policyForm.allowedBrowsers = joinList(p.allowedBrowsers)
  policyForm.deniedBrowsers = joinList(p.deniedBrowsers)
  policyForm.allowedOperatingSystems = joinList(p.allowedOperatingSystems)
  policyForm.deniedOperatingSystems = joinList(p.deniedOperatingSystems)
  policyForm.blockBots = !!p.blockBots
  policyForm.rateLimitPerMinute = sec.rateLimitPerMinute ?? null
  policyForm.rateLimitDistributed = sec.rateLimitDistributed
  policyForm.rateLimitFailOpen = sec.rateLimitFailOpen
}

async function load() {
  if (!environmentId.value) return
  loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled) return
    const list = await $api<{ items: LinkRow[] }>(`/environments/${environmentId.value}/links`, { query: { status: 'all', page: 1, pageSize: 100 } })
    links.value = list.items ?? []
    if (!selectedLinkId.value || !links.value.some(l => l.id === selectedLinkId.value))
      selectedLinkId.value = links.value[0]?.id ?? ''
    if (selectedLinkId.value)
      await loadSecurity()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { loading.value = false }
}

async function withSecurityCall(action: () => Promise<void>, successMessage: string) {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    await action()
    await loadSecurity()
    showNotice(successMessage)
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function setPassword() {
  if (!environmentId.value || !selectedLinkId.value || !security.value) return
  await withSecurityCall(async () => {
    await $api(`/environments/${environmentId.value}/links/${selectedLinkId.value}/security/password`, {
      method: 'PUT',
      headers: { 'If-Match': security.value?.etag ?? '' },
      body: { password: password.value },
    })
    password.value = ''
  }, t('links.l2.secure.passwordUpdated'))
}

async function clearPassword() {
  if (!environmentId.value || !selectedLinkId.value || !security.value) return
  await withSecurityCall(async () => {
    await $api(`/environments/${environmentId.value}/links/${selectedLinkId.value}/security/password`, {
      method: 'DELETE',
      headers: { 'If-Match': security.value?.etag ?? '' },
    })
  }, t('links.l2.secure.passwordCleared'))
}

async function saveUsage() {
  if (!environmentId.value || !selectedLinkId.value || !security.value) return
  await withSecurityCall(async () => {
    await $api(`/environments/${environmentId.value}/links/${selectedLinkId.value}/security/usage`, {
      method: 'PUT',
      headers: { 'If-Match': security.value?.etag ?? '' },
      body: { usageLimit: usageLimit.value && usageLimit.value > 0 ? Number(usageLimit.value) : null, resetUsage: resetUsage.value },
    })
  }, t('links.l2.secure.usageUpdated'))
}

async function saveSchedule() {
  if (!environmentId.value || !selectedLinkId.value || !linkDetail.value) return
  await withSecurityCall(async () => {
    const from = toIsoOrNull(scheduleFrom.value)
    const until = toIsoOrNull(scheduleUntil.value)
    await $api(`/environments/${environmentId.value}/links/${selectedLinkId.value}`, {
      method: 'PUT',
      headers: { 'If-Match': linkDetail.value?.etag ?? '' },
      body: {
        validFromUtc: from,
        clearValidFrom: !from,
        validUntilUtc: until,
        clearValidUntil: !until,
      },
    })
  }, t('links.l2.secure.scheduleUpdated'))
}

async function savePolicy() {
  if (!environmentId.value || !selectedLinkId.value || !security.value) return
  await withSecurityCall(async () => {
    await $api(`/environments/${environmentId.value}/links/${selectedLinkId.value}/security/access-policy`, {
      method: 'PUT',
      headers: { 'If-Match': security.value?.etag ?? '' },
      body: {
        policy: {
          allowedCidrs: splitList(policyForm.allowedCidrs),
          deniedCidrs: splitList(policyForm.deniedCidrs),
          allowedCountries: splitList(policyForm.allowedCountries).map(x => x.toUpperCase()),
          deniedCountries: splitList(policyForm.deniedCountries).map(x => x.toUpperCase()),
          allowedDevices: policyForm.allowedDevices,
          deniedDevices: policyForm.deniedDevices,
          allowedBrowsers: splitList(policyForm.allowedBrowsers),
          deniedBrowsers: splitList(policyForm.deniedBrowsers),
          allowedOperatingSystems: splitList(policyForm.allowedOperatingSystems),
          deniedOperatingSystems: splitList(policyForm.deniedOperatingSystems),
          blockBots: policyForm.blockBots,
        },
        rateLimitPerMinute: policyForm.rateLimitPerMinute && policyForm.rateLimitPerMinute > 0 ? Number(policyForm.rateLimitPerMinute) : null,
        rateLimitDistributed: policyForm.rateLimitDistributed,
        rateLimitFailOpen: policyForm.rateLimitFailOpen,
      },
    })
  }, t('links.l2.secure.policyUpdated'))
}

watch(selectedLinkId, () => { void loadSecurity() })
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l2.secure.title')" :subtitle="t('links.l2.secure.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.l2.jobs.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="secure-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !canEdit" type="warning" variant="tonal" class="mb-3">{{ t('links.l2.common.forbidden') }}</VAlert>
    <VSelect
      v-model="selectedLinkId"
      :items="linkItems"
      :label="t('links.l2.common.selectLink')"
      :no-data-text="t('links.common.empty')"
      class="mb-4"
      data-testid="secure-link-select"
    />
    <VAlert v-if="linkCaps.loaded && linkCaps.enabled && !links.length" type="info" variant="tonal">{{ t('links.l2.secure.selectHint') }}</VAlert>

    <template v-if="security && linkDetail && canEdit">
      <VRow>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l2.secure.passwordSection')">
            <VAlert v-if="!passwordEnabled" type="info" variant="tonal" class="mb-3">{{ t('links.l2.secure.featureDisabled') }}</VAlert>
            <template v-else>
              <div class="mb-3">
                <VChip :color="security.hasPassword ? 'success' : 'default'" variant="tonal">
                  {{ security.hasPassword ? t('links.l2.secure.passwordProtected') : t('links.l2.secure.passwordNotSet') }}
                </VChip>
                <span v-if="security.passwordUpdatedUtc" class="text-caption ms-2">{{ t('links.l2.secure.passwordUpdated') }}: {{ formatDateTime(security.passwordUpdatedUtc) }}</span>
              </div>
              <VTextField
                v-model="password"
                type="password"
                data-testid="secure-password"
                :label="t('links.l2.secure.password')"
                autocomplete="new-password"
                class="mb-2"
              />
              <div class="d-flex flex-wrap ga-2">
                <VBtn color="primary" :loading="busy" :disabled="!password" prepend-icon="ri-lock-line" data-testid="secure-password-set" @click="setPassword">{{ t('links.l2.secure.setPassword') }}</VBtn>
                <VBtn variant="tonal" color="error" :loading="busy" :disabled="!security.hasPassword" prepend-icon="ri-lock-unlock-line" data-testid="secure-password-clear" @click="clearPassword">{{ t('links.l2.secure.clearPassword') }}</VBtn>
              </div>
            </template>
          </TaraPageCard>
        </VCol>
        <VCol cols="12" md="6">
          <TaraPageCard :title="t('links.l2.secure.usageSection')">
            <VAlert v-if="!usageEnabled" type="info" variant="tonal" class="mb-3">{{ t('links.l2.secure.featureDisabled') }}</VAlert>
            <template v-else>
              <div class="d-flex flex-wrap ga-2 mb-3">
                <VChip variant="tonal">{{ t('links.l2.secure.usedCount') }}: {{ security.usedCount }}</VChip>
                <VChip variant="tonal">{{ t('links.l2.secure.usageLimit') }}: {{ security.usageLimit ?? '—' }}</VChip>
                <VChip v-if="security.usageLimit" variant="tonal">{{ t('links.l2.secure.remaining') }}: {{ Math.max(0, security.usageLimit - security.usedCount) }}</VChip>
              </div>
              <VTextField v-model.number="usageLimit" type="number" min="1" :label="t('links.l2.secure.usageLimit')" class="mb-2" data-testid="secure-usage-limit" />
              <VCheckbox v-model="resetUsage" :label="t('links.l2.secure.resetUsage')" hide-details class="mb-2" data-testid="secure-usage-reset" />
              <VBtn color="primary" :loading="busy" prepend-icon="ri-save-3-line" data-testid="secure-usage-save" @click="saveUsage">{{ t('links.l2.secure.setUsage') }}</VBtn>
            </template>
          </TaraPageCard>
        </VCol>
      </VRow>

      <TaraPageCard class="mt-4" :title="t('links.l2.secure.scheduleSection')">
        <VRow>
          <VCol cols="12" md="4"><TaraDatePicker v-model="scheduleFrom" type="datetime-local" :label="t('links.l2.secure.validFrom')" data-testid="schedule-from" /></VCol>
          <VCol cols="12" md="4"><TaraDatePicker v-model="scheduleUntil" type="datetime-local" :label="t('links.l2.secure.validUntil')" data-testid="schedule-until" /></VCol>
          <VCol cols="12" md="4" class="d-flex align-center">
            <VBtn color="primary" :loading="busy" prepend-icon="ri-save-3-line" data-testid="schedule-save" @click="saveSchedule">{{ t('links.l2.secure.saveSchedule') }}</VBtn>
          </VCol>
        </VRow>
      </TaraPageCard>

      <TaraPageCard class="mt-4" :title="t('links.l2.secure.policySection')">
        <VAlert v-if="!accessPolicyEnabled" type="info" variant="tonal" class="mb-3">{{ t('links.l2.secure.featureDisabled') }}</VAlert>
        <template v-else>
          <VAlert type="info" variant="tonal" density="compact" class="mb-3">{{ t('links.l2.secure.geoHint') }}</VAlert>
          <VRow>
            <VCol cols="12" md="6"><VTextField v-model="policyForm.allowedCidrs" :label="t('links.l2.secure.allowedCidrs')" :hint="t('links.l2.secure.commaHint')" persistent-hint dir="ltr" data-testid="policy-allowed-cidrs" /></VCol>
            <VCol cols="12" md="6"><VTextField v-model="policyForm.deniedCidrs" :label="t('links.l2.secure.deniedCidrs')" :hint="t('links.l2.secure.commaHint')" persistent-hint dir="ltr" data-testid="policy-denied-cidrs" /></VCol>
            <VCol cols="12" md="6"><VTextField v-model="policyForm.allowedCountries" :label="t('links.l2.secure.allowedCountries')" :hint="t('links.l2.secure.commaHint')" persistent-hint dir="ltr" /></VCol>
            <VCol cols="12" md="6"><VTextField v-model="policyForm.deniedCountries" :label="t('links.l2.secure.deniedCountries')" :hint="t('links.l2.secure.commaHint')" persistent-hint dir="ltr" /></VCol>
            <VCol cols="12" md="6">
              <VSelect v-model="policyForm.allowedDevices" :items="deviceOptions" multiple chips :label="t('links.l2.secure.allowedDevices')" />
            </VCol>
            <VCol cols="12" md="6">
              <VSelect v-model="policyForm.deniedDevices" :items="deviceOptions" multiple chips :label="t('links.l2.secure.deniedDevices')" data-testid="policy-denied-devices" />
            </VCol>
            <VCol cols="12" md="6"><VTextField v-model="policyForm.allowedBrowsers" :label="t('links.l2.secure.allowedBrowsers')" :hint="t('links.l2.secure.commaHint')" persistent-hint /></VCol>
            <VCol cols="12" md="6"><VTextField v-model="policyForm.deniedBrowsers" :label="t('links.l2.secure.deniedBrowsers')" :hint="t('links.l2.secure.commaHint')" persistent-hint /></VCol>
            <VCol cols="12" md="6"><VTextField v-model="policyForm.allowedOperatingSystems" :label="t('links.l2.secure.allowedOperatingSystems')" :hint="t('links.l2.secure.commaHint')" persistent-hint /></VCol>
            <VCol cols="12" md="6"><VTextField v-model="policyForm.deniedOperatingSystems" :label="t('links.l2.secure.deniedOperatingSystems')" :hint="t('links.l2.secure.commaHint')" persistent-hint /></VCol>
            <VCol cols="12" md="3" class="d-flex align-center"><VSwitch v-model="policyForm.blockBots" :label="t('links.l2.secure.blockBots')" hide-details data-testid="policy-block-bots" /></VCol>
            <VCol cols="12" md="3"><VTextField v-model.number="policyForm.rateLimitPerMinute" type="number" min="1" :label="t('links.l2.secure.rateLimit')" data-testid="policy-rate-limit" /></VCol>
            <VCol cols="12" md="3" class="d-flex align-center"><VSwitch v-model="policyForm.rateLimitDistributed" :label="t('links.l2.secure.distributedRateLimit')" hide-details data-testid="policy-distributed" /></VCol>
            <VCol cols="12" md="3" class="d-flex align-center"><VSwitch v-model="policyForm.rateLimitFailOpen" :label="t('links.l2.secure.failOpen')" hide-details data-testid="policy-fail-open" /></VCol>
          </VRow>
          <VBtn color="primary" :loading="busy" prepend-icon="ri-save-3-line" data-testid="policy-save" @click="savePolicy">{{ t('links.l2.secure.savePolicy') }}</VBtn>
        </template>
      </TaraPageCard>
    </template>
  </TaraPageCard>
</template>
