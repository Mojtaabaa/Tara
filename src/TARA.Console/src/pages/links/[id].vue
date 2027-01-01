<script setup lang="ts">
import { useTaraNotify } from '@/composables/useTaraNotify'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

const { t } = useI18n()
const { formatDate, formatDateTime } = useTaraLocaleFormat()
const route = useRoute()
const router = useRouter()
const linkCaps = useLinkCapabilitiesStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()
const linkId = computed(() => String((route.params as { id?: string }).id ?? ''))

interface LinkDto {
  id: string
  title: string
  description?: string | null
  status: string
  isEnabled: boolean
  shortUrl: string
  slug: string
  domain: string
  destinationUrl: string
  redirectType: number
  validFromUtc?: string | null
  validUntilUtc?: string | null
  categoryName?: string | null
  tags: Array<{ id: string; name: string }>
  queryPolicy: { mode: string; allowedParams?: string[] | null; fixedParams?: Record<string, string> | null; utm?: Record<string, any> | null }
  totalClicks: number
  createdUtc: string
  createdBy: string
  updatedUtc: string
  updatedBy?: string | null
  deletedUtc?: string | null
  etag?: string | null
}
interface LinkAnalyticsDto {
  totalClicks: number
  uniqueVisitorsApprox: number
  redirectSuccess: number
  redirectFailure: number
  expiredRequests: number
  disabledRequests: number
  averageResolutionMs: number
  p95ResolutionMs: number
  p99ResolutionMs: number
  byDay: Array<{ bucketStartUtc: string; clicks: number; errors: number }>
}

type ConfirmAction = 'delete' | 'purge' | 'restore'

const link = ref<LinkDto | null>(null)
const analytics = ref<LinkAnalyticsDto | null>(null)
const loading = ref(false)
const error = ref<string | null>(null)
const notice = ref<string | null>(null)
const busy = ref(false)
const confirmAction = ref<ConfirmAction | null>(null)
const confirmAck = ref(false)
const confirmOpen = computed({
  get: () => !!confirmAction.value,
  set: (value: boolean) => { if (!value) confirmAction.value = null },
})
const confirmCanSubmit = computed(() =>
  !!confirmAction.value && !busy.value && (confirmAction.value !== 'purge' || confirmAck.value),
)
const confirmTitle = computed(() =>
  confirmAction.value === 'purge'
    ? t('links.confirm.purgeTitle')
    : confirmAction.value === 'restore'
      ? t('links.confirm.restoreTitle')
      : t('links.confirm.deleteTitle'),
)
const confirmDialogAction = computed(() => {
  if (confirmAction.value === 'purge')
    return 'purge' as const
  if (confirmAction.value === 'restore')
    return 'restore' as const
  return 'delete' as const
})
const confirmLabel = computed(() =>
  confirmAction.value === 'purge'
    ? t('links.common.purge')
    : confirmAction.value === 'restore'
      ? t('links.common.restore')
      : t('links.common.delete'),
)

function showNotice(message: string) {
  useTaraNotify().success(message)
}

async function load() {
  if (!environmentId.value || !linkId.value)
    return
  loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    link.value = await $api<LinkDto>(`/environments/${environmentId.value}/links/${linkId.value}`)
    if (linkCaps.can('links.analytics.view'))
      analytics.value = await $api<LinkAnalyticsDto>(`/environments/${environmentId.value}/links/${linkId.value}/analytics`)
    else
      analytics.value = null
  }
  catch (e) {
    error.value = parseApiError(e)
  }
  finally {
    loading.value = false
  }
}

async function copyShortUrl() {
  if (!link.value)
    return
  try {
    await navigator.clipboard.writeText(link.value.shortUrl)
    showNotice(t('links.common.copied'))
  }
  catch {
    error.value = t('links.common.copyFailed')
  }
}

async function toggle() {
  if (!link.value || !environmentId.value || busy.value)
    return
  busy.value = true
  error.value = null
  try {
    const action = link.value.status === 'Disabled' ? 'enable' : 'disable'
    await $api(`/environments/${environmentId.value}/links/${link.value.id}/${action}`, { method: 'POST' })
    showNotice(action === 'enable' ? t('links.notice.enabled') : t('links.notice.disabled'))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function duplicate() {
  if (!link.value || !environmentId.value || busy.value)
    return
  busy.value = true
  error.value = null
  try {
    const created = await $api<{ id: string }>(`/environments/${environmentId.value}/links/${link.value.id}/duplicate`, {
      method: 'POST',
      body: { title: link.value.title },
    })
    showNotice(t('links.notice.duplicated'))
    if (created?.id)
      await router.push(`/links/${created.id}`)
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

function askConfirm(action: ConfirmAction) {
  confirmAction.value = action
  confirmAck.value = false
  error.value = null
}

async function runConfirm() {
  if (!confirmAction.value || !link.value || !environmentId.value || busy.value)
    return
  if (confirmAction.value === 'purge' && !confirmAck.value)
    return
  busy.value = true
  error.value = null
  try {
    const action = confirmAction.value
    if (action === 'delete') {
      await $api(`/environments/${environmentId.value}/links/${link.value.id}`, { method: 'DELETE' })
      confirmAction.value = null
      showNotice(t('links.notice.deleted'))
      await load()
      return
    }
    if (action === 'restore') {
      await $api(`/environments/${environmentId.value}/links/${link.value.id}/restore`, { method: 'POST' })
      confirmAction.value = null
      showNotice(t('links.notice.restored'))
      await load()
      return
    }
    await $api(`/environments/${environmentId.value}/links/${link.value.id}/purge`, { method: 'POST' })
    confirmAction.value = null
    await router.push('/links/list')
  }
  catch (e) {
    error.value = parseApiError(e)
    confirmAction.value = null
  }
  finally { busy.value = false }
}

watch(linkId, load)
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="link?.title ?? t('links.common.details')" :subtitle="t('links.details.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-arrow-go-back-line" @click="router.push('/links/list')">{{ t('links.common.back') }}</VBtn>
      <VBtn v-if="link && linkCaps.can('links.create') && link.status !== 'Deleted'" variant="tonal" :disabled="busy" data-testid="link-duplicate" @click="duplicate">{{ t('links.common.duplicate') }}</VBtn>
      <VBtn v-if="link && linkCaps.can('links.update') && link.status !== 'Deleted'" variant="tonal" prepend-icon="ri-edit-line" :disabled="busy" data-testid="link-edit" @click="router.push({ path: '/links/edit', query: { id: link.id } })">{{ t('links.common.edit') }}</VBtn>
      <VBtn v-if="link && linkCaps.can('links.enable') && link.status !== 'Deleted'" variant="tonal" :disabled="busy" :loading="busy" data-testid="link-toggle" @click="toggle">
        {{ link.status === 'Disabled' ? t('links.common.enable') : t('links.common.disable') }}
      </VBtn>
      <VBtn v-if="link && link.status === 'Deleted' && linkCaps.can('links.restore')" variant="tonal" color="primary" :disabled="busy" data-testid="link-restore" @click="askConfirm('restore')">{{ t('links.common.restore') }}</VBtn>
      <VBtn v-if="link && link.status === 'Deleted' && linkCaps.can('links.purge')" color="error" variant="tonal" :disabled="busy" data-testid="link-purge" @click="askConfirm('purge')">{{ t('links.common.purge') }}</VBtn>
      <VBtn v-if="link && link.status !== 'Deleted' && linkCaps.can('links.delete')" color="error" variant="tonal" :disabled="busy" data-testid="link-delete" @click="askConfirm('delete')">{{ t('links.common.delete') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" closable @click:close="error = null">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3" density="compact">{{ notice }}</VAlert>
    <template v-if="link">
      <VRow>
        <VCol cols="12" md="6">
          <VList density="compact">
            <VListItem :title="t('links.table.shortUrl')">
              <template #append>
                <span dir="ltr" class="link-url">{{ link.shortUrl }}</span>
                <TaraIconButton
                  icon="ri-file-copy-line"
                  :aria-label="t('links.common.copy')"
                  size="x-small"
                  @click="copyShortUrl"
                />
              </template>
            </VListItem>
            <VListItem :title="t('links.table.destination')"><template #append><span dir="ltr" class="text-wrap">{{ link.destinationUrl }}</span></template></VListItem>
            <VListItem :title="t('links.table.status')">
              <template #append>
                <TaraStatusBadge
                  :status="link.status"
                  :label="t(`links.status.${link.status.toLowerCase()}`)"
                  data-testid="link-status"
                />
              </template>
            </VListItem>
            <VListItem :title="t('links.table.domain')"><template #append><span dir="ltr">{{ link.domain }}</span></template></VListItem>
            <VListItem :title="t('links.form.slug')"><template #append><span dir="ltr">{{ link.slug }}</span></template></VListItem>
            <VListItem :title="t('links.form.redirectType')"><template #append>{{ link.redirectType }}</template></VListItem>
          </VList>
        </VCol>
        <VCol cols="12" md="6">
          <VList density="compact">
            <VListItem :title="t('links.form.description')"><template #append>{{ link.description || '—' }}</template></VListItem>
            <VListItem :title="t('links.form.category')"><template #append>{{ link.categoryName || '—' }}</template></VListItem>
            <VListItem :title="t('links.form.tags')"><template #append>{{ link.tags.map(x => x.name).join(', ') || '—' }}</template></VListItem>
            <VListItem :title="t('links.form.validFrom')"><template #append>{{ link.validFromUtc ? formatDateTime(link.validFromUtc) : '—' }}</template></VListItem>
            <VListItem :title="t('links.form.validUntil')"><template #append>{{ link.validUntilUtc ? formatDateTime(link.validUntilUtc) : t('links.common.never') }}</template></VListItem>
            <VListItem :title="t('links.table.creator')"><template #append>{{ link.createdBy }} — {{ formatDateTime(link.createdUtc) }}</template></VListItem>
            <VListItem :title="t('links.details.queryPolicy')"><template #append>{{ link.queryPolicy?.mode }}</template></VListItem>
          </VList>
        </VCol>
      </VRow>
      <VDivider class="my-3" />
      <h3 class="text-subtitle-1 mb-2">{{ t('links.details.analytics') }}</h3>
      <template v-if="analytics">
        <VRow class="mb-2">
          <VCol cols="6" md="2"><VChip variant="tonal">{{ t('links.analytics.totalClicks') }}: {{ analytics.totalClicks }}</VChip></VCol>
          <VCol cols="6" md="2"><VChip variant="tonal">{{ t('links.analytics.uniqueApprox') }}: {{ analytics.uniqueVisitorsApprox }}</VChip></VCol>
          <VCol cols="6" md="2"><VChip color="success" variant="tonal">{{ t('links.analytics.success') }}: {{ analytics.redirectSuccess }}</VChip></VCol>
          <VCol cols="6" md="2"><VChip color="error" variant="tonal">{{ t('links.analytics.failure') }}: {{ analytics.redirectFailure }}</VChip></VCol>
          <VCol cols="6" md="2"><VChip color="warning" variant="tonal">{{ t('links.analytics.expired') }}: {{ analytics.expiredRequests }}</VChip></VCol>
          <VCol cols="6" md="2"><VChip variant="tonal">{{ t('links.analytics.avgMs') }}: {{ analytics.averageResolutionMs }}</VChip></VCol>
        </VRow>
        <VTable density="compact">
          <thead><tr><th scope="col">{{ t('links.table.date') }}</th><th scope="col" class="text-end">{{ t('links.table.clicks') }}</th><th scope="col" class="text-end">{{ t('links.table.errors') }}</th></tr></thead>
          <tbody>
            <tr v-for="row in analytics.byDay" :key="row.bucketStartUtc">
              <td>{{ formatDate(row.bucketStartUtc) }}</td>
              <td class="text-end">{{ row.clicks }}</td>
              <td class="text-end">{{ row.errors }}</td>
            </tr>
            <tr v-if="!analytics.byDay.length"><td colspan="3" class="text-center text-medium-emphasis">{{ t('links.common.empty') }}</td></tr>
          </tbody>
        </VTable>
      </template>
    </template>
  </TaraPageCard>

  <TaraDialog
    v-model="confirmOpen"
    :title="confirmTitle"
    :type="confirmAction === 'restore' ? 'info' : 'danger'"
    :max-width="520"
    :persistent="busy"
  >
    <VAlert v-if="confirmAction === 'purge'" type="error" variant="tonal" class="mb-3">{{ t('links.confirm.purgeBody') }}</VAlert>
    <VAlert v-else-if="confirmAction === 'delete'" type="warning" variant="tonal" class="mb-3">{{ t('links.confirm.deleteBody') }}</VAlert>
    <VAlert v-else type="info" variant="tonal" class="mb-3">{{ t('links.confirm.restoreBody') }}</VAlert>
    <VCheckbox
      v-if="confirmAction === 'purge'"
      v-model="confirmAck"
      :label="t('links.confirm.purgeAck')"
    />
    <template #actions>
      <TaraActionButton action="cancel" :disabled="busy" @click="confirmOpen = false">{{ t('links.common.cancel') }}</TaraActionButton>
      <TaraActionButton
        :action="confirmDialogAction"
        :loading="busy"
        :disabled="!confirmCanSubmit"
        data-testid="confirm-action"
        @click="runConfirm"
      >
        {{ confirmLabel }}
      </TaraActionButton>
    </template>
  </TaraDialog>
</template>

<style scoped>
.link-url {
  unicode-bidi: isolate;
}
</style>
