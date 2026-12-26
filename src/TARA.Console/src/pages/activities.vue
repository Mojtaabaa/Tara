<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import { downloadCsv } from '@/utils/downloadCsv'
import { parseApiError } from '@/utils/parseApiError'
import { TARA_LIMITS } from '@/composables/useTaraFieldRules'
import { dataTableItem } from '@/utils/dataTableItem'
import { watchDebounced } from '@vueuse/core'

const { t } = useI18n()
const { formatDateTime } = useTaraLocaleFormat()
const auth = useAuthStore()
const { mobile: tableMobile } = useTaraResponsiveTable()
const q = ref('')
const activityFilter = ref('all')

const adminFilters = computed(() => [
  { key: 'all', label: t('activities.filterAll'), query: '' },
  { key: 'publish', label: t('activities.filterPublish'), query: '/publish' },
  { key: 'clusters', label: t('activities.filterClusters'), query: '/clusters' },
  { key: 'routes', label: t('activities.filterRoutes'), query: '/routes' },
  { key: 'maintenance', label: t('activities.filterMaintenance'), query: '/maintenance' },
  { key: 'gateway', label: t('activities.filterGateway'), query: '/gateway' },
])

function applyFilter(key: string) {
  activityFilter.value = key
  const entry = adminFilters.value.find(f => f.key === key)
  q.value = entry?.query ?? ''
  page.value = 1
  load()
}
const page = ref(1)
const items = ref<Array<{
  id: number
  actor: string
  action: string
  beforeJson: string | null
  afterJson: string | null
  detail: string | null
  outcome: string
  atUtc: string
}>>([])
const total = ref(0)
const loading = ref(false)
const loadError = ref<string | null>(null)
const expanded = ref<number | null>(null)

const headers = computed(() => [
  { title: t('activities.time'), key: 'atUtc' },
  { title: t('activities.actor'), key: 'actor' },
  { title: t('activities.action'), key: 'action' },
  { title: t('activities.outcome'), key: 'outcome' },
  { title: '', key: 'details', sortable: false },
])

async function load() {
  loading.value = true
  loadError.value = null
  try {
    const res = await $api<{ items: typeof items.value; total: number }>('/console/logs/activities', {
      query: { q: q.value || undefined, page: page.value, pageSize: 25 },
    })
    items.value = res.items ?? []
    total.value = res.total ?? 0
  }
  catch (e) {
    loadError.value = parseApiError(e)
    items.value = []
    total.value = 0
  }
  finally {
    loading.value = false
  }
}

function exportCsv() {
  downloadCsv(
    'tara-activities.csv',
    [
      t('activities.time'),
      t('activities.actor'),
      t('activities.action'),
      t('activities.outcome'),
    ],
    items.value.map(row => [row.atUtc, row.actor, row.action, row.outcome]),
  )
}

watch(page, load)
watchDebounced(q, () => {
  page.value = 1
  load()
}, { debounce: 450 })
onMounted(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraConsoleHelp
    guide-anchor="#scenario-viewer-daily"
    text-key="consoleHelp.activities"
  />
  <TaraPageCard :title="t('activities.title')" :subtitle="t('activities.subtitle')">
    <template #actions>
      <VBtn
        :loading="loading"
        variant="tonal"
        prepend-icon="ri-refresh-line"
        @click="load"
      >
        {{ t('activities.refresh') }}
      </VBtn>
      <VBtn
        variant="tonal"
        :disabled="!items.length"
        prepend-icon="ri-download-2-line"
        @click="exportCsv"
      >
        {{ t('export.csv') }}
      </VBtn>
    </template>
      <VAlert
        v-if="loadError"
        type="error"
        variant="tonal"
        class="mb-4"
        closable
        @click:close="loadError = null"
      >
        {{ loadError }}
      </VAlert>
      <div
        v-if="auth.isAdmin"
        class="d-flex flex-wrap gap-2 mb-3"
      >
        <VChip
          v-for="f in adminFilters"
          :key="f.key"
          :color="activityFilter === f.key ? 'primary' : undefined"
          variant="tonal"
          @click="applyFilter(f.key)"
        >
          {{ f.label }}
        </VChip>
      </div>
      <p
        v-if="auth.isAdmin"
        class="text-body-2 text-medium-emphasis mb-3"
      >
        {{ t('activities.adminHint') }}
      </p>
      <div class="d-flex flex-wrap gap-3 mb-4">
        <VTextField
          v-model="q"
          density="compact"
          hide-details
          :maxlength="TARA_LIMITS.searchQuery"
          style="max-width: 320px;"
          @keyup.enter="load"
        >
          <template #label>
            <TaraFieldLabel
              :label="t('activities.search')"
              hint-key="activities.fieldHints.search"
            />
          </template>
        </VTextField>
      </div>
      <VDataTable
        :headers="headers"
        :items="items"
        :loading="loading"
        :mobile="tableMobile"
        item-value="id"
      >
        <template #item.atUtc="{ item }">
          {{ formatDateTime(item.atUtc) }}
        </template>
        <template #item.details="{ item: row }">
          <VBtn
            size="small"
            variant="text"
            @click.stop="expanded = expanded === dataTableItem(row).id ? null : dataTableItem(row).id"
          >
            {{ t('activities.changes') }}
          </VBtn>
        </template>
        <template #no-data>
          <TaraEmptyState
            icon="ri-history-line"
            :title="t('activities.empty')"
            :description="t('activities.emptyHint')"
          />
        </template>
        <template #bottom>
          <div class="d-flex justify-center pa-3">
            <TaraPagination
              v-model="page"
              :length="Math.max(1, Math.ceil(total / 25))"
            />
          </div>
        </template>
      </VDataTable>
      <VExpandTransition>
        <VCard v-if="expanded != null" class="mt-4" variant="outlined">
          <VCardText>
            <template v-for="row in items.filter(i => i.id === expanded)" :key="row.id">
              <p v-if="row.beforeJson" class="text-subtitle-2">
                {{ t('activities.before') }}
              </p>
              <pre v-if="row.beforeJson" class="activity-pre">{{ row.beforeJson }}</pre>
              <p v-if="row.afterJson" class="text-subtitle-2">
                {{ t('activities.after') }}
              </p>
              <pre v-if="row.afterJson" class="activity-pre">{{ row.afterJson }}</pre>
              <p v-if="row.detail" class="text-body-2">
                {{ row.detail }}
              </p>
            </template>
          </VCardText>
        </VCard>
      </VExpandTransition>
  </TaraPageCard>
</template>

<style scoped>
.activity-pre {
  direction: ltr;
  text-align: left;
  font-size: 0.8rem;
  overflow-x: auto;
  max-height: 240px;
}
</style>