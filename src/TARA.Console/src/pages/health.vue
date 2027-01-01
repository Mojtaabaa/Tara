<script setup lang="ts">
import { useAsyncData } from '@/composables/useAsyncData'

definePage({
  meta: {
    layout: 'default',
    public: true,
  },
})

const { t } = useI18n()
const { formatDateTime } = useTaraLocaleFormat()

async function probe(path: string, signal: AbortSignal) {
  const res = await fetch(path, { cache: 'no-store', signal })
  const text = await res.text()
  return { ok: res.ok, text }
}

const liveState = useAsyncData('health:live', ({ signal }) => probe('/health/live', signal), {
  keepPreviousData: true,
  retry: 1,
})
const readyState = useAsyncData('health:ready', ({ signal }) => probe('/health/ready', signal), {
  keepPreviousData: true,
  retry: 1,
})

const live = computed<'healthy' | 'unhealthy' | 'unknown'>(() => {
  if (liveState.error.value)
    return 'unhealthy'
  if (!liveState.data.value)
    return 'unknown'
  return liveState.data.value.ok ? 'healthy' : 'unhealthy'
})
const ready = computed<'healthy' | 'unhealthy' | 'unknown'>(() => {
  if (readyState.error.value)
    return 'unhealthy'
  if (!readyState.data.value)
    return 'unknown'
  return readyState.data.value.ok ? 'healthy' : 'unhealthy'
})
const loading = computed(() => liveState.loading.value || readyState.loading.value)
const refreshing = computed(() => liveState.refreshing.value || readyState.refreshing.value)
const liveDetail = computed(() => liveState.data.value?.text ?? null)
const readyDetail = computed(() => readyState.data.value?.text ?? null)
const checkedAt = computed(() => {
  const times = [liveState.lastUpdated.value, readyState.lastUpdated.value].filter((x): x is number => typeof x === 'number')
  return times.length ? new Date(Math.max(...times)) : null
})

function refresh() {
  return Promise.all([liveState.refresh(), readyState.refresh()])
}

onMounted(() => {
  // useAsyncData executes immediately for both probes concurrently; this keeps explicit refresh available.
})
</script>

<template>
  <TaraConsoleHelp
    guide-anchor="#scenario-viewer-triage"
    text-key="consoleHelp.health"
  />
  <TaraPageCard
    :title="t('health.title')"
    :subtitle="t('health.subtitle')"
    :loading="loading || refreshing"
  >
    <template #actions>
      <TaraActionButton
        action="refresh"
        :loading="loading || refreshing"
        @click="refresh"
      >
        {{ t('health.refresh') }}
      </TaraActionButton>
    </template>
    <VAlert
      v-if="liveState.error.value || readyState.error.value"
      type="warning"
      variant="tonal"
      density="compact"
      class="mb-4"
      role="alert"
    >
      {{ t('common.retry') }}
      <VBtn
        size="small"
        variant="text"
        @click="refresh"
      >
        {{ t('common.retry') }}
      </VBtn>
    </VAlert>
    <VRow>
      <VCol cols="12" sm="6">
        <VCard
          variant="tonal"
          :color="live === 'healthy' ? 'success' : live === 'unknown' ? undefined : 'error'"
        >
          <VCardText>
            <div class="text-subtitle-1 font-weight-medium">
              /health/live
            </div>
            <div class="d-flex align-center gap-2">
              <span>{{ t(`health.status.${live}`) }}</span>
              <VProgressCircular
                v-if="liveState.refreshing.value"
                indeterminate
                size="14"
                width="2"
                :aria-label="t('common.loading')"
              />
            </div>
          </VCardText>
        </VCard>
      </VCol>
      <VCol cols="12" sm="6">
        <VCard
          variant="tonal"
          :color="ready === 'healthy' ? 'success' : ready === 'unknown' ? undefined : 'error'"
        >
          <VCardText>
            <div class="text-subtitle-1 font-weight-medium">
              /health/ready
            </div>
            <div class="d-flex align-center gap-2">
              <span>{{ t(`health.status.${ready}`) }}</span>
              <VProgressCircular
                v-if="readyState.refreshing.value"
                indeterminate
                size="14"
                width="2"
                :aria-label="t('common.loading')"
              />
            </div>
          </VCardText>
        </VCard>
      </VCol>
    </VRow>
    <p
      v-if="checkedAt"
      class="text-caption text-medium-emphasis mt-4 mb-0"
    >
      {{ t('health.checkedAt') }}: {{ formatDateTime(checkedAt) }}
    </p>
    <details
      v-if="liveDetail"
      class="mt-4"
    >
      <summary class="text-body-2 cursor-pointer">
        live
      </summary>
      <pre class="text-caption health-pre">{{ liveDetail }}</pre>
    </details>
    <details
      v-if="readyDetail"
      class="mt-2"
    >
      <summary class="text-body-2 cursor-pointer">
        ready
      </summary>
      <pre class="text-caption health-pre">{{ readyDetail }}</pre>
    </details>
    <p class="text-subtitle-2 mt-6 mb-2">
      {{ t('health.relatedTitle') }}
    </p>
    <div class="d-flex flex-wrap gap-2">
      <VBtn
        size="small"
        variant="tonal"
        :to="{ name: 'root' }"
      >
        {{ t('health.goDashboard') }}
      </VBtn>
      <VBtn
        size="small"
        variant="tonal"
        :to="{ name: 'errors' }"
      >
        {{ t('health.goErrors') }}
      </VBtn>
      <VBtn
        size="small"
        variant="tonal"
        :to="{ name: 'nodes' }"
      >
        {{ t('health.goNodes') }}
      </VBtn>
    </div>
    <VBtn
      class="mt-6"
      variant="text"
      :to="{ name: 'login' }"
    >
      {{ t('health.backLogin') }}
    </VBtn>
  </TaraPageCard>
</template>

<style scoped>
.health-pre {
  overflow-x: auto;
  direction: ltr;
  text-align: left;
}
</style>
