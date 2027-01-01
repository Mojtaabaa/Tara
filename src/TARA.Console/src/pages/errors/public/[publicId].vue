<script setup lang="ts">
definePage({
  meta: {
    layout: 'blank',
    public: true,
  },
})

const { t } = useI18n()
const { formatDateTime } = useTaraLocaleFormat()
const route = useRoute()
const publicId = computed(() => String((route.params as { publicId?: string }).publicId ?? ''))
const error = ref<{
  message: string
  exceptionType: string | null
  stackTrace: string | null
  requestPath: string | null
  httpMethod: string | null
  statusCode: number | null
  atUtc: string
} | null>(null)
const notFound = ref(false)

onMounted(async () => {
  try {
    error.value = await $api(`/public/errors/${publicId.value}`)
  }
  catch {
    notFound.value = true
  }
})
</script>

<template>
  <VContainer class="py-8" max-width="800">
    <VCard>
      <VCardTitle>{{ t('errors.publicTitle') }}</VCardTitle>
      <VCardText>
        <VAlert v-if="notFound" type="warning">
          {{ t('errors.notFound') }}
        </VAlert>
        <template v-else-if="error">
          <p class="text-body-2 text-medium-emphasis mb-2">
            ID: {{ publicId }}
          </p>
          <p class="text-h6">
            {{ error.message }}
          </p>
          <VList density="compact" class="mt-4">
            <VListItem v-if="error.httpMethod" :title="`${error.httpMethod} ${error.requestPath}`" />
            <VListItem v-if="error.statusCode" :title="`HTTP ${error.statusCode}`" />
            <VListItem :title="formatDateTime(error.atUtc)" />
            <VListItem v-if="error.exceptionType" :subtitle="error.exceptionType" />
          </VList>
          <pre v-if="error.stackTrace" class="error-pre mt-4">{{ error.stackTrace }}</pre>
        </template>
      </VCardText>
    </VCard>
  </VContainer>
</template>

<style scoped>
.error-pre {
  direction: ltr;
  text-align: left;
  font-size: 0.75rem;
  overflow-x: auto;
  max-height: 360px;
}
</style>