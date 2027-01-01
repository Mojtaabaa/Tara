<script setup lang="ts">
import type { TaraActionMenuItem } from '@/design-system/actions'
import { useTaraNotify } from '@/composables/useTaraNotify'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

const { t } = useI18n()
const { formatDate, formatDateTime } = useTaraLocaleFormat()
const router = useRouter()
const linkCaps = useLinkCapabilitiesStore()
const notify = useTaraNotify()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

interface LinkRow {
  id: string
  title: string
  shortUrl: string
  destinationUrl: string
  domain: string
  status: string
  totalClicks: number
  createdUtc: string
  expiresUtc?: string | null
  createdBy: string
  categoryId?: string | null
  tagIds: string[]
  tenantId: string
}
interface DomainDto { id: string; host: string }

type ConfirmAction = 'delete' | 'purge' | 'restore'

const rows = ref<LinkRow[]>([])
const total = ref(0)
const page = ref(1)
const pageSize = ref(20)
const loading = ref(false)
const error = ref<string | null>(null)
const searchInput = ref('')
const q = ref('')
const status = ref('all')
const onlyDeleted = ref(false)
const domainId = ref('')
const domains = ref<DomainDto[]>([])
const selected = ref<string[]>([])
const busy = ref(false)
const pending = ref<{ action: ConfirmAction; row: LinkRow } | null>(null)
const confirmAck = ref(false)
let loadSequence = 0
let loadController: AbortController | null = null

const pageCount = computed(() => Math.max(1, Math.ceil(total.value / pageSize.value)))
const effectiveStatus = computed(() => onlyDeleted.value ? 'deleted' : status.value)
const rangeFrom = computed(() => total.value === 0 ? 0 : (page.value - 1) * pageSize.value + 1)
const rangeTo = computed(() => Math.min(page.value * pageSize.value, total.value))
const hasActiveFilters = computed(() => !!searchInput.value || status.value !== 'all' || onlyDeleted.value || !!domainId.value)
const tableHeaders = computed(() => {
  const headers: Array<Record<string, unknown>> = []
  if (linkCaps.can('links.bulk.manage'))
    headers.push({ title: '', key: 'select', sortable: false, width: 48 })
  headers.push(
    { title: t('links.table.title'), key: 'title' },
    { title: t('links.table.shortUrl'), key: 'shortUrl' },
    { title: t('links.table.destination'), key: 'destination' },
    { title: t('links.table.domain'), key: 'domain' },
    { title: t('links.table.status'), key: 'status' },
    { title: t('links.table.clicks'), key: 'clicks', align: 'end' },
    { title: t('links.table.created'), key: 'created' },
    { title: t('links.table.expires'), key: 'expires' },
    { title: t('links.table.creator'), key: 'creator' },
    { title: t('links.table.actions'), key: 'actions', sortable: false },
  )
  return headers
})

const applySearch = useDebounceFn(() => {
  q.value = searchInput.value.trim()
}, 250)
watch(searchInput, applySearch)

function clearFilters() {
  searchInput.value = ''
  q.value = ''
  status.value = 'all'
  onlyDeleted.value = false
  domainId.value = ''
  page.value = 1
}
const statusOptions = computed(() => [
  { title: t('links.status.all'), value: 'all' },
  { title: t('links.status.active'), value: 'active' },
  { title: t('links.status.disabled'), value: 'disabled' },
  { title: t('links.status.expired'), value: 'expired' },
])
const confirmOpen = computed({
  get: () => !!pending.value,
  set: (value: boolean) => { if (!value) pending.value = null },
})
const confirmCanSubmit = computed(() => {
  if (!pending.value || busy.value)
    return false
  return pending.value.action !== 'purge' || confirmAck.value
})

function showNotice(message: string) {
  notify.success(message)
}

async function load() {
  if (!environmentId.value)
    return
  const sequence = ++loadSequence
  loadController?.abort()
  const controller = new AbortController()
  loadController = controller
  loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (controller.signal.aborted || sequence !== loadSequence)
      return
    if (!linkCaps.enabled) {
      if (sequence === loadSequence) {
        rows.value = []
        total.value = 0
        selected.value = []
      }
      return
    }
    const [list, domainList] = await Promise.all([
      $api<{ items: LinkRow[]; total: number }>(`/environments/${environmentId.value}/links`, {
        query: {
          q: q.value || undefined,
          status: effectiveStatus.value,
          domainId: domainId.value || undefined,
          page: page.value,
          pageSize: pageSize.value,
        },
        signal: controller.signal,
      }),
      $api<DomainDto[]>(`/environments/${environmentId.value}/link-domains`, {
        signal: controller.signal,
      }),
    ])
    if (sequence !== loadSequence || controller.signal.aborted)
      return
    rows.value = list.items ?? []
    total.value = list.total ?? 0
    domains.value = domainList ?? []
    const visibleIds = new Set(rows.value.map(row => row.id))
    selected.value = selected.value.filter(id => visibleIds.has(id))
    if (rows.value.length === 0 && page.value > 1)
      page.value = 1
  }
  catch (e) {
    if (sequence === loadSequence && !controller.signal.aborted)
      error.value = parseApiError(e)
  }
  finally {
    if (sequence === loadSequence) {
      loading.value = false
      if (loadController === controller)
        loadController = null
    }
  }
}

async function copy(value: string) {
  try {
    await navigator.clipboard.writeText(value)
    showNotice(t('links.common.copied'))
  }
  catch {
    error.value = t('links.common.copyFailed')
  }
}

async function toggle(row: LinkRow) {
  if (!environmentId.value || busy.value)
    return
  busy.value = true
  error.value = null
  try {
    const action = row.status === 'Disabled' ? 'enable' : 'disable'
    await $api(`/environments/${environmentId.value}/links/${row.id}/${action}`, { method: 'POST' })
    showNotice(action === 'enable' ? t('links.notice.enabled') : t('links.notice.disabled'))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function duplicate(row: LinkRow) {
  if (!environmentId.value || busy.value)
    return
  busy.value = true
  error.value = null
  try {
    const created = await $api<{ id: string }>(`/environments/${environmentId.value}/links/${row.id}/duplicate`, {
      method: 'POST',
      body: { title: row.title },
    })
    showNotice(t('links.notice.duplicated'))
    await load()
    if (created?.id)
      await router.push(`/links/${created.id}`)
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

function askConfirm(action: ConfirmAction, row: LinkRow) {
  pending.value = { action, row }
  confirmAck.value = false
  error.value = null
}

async function runConfirm() {
  if (!pending.value || !environmentId.value || busy.value)
    return
  const { action, row } = pending.value
  if (action === 'purge' && !confirmAck.value)
    return
  busy.value = true
  error.value = null
  try {
    if (action === 'delete') {
      await $api(`/environments/${environmentId.value}/links/${row.id}`, { method: 'DELETE' })
      showNotice(t('links.notice.deleted'))
    }
    else if (action === 'restore') {
      await $api(`/environments/${environmentId.value}/links/${row.id}/restore`, { method: 'POST' })
      showNotice(t('links.notice.restored'))
    }
    else {
      await $api(`/environments/${environmentId.value}/links/${row.id}/purge`, { method: 'POST' })
      showNotice(t('links.notice.purged'))
    }
    pending.value = null
    await load()
  }
  catch (e) {
    error.value = parseApiError(e)
    pending.value = null
  }
  finally { busy.value = false }
}

async function bulk(action: 'enable' | 'disable') {
  if (!environmentId.value || !selected.value.length || busy.value)
    return
  busy.value = true
  error.value = null
  try {
    const result = await $api<{ succeeded: string[]; failed: Array<{ id: string; message: string }> }>(
      `/environments/${environmentId.value}/links/bulk/${action}`,
      { method: 'POST', body: { linkIds: selected.value } },
    )
    selected.value = []
    const failed = result.failed?.length ?? 0
    showNotice(failed
      ? t('links.notice.bulkPartial', { ok: result.succeeded?.length ?? 0, failed })
      : t('links.notice.bulkDone', { ok: result.succeeded?.length ?? 0 }))
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

const confirmTitle = computed(() => {
  if (pending.value?.action === 'purge')
    return t('links.confirm.purgeTitle')
  if (pending.value?.action === 'restore')
    return t('links.confirm.restoreTitle')
  return t('links.confirm.deleteTitle')
})

const confirmAction = computed(() => {
  if (pending.value?.action === 'purge')
    return 'purge' as const
  if (pending.value?.action === 'restore')
    return 'restore' as const
  return 'delete' as const
})

const confirmLabel = computed(() => {
  if (pending.value?.action === 'purge')
    return t('links.common.purge')
  if (pending.value?.action === 'restore')
    return t('links.common.restore')
  return t('links.common.delete')
})

function rowActions(row: LinkRow): TaraActionMenuItem[] {
  const items: TaraActionMenuItem[] = []
  if (linkCaps.can('links.view'))
    items.push({ title: t('links.common.details'), icon: 'ri-eye-line', to: `/links/${row.id}` })
  if (linkCaps.can('links.update') && row.status !== 'Deleted') {
    items.push({ title: t('links.common.edit'), icon: 'ri-pencil-line', to: { path: '/links/edit', query: { id: row.id } } })
    items.push({
      title: row.status === 'Disabled' ? t('links.common.enable') : t('links.common.disable'),
      icon: 'ri-toggle-line',
      onClick: () => toggle(row),
    })
  }
  if (linkCaps.can('links.create') && row.status !== 'Deleted') {
    items.push({
      title: t('links.common.duplicate'),
      icon: 'ri-file-copy-2-line',
      onClick: () => duplicate(row),
    })
  }
  if (row.status === 'Deleted' && linkCaps.can('links.restore')) {
    items.push({
      title: t('links.common.restore'),
      icon: 'ri-restart-line',
      onClick: () => askConfirm('restore', row),
    })
  }
  if (row.status === 'Deleted' && linkCaps.can('links.purge')) {
    items.push({
      title: t('links.common.purge'),
      icon: 'ri-delete-bin-7-line',
      danger: true,
      divider: true,
      onClick: () => askConfirm('purge', row),
    })
  }
  if (row.status !== 'Deleted' && linkCaps.can('links.delete')) {
    items.push({
      title: t('links.common.delete'),
      icon: 'ri-delete-bin-6-line',
      danger: true,
      onClick: () => askConfirm('delete', row),
    })
  }
  return items
}

watch([q, status, onlyDeleted, domainId], () => { page.value = 1; load() })
watch(page, load)
watch(environmentId, load)
onBeforeUnmount(() => {
  loadController?.abort()
  loadController = null
})
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.menu.list')" :subtitle="t('links.list.subtitle')" :loading="loading">
    <template #actions>
      <TaraActionButton action="refresh" :loading="loading" @click="load">{{ t('links.common.refresh') }}</TaraActionButton>
      <TaraActionButton v-if="linkCaps.can('links.bulk.manage')" variant="tonal" no-icon :disabled="!selected.length || busy" @click="bulk('enable')">{{ t('links.list.bulkEnable') }}</TaraActionButton>
      <TaraActionButton v-if="linkCaps.can('links.bulk.manage')" variant="tonal" no-icon :disabled="!selected.length || busy" @click="bulk('disable')">{{ t('links.list.bulkDisable') }}</TaraActionButton>
      <TaraActionButton v-if="linkCaps.can('links.create')" action="create" @click="router.push('/links/create')">
        {{ t('links.menu.create') }}
      </TaraActionButton>
    </template>
    <TaraErrorState v-if="error" :message="error" compact class="mb-3" @retry="load" />
    <VRow class="mb-2 align-center">
      <VCol cols="12" md="4">
        <TaraSearchBox
          v-model="searchInput"
          :label="t('links.common.search')"
          :placeholder="t('links.list.searchPlaceholder')"
          :debounce-ms="0"
          data-testid="link-search"
        />
      </VCol>
      <VCol cols="6" md="3">
        <VSelect v-model="status" :items="statusOptions" :label="t('links.table.status')" density="compact" hide-details :disabled="onlyDeleted" />
      </VCol>
      <VCol cols="6" md="2">
        <VSelect
          v-model="domainId"
          :items="[{ title: t('links.status.all'), value: '' }, ...domains.map(d => ({ title: d.host, value: d.id }))]"
          :label="t('links.table.domain')"
          density="compact"
          hide-details
        />
      </VCol>
      <VCol cols="12" md="3">
        <VSwitch v-model="onlyDeleted" :label="t('links.list.onlyDeleted')" density="compact" hide-details color="error" />
      </VCol>
    </VRow>
    <div class="d-flex flex-wrap align-center justify-space-between gap-2 mb-2">
      <span class="text-caption text-medium-emphasis" aria-live="polite">
        {{ t('links.list.resultCount', { from: rangeFrom, to: rangeTo, total }) }}
        <template v-if="selected.length">
          · {{ t('links.list.selectedCount', { count: selected.length }) }}
        </template>
      </span>
      <TaraActionButton
        v-if="hasActiveFilters"
        action="reset"
        size="small"
        variant="text"
        no-icon
        @click="clearFilters"
      >
        {{ t('links.list.clearFilters') }}
      </TaraActionButton>
    </div>

    <TaraDataTable
      :headers="tableHeaders"
      :items="rows"
      :loading="loading"
      :mobile="false"
      item-value="id"
      density="compact"
      class="text-no-wrap"
      :items-per-page="-1"
      hide-default-footer
      :empty-title="t('links.common.empty')"
      empty-icon="ri-links-line"
    >
      <template #item.select="{ item }">
        <VCheckbox
          v-model="selected"
          :value="dataTableItem(item).id"
          density="compact"
          hide-details
          :disabled="dataTableItem(item).status === 'Deleted'"
          :aria-label="`${t('links.common.select')} ${dataTableItem(item).title}`"
        />
      </template>
      <template #item.title="{ item }">
        <RouterLink :to="`/links/${dataTableItem(item).id}`">{{ dataTableItem(item).title }}</RouterLink>
      </template>
      <template #item.shortUrl="{ item }">
        <div
          dir="ltr"
          class="d-inline-flex align-center gap-1"
        >
          <span class="link-url">{{ dataTableItem(item).shortUrl }}</span>
          <TaraIconButton
            icon="ri-file-copy-line"
            :aria-label="t('links.common.copy')"
            size="x-small"
            @click="copy(dataTableItem(item).shortUrl)"
          />
        </div>
      </template>
      <template #item.destination="{ item }">
        <div
          dir="ltr"
          class="link-destination-cell"
          :title="dataTableItem(item).destinationUrl"
        >
          {{ dataTableItem(item).destinationUrl }}
        </div>
      </template>
      <template #item.domain="{ item }">
        <span dir="ltr">{{ dataTableItem(item).domain }}</span>
      </template>
      <template #item.status="{ item }">
        <TaraStatusBadge
          :status="dataTableItem(item).status"
          :label="t(`links.status.${dataTableItem(item).status.toLowerCase()}`)"
          data-testid="link-status"
        />
      </template>
      <template #item.clicks="{ item }">
        <div class="text-end">{{ dataTableItem(item).totalClicks.toLocaleString() }}</div>
      </template>
      <template #item.created="{ item }">
        {{ formatDateTime(dataTableItem(item).createdUtc) }}
      </template>
      <template #item.expires="{ item }">
        {{ dataTableItem(item).expiresUtc ? formatDate(dataTableItem(item).expiresUtc) : t('links.common.never') }}
      </template>
      <template #item.creator="{ item }">
        {{ dataTableItem(item).createdBy }}
      </template>
      <template #item.actions="{ item }">
        <TaraActionMenu
          :items="rowActions(dataTableItem(item))"
          :aria-label="t('links.table.actions')"
          :disabled="busy"
          data-testid="link-actions"
        />
      </template>
    </TaraDataTable>
    <div class="d-flex justify-center mt-4">
      <TaraPagination v-model="page" :length="pageCount" />
    </div>
  </TaraPageCard>

  <TaraDialog
    v-model="confirmOpen"
    :title="confirmTitle"
    :type="pending?.action === 'restore' ? 'info' : 'danger'"
    :max-width="520"
    :persistent="busy"
  >
    <p class="mb-3">{{ pending?.row.title }}</p>
    <VAlert v-if="pending?.action === 'purge'" type="error" variant="tonal" class="mb-3">
      {{ t('links.confirm.purgeBody') }}
    </VAlert>
    <VAlert v-else-if="pending?.action === 'delete'" type="warning" variant="tonal" class="mb-3">
      {{ t('links.confirm.deleteBody') }}
    </VAlert>
    <VAlert v-else type="info" variant="tonal" class="mb-3">
      {{ t('links.confirm.restoreBody') }}
    </VAlert>
    <VCheckbox
      v-if="pending?.action === 'purge'"
      v-model="confirmAck"
      :label="t('links.confirm.purgeAck')"
    />
    <template #actions>
      <TaraActionButton action="cancel" :disabled="busy" @click="confirmOpen = false">{{ t('links.common.cancel') }}</TaraActionButton>
      <TaraActionButton
        :action="confirmAction"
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
.link-destination-cell {
  max-width: 280px;
  overflow: hidden;
  text-overflow: ellipsis;
}
.link-url {
  unicode-bidi: isolate;
}
</style>
