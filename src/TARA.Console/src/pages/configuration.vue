<script setup lang="ts">
import { TARA_DEV_ENVIRONMENT_ID } from '@/constants/tara'

const { t } = useI18n()

interface ActiveVersion {
  version: number
  sha256: string
}

const environmentId = TARA_DEV_ENVIRONMENT_ID
const active = ref<ActiveVersion | null>(null)
const loading = ref(false)

async function loadActive() {
  loading.value = true
  try {
    active.value = await $api<ActiveVersion>(
      `/environments/${environmentId}/publish/active`,
    )
  }
  catch {
    active.value = null
  }
  finally {
    loading.value = false
  }
}

onMounted(loadActive)
</script>

<template>
  <VCard :loading="loading">
    <VCardTitle>{{ t('Configuration') }}</VCardTitle>
    <VCardText>
      <template v-if="active">
        <p class="mb-2">
          <strong>{{ t('config.activeVersion') }}:</strong> {{ active.version }}
        </p>
        <p class="text-body-2 text-medium-emphasis text-break">
          <strong>{{ t('config.sha256') }}:</strong> {{ active.sha256 }}
        </p>
      </template>
      <p
        v-else
        class="text-medium-emphasis"
      >
        {{ t('config.none') }}
      </p>
    </VCardText>
  </VCard>
</template>