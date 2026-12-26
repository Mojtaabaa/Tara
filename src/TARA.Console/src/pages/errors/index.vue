<script setup lang="ts">
import { downloadCsv } from '@/utils/downloadCsv'
import { parseApiError } from '@/utils/parseApiError'
import { TARA_LIMITS } from '@/composables/useTaraFieldRules'

definePage({
  meta: {
    layout: 'default',
  },
})

const { t } = useI18n()
const q = ref('')
const page = ref(1)
const items = ref<Array<{
  id: number
  publicId: string
  message: string
  requestPath: string | null
  httpMethod: string | null
  statusCode: number | null
  userName: string | null
  atUtc: string
}>>([])
const total = ref(0)
const loading = ref(false)
const loadError = ref<string | null>(null)
const copySnackbar = ref(false)

const headers = computed(() => [
  { title: t('errors.time'), key: 'atUtc' },
  { title: t('errors.message'), key: 'message' },
  { title: t('errors.path'), key: 'requestPath' },
  { title: t('errors.publicLink'), key: 'publicId', sortable: false },
])

async function load() {
  loading.value = true
  loadError.value = null
  try {
    const res = await $api<{ items: typeof items.value; total: number }>('/console/logs/errors', {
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

function publicUrl(publicId: string) {
  return `${window.location.origin}/errors/public/${publicId}`
}

async function copyLink(publicId: string) {
  await navigator.clipboard.writeText(publicUrl(publicId))
  copySnackbar.value = true
}

function exportCsv() {
  downloadCsv(
    'tara-errors.csv',
    [
      t('errors.time'),
      t('errors.message'),
      t('errors.path'),
      'publicId',
    ],
    items.value.map(row => [
      row.atUtc,
      row.message,
      row.requestPath ?? '',
      row.publicId,
    ]),
  )
}

watch(page, load)
onMounted(load)
</script>

<template>
  <TaraConsoleHelp
    guide-anchor="#scenario-viewer-triage"
    text-key="consoleHelp.errors"
  />
  <VCard>
    <VCardTitle class="d-flex flex-wrap align-center justify-space-between gap-2">
      <div>
        <div>{{ t('errors.title') }}</div>
        <p class="text-body-2 text-medium-emphasis font-weight-regular mb-0 mt-1">
          {{ t('errors.subtitle') }}
        </p>
      </div>
      <VChip
        v-if="total > 0"
        size="small"
        variant="tonal"
      >
        {{ t('errors.total', { count: total }) }}
      </VChip>
    </VCardTitle>
    <VCardText>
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
      <div class="d-flex flex-wrap gap-3 mb-4 align-center">
        <VTextField
          v-model="q"
          density="compact"
          hide-details
          clearable
          prepend-inner-icon="ri-search-line"
          :maxlength="TARA_LIMITS.searchQuery"
          style="max-width: 360px;"
          @keyup.enter="page = 1; load()"
          @click:clear="page = 1; load()"
        >
          <template #label>
            <TaraFieldLabel
              :label="t('errors.search')"
              hint-key="errors.fieldHints.search"
            />
          </template>
        </VTextField>
        <VBtn
          :loading="loading"
          @click="load"
        >
          {{ t('errors.refresh') }}
        </VBtn>
        <VBtn
          variant="tonal"
          :disabled="!items.length"
          @click="exportCsv"
        >
          {{ t('export.csv') }}
        </VBtn>
      </div>
      <VTable
        v-if="items.length || loading"
        density="comfortable"
        class="errors-table"
      >
        <thead>
          <tr>
            <th
              v-for="h in headers"
              :key="h.key"
              scope="col"
            >
              {{ h.title }}
            </th>
          </tr>
        </thead>
        <tbody>
          <tr v-if="loading && !items.length">
            <td
              :colspan="headers.length"
              class="text-center py-8"
            >
              <VProgressCircular indeterminate size="32" />
            </td>
          </tr>
          <tr
            v-for="row in items"
            :key="row.id"
          >
            <td class="text-no-wrap">
              {{ new Date(row.atUtc).toLocaleString('fa-IR') }}
            </td>
            <td>
              <span class="errors-message">{{ row.message }}</span>
            </td>
            <td class="text-medium-emphasis text-body-2">
              {{ row.requestPath ?? '—' }}
            </td>
            <td>
              <div class="d-flex flex-wrap gap-1">
                <VBtn
                  size="small"
                  variant="tonal"
                  @click="copyLink(row.publicId)"
                >
                  {{ t('errors.copyLink') }}
                </VBtn>
                <VBtn
                  size="small"
                  variant="text"
                  :to="`/errors/public/${row.publicId}`"
                >
                  {{ t('errors.view') }}
                </VBtn>
              </div>
            </td>
          </tr>
        </tbody>
      </VTable>
      <VAlert
        v-else-if="!loading"
        type="info"
        variant="tonal"
      >
        {{ t('errors.empty') }}
      </VAlert>
      <div
        v-if="total > 25"
        class="d-flex justify-center pa-3"
      >
        <TaraPagination
          v-model="page"
          :length="Math.max(1, Math.ceil(total / 25))"
        />
      </div>
    </VCardText>
  </VCard>

  <VSnackbar
    v-model="copySnackbar"
    location="bottom"
    :timeout="2500"
  >
    {{ t('errors.copied') }}
  </VSnackbar>
</template>

<style scoped>
.errors-message {
  display: block;
  max-width: 28rem;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.errors-table {
  display: block;
  overflow-x: auto;
}
</style>