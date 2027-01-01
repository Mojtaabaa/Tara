<script setup lang="ts">
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

const { t } = useI18n()
const { formatDate, formatDateTime } = useTaraLocaleFormat()
const linkCaps = useLinkCapabilitiesStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

interface DomainDto {
  id: string
  host: string
  tenantId: string
  tenantExternalKey?: string | null
  isDefault: boolean
  isDefaultForTenant: boolean
  enabled: boolean
  verificationStatus: string
  verificationMethod?: string | null
  dnsStatus: string
  lastDnsCheckedUtc?: string | null
  healthStatus: string
  certificateThumbprint?: string | null
  certificateExpiresUtc?: string | null
  linkCount: number
  enabledLinkCount: number
  verificationRecordName?: string | null
  verificationToken?: string | null
  etag?: string | null
}
interface TenantDto { id: string; externalKey: string; enabled: boolean }

const domains = ref<DomainDto[]>([])
const tenants = ref<TenantDto[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
const busy = ref(false)

const createOpen = ref(false)
const createForm = reactive({ host: '', tenantId: '', verificationMethod: 'DnsTxt' })
const verifyOpen = ref(false)
const verifyForm = reactive({ domainId: '', method: 'DnsTxt', evidence: '' })
const verifyTarget = computed(() => domains.value.find(d => d.id === verifyForm.domainId))

async function load() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled)
      return
    domains.value = await $api<DomainDto[]>(`/environments/${environmentId.value}/link-domains`)
    try {
      tenants.value = await $api<TenantDto[]>(`/environments/${environmentId.value}/gateway/tenants`)
    }
    catch {
      tenants.value = []
    }
  }
  catch (e) { error.value = parseApiError(e) }
  finally { loading.value = false }
}

async function createDomain() {
  if (!environmentId.value || busy.value)
    return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-domains`, {
      method: 'POST',
      body: {
        host: createForm.host.trim(),
        tenantId: createForm.tenantId || null,
        verificationMethod: createForm.verificationMethod,
      },
    })
    createOpen.value = false
    createForm.host = ''
    createForm.tenantId = ''
    createForm.verificationMethod = 'DnsTxt'
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

function openVerify(domain: DomainDto) {
  verifyForm.domainId = domain.id
  verifyForm.method = domain.verificationMethod || 'DnsTxt'
  verifyForm.evidence = ''
  verifyOpen.value = true
}

async function verifyDomain() {
  if (!environmentId.value || busy.value)
    return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-domains/${verifyForm.domainId}/verify`, {
      method: 'POST',
      body: { method: verifyForm.method, evidence: verifyForm.evidence || null },
    })
    verifyOpen.value = false
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function updateDomain(domain: DomainDto, changes: Record<string, any>) {
  if (!environmentId.value || busy.value)
    return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-domains/${domain.id}`, {
      method: 'PUT',
      headers: domain.etag ? { 'If-Match': domain.etag } : {},
      body: changes,
    })
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function editDomainMetadata(domain: DomainDto) {
  const thumbprint = globalThis.prompt(t('links.domains.certPrompt'), domain.certificateThumbprint ?? '')
  if (thumbprint === null)
    return
  const expiry = globalThis.prompt(t('links.domains.expiryPrompt'), domain.certificateExpiresUtc ?? '')
  if (expiry === null)
    return
  await updateDomain(domain, {
    certificateThumbprint: thumbprint.trim() || '',
    certificateExpiresUtc: expiry.trim() ? new Date(expiry.trim()).toISOString() : null,
  })
}

async function removeDomain(domain: DomainDto) {
  if (!environmentId.value || busy.value || !globalThis.confirm(t('links.domains.confirmDelete')))
    return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-domains/${domain.id}`, {
      method: 'DELETE',
      headers: domain.etag ? { 'If-Match': domain.etag } : {},
    })
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

function statusColor(status: string) {
  return status === 'Verified' ? 'success' : status === 'Rejected' ? 'error' : 'warning'
}

watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.menu.domains')" :subtitle="t('links.domains.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.common.refresh') }}</VBtn>
      <VBtn v-if="linkCaps.can('links.domains.manage')" color="primary" prepend-icon="ri-add-line" data-testid="domain-add" @click="createOpen = true">{{ t('links.domains.add') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !linkCaps.enabled" type="info" variant="tonal">{{ t('links.common.disabled') }}</VAlert>
    <VTable density="compact" class="text-no-wrap">
      <thead>
        <tr>
          <th scope="col">{{ t('links.table.domain') }}</th>
          <th scope="col">{{ t('links.table.tenant') }}</th>
          <th scope="col">{{ t('links.domains.verification') }}</th>
          <th scope="col">{{ t('links.domains.dns') }}</th>
          <th scope="col">{{ t('links.domains.tls') }}</th>
          <th scope="col" class="text-end">{{ t('links.domains.links') }}</th>
          <th scope="col">{{ t('links.domains.flags') }}</th>
          <th scope="col">{{ t('links.table.actions') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="domain in domains" :key="domain.id">
          <td dir="ltr">
            <strong>{{ domain.host }}</strong>
            <div v-if="domain.verificationRecordName" class="text-caption text-medium-emphasis">
              TXT: {{ domain.verificationRecordName }} = {{ domain.verificationToken }}
            </div>
          </td>
          <td>{{ domain.tenantExternalKey || domain.tenantId }}</td>
          <td><VChip size="small" :color="statusColor(domain.verificationStatus)" variant="tonal">{{ domain.verificationStatus }}</VChip></td>
          <td>{{ domain.dnsStatus }}<span v-if="domain.lastDnsCheckedUtc" class="text-caption text-medium-emphasis"> ({{ formatDateTime(domain.lastDnsCheckedUtc) }})</span></td>
          <td>
            <div>{{ domain.healthStatus }}</div>
            <div v-if="domain.certificateThumbprint" dir="ltr" class="text-caption text-medium-emphasis">{{ domain.certificateThumbprint.slice(0, 16) }}…</div>
            <div v-if="domain.certificateExpiresUtc" class="text-caption text-medium-emphasis">{{ formatDate(domain.certificateExpiresUtc) }}</div>
          </td>
          <td class="text-end">{{ domain.enabledLinkCount }} / {{ domain.linkCount }}</td>
          <td>
            <VChip v-if="domain.isDefault" size="small" class="me-1" color="primary" variant="tonal">{{ t('links.domains.default') }}</VChip>
            <VChip v-if="domain.isDefaultForTenant" size="small" class="me-1" variant="tonal">{{ t('links.domains.defaultTenant') }}</VChip>
            <VChip size="small" :color="domain.enabled ? 'success' : 'error'" variant="tonal">{{ domain.enabled ? t('links.common.enabled') : t('links.common.disabledShort') }}</VChip>
          </td>
          <td>
            <VMenu>
              <template #activator="{ props }"><VBtn v-bind="props" icon="ri-more-2-line" size="small" variant="text" :aria-label="t('links.table.actions')" :title="t('links.table.actions')" :data-testid="`domain-actions-${domain.host}`" /></template>
              <VList density="compact">
                <VListItem v-if="linkCaps.can('links.domains.verify')" :title="t('links.domains.verify')" @click="openVerify(domain)" />
                <VListItem v-if="linkCaps.can('links.domains.manage')" :title="domain.enabled ? t('links.common.disable') : t('links.common.enable')" @click="updateDomain(domain, { enabled: !domain.enabled })" />
                <VListItem v-if="linkCaps.can('links.domains.manage')" :title="t('links.domains.makeDefault')" @click="updateDomain(domain, { isDefault: !domain.isDefault })" />
                <VListItem v-if="linkCaps.can('links.domains.manage')" :title="t('links.domains.editTls')" @click="editDomainMetadata(domain)" />
                <VListItem v-if="linkCaps.can('links.domains.manage')" :title="t('links.common.delete')" @click="removeDomain(domain)" />
              </VList>
            </VMenu>
          </td>
        </tr>
        <tr v-if="!domains.length && !loading">
          <td colspan="8" class="text-center text-medium-emphasis py-6">{{ t('links.common.empty') }}</td>
        </tr>
      </tbody>
    </VTable>
  </TaraPageCard>

  <VDialog v-model="createOpen" max-width="520">
    <VCard :title="t('links.domains.add')">
      <VCardText>
        <VTextField v-model="createForm.host" :label="t('links.table.domain')" dir="ltr" :hint="t('links.domains.hostHint')" persistent-hint data-testid="domain-host" />
        <VSelect
          v-model="createForm.tenantId"
          :items="[{ title: t('links.domains.defaultTenantOption'), value: '' }, ...tenants.map(x => ({ title: x.externalKey, value: x.id }))]"
          :label="t('links.table.tenant')"
          class="mt-3"
        />
        <VSelect
          v-model="createForm.verificationMethod"
          :items="[{ title: 'DNS TXT', value: 'DnsTxt' }, { title: t('links.domains.adminApproval'), value: 'AdminApproval' }]"
          :label="t('links.domains.verification')"
          class="mt-3"
        />
      </VCardText>
      <VCardActions>
        <VSpacer />
        <VBtn variant="tonal" @click="createOpen = false">{{ t('links.common.cancel') }}</VBtn>
        <VBtn color="primary" :loading="busy" data-testid="domain-create-submit" @click="createDomain">{{ t('links.common.create') }}</VBtn>
      </VCardActions>
    </VCard>
  </VDialog>

  <VDialog v-model="verifyOpen" max-width="520">
    <VCard :title="t('links.domains.verify')">
      <VCardText>
        <VAlert v-if="verifyTarget?.verificationRecordName" type="info" variant="tonal" class="mb-3">
          <div dir="ltr">{{ verifyTarget.verificationRecordName }} = {{ verifyTarget.verificationToken }}</div>
        </VAlert>
        <VSelect
          v-model="verifyForm.method"
          :items="[{ title: 'DNS TXT', value: 'DnsTxt' }, { title: t('links.domains.adminApproval'), value: 'AdminApproval' }]"
          :label="t('links.domains.verification')"
          data-testid="verify-method"
        />
        <VTextField
          v-if="verifyForm.method === 'AdminApproval'"
          v-model="verifyForm.evidence"
          :label="t('links.domains.evidence')"
          class="mt-3"
          data-testid="domain-evidence"
        />
      </VCardText>
      <VCardActions>
        <VSpacer />
        <VBtn variant="tonal" @click="verifyOpen = false">{{ t('links.common.cancel') }}</VBtn>
        <VBtn color="primary" :loading="busy" data-testid="domain-verify-submit" @click="verifyDomain">{{ t('links.domains.verify') }}</VBtn>
      </VCardActions>
    </VCard>
  </VDialog>
</template>
