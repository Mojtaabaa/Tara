<script setup lang="ts">
import { TARA_DEV_ENVIRONMENT_ID } from '@/constants/tara'
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const auth = useAuthStore()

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

async function exportConfiguration() {
  const data = await $api(`/environments/${environmentId}/configuration/export`)
  const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' })
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = `tara-export-${environmentId}.json`
  anchor.click()
  URL.revokeObjectURL(url)
}

async function importConfiguration(file: File) {
  const text = await file.text()
  const body = JSON.parse(text) as { schemaVersion: number, clusters: unknown[] }
  await $api(`/environments/${environmentId}/configuration/import`, {
    method: 'POST',
    body: {
      schemaVersion: body.schemaVersion,
      clusters: body.clusters,
      replaceExisting: false,
    },
  })
  await loadActive()
}

onMounted(loadActive)
</script>

<template>
  <VCard :loading="loading">
    <VCardTitle class="d-flex flex-wrap gap-2 justify-space-between align-center">
      <span>{{ t('Configuration') }}</span>
      <div
        v-if="auth.isAdmin"
        class="d-flex gap-2"
      >
        <VBtn
          size="small"
          variant="tonal"
          @click="exportConfiguration"
        >
          {{ t('config.export') }}
        </VBtn>
        <VBtn
          size="small"
          variant="outlined"
          tag="label"
        >
          {{ t('config.import') }}
          <input
            type="file"
            accept="application/json"
            hidden
            @change="(e: Event) => { const f = (e.target as HTMLInputElement).files?.[0]; if (f) importConfiguration(f) }"
          >
        </VBtn>
      </div>
    </VCardTitle>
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