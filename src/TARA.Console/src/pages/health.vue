<script setup lang="ts">
definePage({
  meta: {
    layout: 'default',
    public: true,
  },
})

const { t } = useI18n()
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
  <VContainer class="pa-0" max-width="720">
    <VCard>
      <VCardTitle>{{ t('health.title') }}</VCardTitle>
      <VCardText>
        <p class="text-body-2 text-medium-emphasis mb-4">
          {{ t('health.subtitle') }}
        </p>
        <VBtn :loading="loading" class="mb-4" @click="refresh">
          {{ t('health.refresh') }}
        </VBtn>
        <VRow>
          <VCol cols="12" sm="6">
            <VCard variant="tonal" :color="live === 'healthy' ? 'success' : 'error'">
              <VCardText>
                <div class="text-subtitle-1 font-weight-medium">
                  /health/live
                </div>
                <div>{{ t(`health.status.${live}`) }}</div>
              </VCardText>
            </VCard>
          </VCol>
          <VCol cols="12" sm="6">
            <VCard variant="tonal" :color="ready === 'healthy' ? 'success' : 'error'">
              <VCardText>
                <div class="text-subtitle-1 font-weight-medium">
                  /health/ready
                </div>
                <div>{{ t(`health.status.${ready}`) }}</div>
              </VCardText>
            </VCard>
          </VCol>
        </VRow>
        <p v-if="checkedAt" class="text-caption mt-4">
          {{ t('health.checkedAt') }}: {{ checkedAt.toLocaleString('fa-IR') }}
        </p>
        <details v-if="liveDetail" class="mt-4">
          <summary class="text-body-2">live</summary>
          <pre class="text-caption health-pre">{{ liveDetail }}</pre>
        </details>
        <details v-if="readyDetail" class="mt-2">
          <summary class="text-body-2">ready</summary>
          <pre class="text-caption health-pre">{{ readyDetail }}</pre>
        </details>
        <VBtn class="mt-6" variant="text" :to="{ name: 'login' }">
          {{ t('health.backLogin') }}
        </VBtn>
      </VCardText>
    </VCard>
  </VContainer>
</template>

<style scoped>
.health-pre {
  overflow-x: auto;
  direction: ltr;
  text-align: left;
}
</style>