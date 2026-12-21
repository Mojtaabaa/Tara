<script setup lang="ts">
import { TARA_DEV_ENVIRONMENT_ID } from '@/constants/tara'

const { t } = useI18n()
const environmentId = TARA_DEV_ENVIRONMENT_ID
const routes = ref<Record<string, unknown> | null>(null)
const loading = ref(false)

async function loadRoutes() {
  loading.value = true
  try {
    const body = await $api<{ routes: Record<string, unknown> }>(
      `/environments/${environmentId}/configuration/export`,
    )
    routes.value = body.routes as Record<string, unknown>
  }
  finally {
    loading.value = false
  }
}

onMounted(loadRoutes)
</script>

<template>
  <VCard :loading="loading">
    <VCardTitle class="d-flex justify-space-between align-center">
      <span>{{ t('routes.title') }}</span>
      <VBtn
        size="small"
        variant="tonal"
        @click="loadRoutes"
      >
        {{ t('clusters.refresh') }}
      </VBtn>
    </VCardTitle>
    <VCardText>
      <pre
        v-if="routes"
        class="text-body-2"
      >{{ JSON.stringify(routes, null, 2) }}</pre>
      <p
        v-else
        class="text-medium-emphasis"
      >
        {{ t('routes.none') }}
      </p>
    </VCardText>
  </VCard>
</template>