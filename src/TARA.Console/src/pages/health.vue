<script setup lang="ts">
definePage({
  meta: {
    layout: 'default',
    public: true,
  },
})

const { t } = useI18n()
const { formatDateTime } = useTaraLocaleFormat()
const loading = ref(false)
const live = ref<'healthy' | 'unhealthy' | 'unknown'>('unknown')
const ready = ref<'healthy' | 'unhealthy' | 'unknown'>('unknown')
const liveDetail = ref<string | null>(null)
const readyDetail = ref<string | null>(null)
const checkedAt = ref<Date | null>(null)

async function probe(path: string) {
  const res = await fetch(path, { cache: 'no-store' })
  const text = await res.text()
  return { ok: res.ok, text }
}

async function refresh() {
  loading.value = true
  try {
    const [l, r] = await Promise.all([
      probe('/health/live'),
      probe('/health/ready'),
    ])
    live.value = l.ok ? 'healthy' : 'unhealthy'
    ready.value = r.ok ? 'healthy' : 'unhealthy'
    liveDetail.value = l.text
    readyDetail.value = r.text
    checkedAt.value = new Date()
  }
  catch {
    live.value = 'unhealthy'
    ready.value = 'unhealthy'
    liveDetail.value = null
    readyDetail.value = null
    checkedAt.value = new Date()
  }
  finally {
    loading.value = false
  }
}

onMounted(refresh)
</script>

<template>
  <TaraConsoleHelp
    guide-anchor="#scenario-viewer-triage"
    text-key="consoleHelp.health"
  />
  <TaraPageCard
    :title="t('health.title')"
    :subtitle="t('health.subtitle')"
    :loading="loading"
  >
    <template #actions>
      <VBtn
        variant="tonal"
        :loading="loading"
        prepend-icon="ri-refresh-line"
        @click="refresh"
      >
        {{ t('health.refresh') }}
      </VBtn>
    </template>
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
            <div>{{ t(`health.status.${live}`) }}</div>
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
            <div>{{ t(`health.status.${ready}`) }}</div>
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