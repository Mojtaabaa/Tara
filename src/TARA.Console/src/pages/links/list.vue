<script setup lang="ts">
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

const { t } = useI18n()
const router = useRouter()
const linkCaps = useLinkCapabilitiesStore()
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
const notice = ref<string | null>(null)
const q = ref('')
const status = ref('all')
const onlyDeleted = ref(false)
const domainId = ref('')
const domains = ref<DomainDto[]>([])
const selected = ref<string[]>([])
const busy = ref(false)
const copyMessage = ref<string | null>(null)
const pending = ref<{ action: ConfirmAction; row: LinkRow } | null>(null)
const confirmAck = ref(false)

const pageCount = computed(() => Math.max(1, Math.ceil(total.value / pageSize.value)))
const effectiveStatus = computed(() => onlyDeleted.value ? 'deleted' : status.value)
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
  notice.value = message
  setTimeout(() => {
    if (notice.value === message)
      notice.value = null
  }, 3500)
}

async function load() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled) {
      rows.value = []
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
      }),
      $api<DomainDto[]>(`/environments/${environmentId.value}/link-domains`),
    ])
    rows.value = list.items ?? []
    total.value = list.total ?? 0
    domains.value = domainList ?? []
    if (rows.value.length === 0 && page.value > 1)
      page.value = 1
  }
  catch (e) {
    error.value = parseApiError(e)
  }
  finally {
    loading.value = false
  }
}

async function copy(value: string) {
  try {
    await navigator.clipboard.writeText(value)
    copyMessage.value = t('links.common.copied')
    setTimeout(() => { copyMessage.value = null }, 2000)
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

function statusColor(value: string) {
  return value === 'Active' ? 'success' : value === 'Disabled' ? 'error' : value === 'Expired' ? 'warning' : 'default'
}

watch([q, status, onlyDeleted, domainId], () => { page.value = 1; load() })
watch(page, load)
watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.menu.list')" :subtitle="t('links.list.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" :loading="loading" @click="load">{{ t('links.common.refresh') }}</VBtn>
      <VBtn v-if="linkCaps.can('links.bulk.manage')" variant="tonal" :disabled="!selected.length || busy" @click="bulk('enable')">{{ t('links.list.bulkEnable') }}</VBtn>
      <VBtn v-if="linkCaps.can('links.bulk.manage')" variant="tonal" :disabled="!selected.length || busy" @click="bulk('disable')">{{ t('links.list.bulkDisable') }}</VBtn>
      <VBtn v-if="linkCaps.can('links.create')" color="primary" prepend-icon="ri-add-line" @click="router.push('/links/create')">
        {{ t('links.menu.create') }}
      </VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" closable @click:close="error = null">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3" density="compact">{{ notice }}</VAlert>
    <VAlert v-if="copyMessage" type="success" variant="tonal" class="mb-3" density="compact">{{ copyMessage }}</VAlert>
    <VRow class="mb-2 align-center">
      <VCol cols="12" md="4">
        <VTextField v-model="q" :label="t('links.common.search')" prepend-inner-icon="ri-search-line" density="compact" hide-details clearable data-testid="link-search" />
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

    <VTable density="compact" class="text-no-wrap">
      <thead>
        <tr>
          <th v-if="linkCaps.can('links.bulk.manage')" />
          <th>{{ t('links.table.title') }}</th>
          <th>{{ t('links.table.shortUrl') }}</th>
          <th>{{ t('links.table.destination') }}</th>
          <th>{{ t('links.table.domain') }}</th>
          <th>{{ t('links.table.status') }}</th>
          <th class="text-end">{{ t('links.table.clicks') }}</th>
          <th>{{ t('links.table.created') }}</th>
          <th>{{ t('links.table.expires') }}</th>
          <th>{{ t('links.table.creator') }}</th>
          <th>{{ t('links.table.actions') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="row in rows" :key="row.id">
          <td v-if="linkCaps.can('links.bulk.manage')"><VCheckbox v-model="selected" :value="row.id" density="compact" hide-details :disabled="row.status === 'Deleted'" /></td>
          <td><RouterLink :to="`/links/${row.id}`">{{ row.title }}</RouterLink></td>
          <td dir="ltr">
            <span class="link-url">{{ row.shortUrl }}</span>
            <VBtn icon="ri-file-copy-line" size="x-small" variant="text" :aria-label="t('links.common.copy')" :title="t('links.common.copy')" @click="copy(row.shortUrl)" />
          </td>
          <td dir="ltr" class="link-destination-cell">{{ row.destinationUrl }}</td>
          <td dir="ltr">{{ row.domain }}</td>
          <td><VChip size="small" :color="statusColor(row.status)" variant="tonal" data-testid="link-status">{{ t(`links.status.${row.status.toLowerCase()}`) }}</VChip></td>
          <td class="text-end">{{ row.totalClicks }}</td>
          <td>{{ new Date(row.createdUtc).toLocaleString() }}</td>
          <td>{{ row.expiresUtc ? new Date(row.expiresUtc).toLocaleDateString() : t('links.common.never') }}</td>
          <td>{{ row.createdBy }}</td>
          <td>
            <VMenu>
              <template #activator="{ props }">
                <VBtn v-bind="props" icon="ri-more-2-line" size="small" variant="text" :disabled="busy" :aria-label="t('links.table.actions')" data-testid="link-actions" />
              </template>
              <VList density="compact">
                <VListItem v-if="linkCaps.can('links.view')" :to="`/links/${row.id}`" :title="t('links.common.details')" />
                <VListItem v-if="linkCaps.can('links.update') && row.status !== 'Deleted'" :to="{ path: '/links/edit', query: { id: row.id } }" :title="t('links.common.edit')" />
                <VListItem v-if="linkCaps.can('links.update') && row.status !== 'Deleted'" :title="row.status === 'Disabled' ? t('links.common.enable') : t('links.common.disable')" @click="toggle(row)" />
                <VListItem v-if="linkCaps.can('links.create') && row.status !== 'Deleted'" :title="t('links.common.duplicate')" @click="duplicate(row)" />
                <VListItem v-if="row.status === 'Deleted' && linkCaps.can('links.restore')" :title="t('links.common.restore')" @click="askConfirm('restore', row)" />
                <VListItem v-if="row.status === 'Deleted' && linkCaps.can('links.purge')" :title="t('links.common.purge')" base-color="error" @click="askConfirm('purge', row)" />
                <VListItem v-if="row.status !== 'Deleted' && linkCaps.can('links.delete')" :title="t('links.common.delete')" @click="askConfirm('delete', row)" />
              </VList>
            </VMenu>
          </td>
        </tr>
        <tr v-if="!rows.length && !loading">
          <td :colspan="linkCaps.can('links.bulk.manage') ? 11 : 10" class="text-center text-medium-emphasis py-6">{{ t('links.common.empty') }}</td>
        </tr>
      </tbody>
    </VTable>
    <div class="d-flex justify-center mt-4">
      <TaraPagination v-model="page" :length="pageCount" />
    </div>
  </TaraPageCard>

  <VDialog v-model="confirmOpen" max-width="520">
    <VCard :title="pending?.action === 'purge' ? t('links.confirm.purgeTitle') : pending?.action === 'restore' ? t('links.confirm.restoreTitle') : t('links.confirm.deleteTitle')">
      <VCardText>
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
      </VCardText>
      <VCardActions>
        <VSpacer />
        <VBtn variant="tonal" :disabled="busy" @click="confirmOpen = false">{{ t('links.common.cancel') }}</VBtn>
        <VBtn
          :color="pending?.action === 'purge' ? 'error' : 'primary'"
          :loading="busy"
          :disabled="!confirmCanSubmit"
          data-testid="confirm-action"
          @click="runConfirm"
        >
          {{ pending?.action === 'purge' ? t('links.common.purge') : pending?.action === 'restore' ? t('links.common.restore') : t('links.common.delete') }}
        </VBtn>
      </VCardActions>
    </VCard>
  </VDialog>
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
