<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { provideTaraPublish } from '@/composables/taraPublishContext'
import TaraPublishPanel from '@/components/TaraPublishPanel.vue'

const { t } = useI18n()
const auth = useAuthStore()
const publish = provideTaraPublish()

interface ActiveVersion {
  version: number
  sha256: string
}

const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()
const versionsPanel = ref<{ load: () => Promise<void> } | null>(null)
const active = ref<ActiveVersion | null>(null)
const loading = ref(false)
const importMessage = ref<string | null>(null)
const importDialogOpen = ref(false)
const importBackupFirst = ref(true)
const pendingImportFile = ref<File | null>(null)
const integrations = ref<{
  rabbitMqEnabled: boolean
  rabbitMqReachable: boolean
  publishMode: string
  outboxPending: number
  outboxFailed: number
  outboxSentLast24Hours: number
} | null>(null)

async function loadIntegrations() {
  if (!auth.isAdmin) {
    integrations.value = null
    return
  }
  try {
    integrations.value = await $api('/integrations/status')
  }
  catch {
    integrations.value = null
  }
}

async function loadActive() {
  if (!environmentId.value)
    return
  loading.value = true
  try {
    active.value = await $api<ActiveVersion>(
      `/environments/${environmentId.value}/publish/active`,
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
  const data = await $api(`/environments/${environmentId.value}/configuration/export`)
  const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' })
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = `tara-export-${environmentId.value}.json`
  anchor.click()
  URL.revokeObjectURL(url)
}

async function exportGitOps() {
  if (!environmentId.value)
    return
  await publish.exportGitOps(environmentId.value)
}

function onImportFileChosen(file: File | undefined) {
  if (!file)
    return
  pendingImportFile.value = file
  importDialogOpen.value = true
}

async function importConfiguration(file: File) {
  importMessage.value = null
  const text = await file.text()
  const body = JSON.parse(text) as {
    schemaVersion: number
    clusters: unknown[]
    routes?: Record<string, unknown>
  }
  await $api(`/environments/${environmentId.value}/configuration/import`, {
    method: 'POST',
    body: {
      schemaVersion: body.schemaVersion >= 2 ? 2 : body.schemaVersion,
      clusters: body.clusters,
      routes: body.routes ?? undefined,
      replaceExisting: false,
    },
  })
  importMessage.value = t('config.imported')
  await loadActive()
}

async function confirmImport() {
  const file = pendingImportFile.value
  if (!file || !environmentId.value)
    return
  importDialogOpen.value = false
  try {
    if (importBackupFirst.value)
      await exportConfiguration()
    await importConfiguration(file)
  }
  finally {
    pendingImportFile.value = null
  }
}

async function refresh() {
  await Promise.all([loadActive(), loadIntegrations()])
}

async function onPublished() {
  await loadActive()
  await versionsPanel.value?.load()
}

whenReady(refresh)
watchEnvironment(refresh)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraConsoleHelp
    :guide-anchor="auth.isAdmin ? '#scenario-step-publish' : '#scenario-viewer-menu'"
    :text-key="auth.isAdmin ? 'consoleHelp.configuration' : 'consoleHelp.configurationViewer'"
  />
  <TaraGitOpsHelp v-if="auth.isAdmin" />
  <VCard :loading="loading">
    <VCardTitle class="d-flex flex-wrap gap-2 justify-space-between align-center">
      <div>
        <span>{{ t('Configuration') }}</span>
        <p class="text-body-2 text-medium-emphasis font-weight-regular mb-0 mt-1">
          {{ t('config.pageHint') }}
        </p>
      </div>
      <div
        v-if="auth.isAdmin"
        class="d-flex gap-2 flex-wrap"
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
          variant="tonal"
          :disabled="!active"
          @click="exportGitOps"
        >
          {{ t('config.gitopsExport') }}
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
            @change="(e: Event) => { onImportFileChosen((e.target as HTMLInputElement).files?.[0]); (e.target as HTMLInputElement).value = '' }"
          >
        </VBtn>
      </div>
    </VCardTitle>
    <VCardText>
      <VAlert
        v-if="importMessage"
        type="success"
        variant="tonal"
        class="mb-3"
        density="compact"
      >
        {{ importMessage }}
      </VAlert>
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

  <VCard
    v-if="auth.isAdmin && integrations"
    class="mt-4"
  >
    <VCardTitle class="d-flex justify-space-between align-center flex-wrap gap-2">
      <span>{{ t('integrations.title') }}</span>
      <VBtn
        size="small"
        variant="tonal"
        @click="loadIntegrations"
      >
        {{ t('analytics.refresh') }}
      </VBtn>
    </VCardTitle>
    <VCardText>
      <VRow dense>
        <VCol cols="12" sm="6" md="4">
          <strong>{{ t('integrations.mode') }}:</strong>
          {{ integrations.publishMode === 'rabbitmq' ? 'RabbitMQ' : t('integrations.loggingMode') }}
        </VCol>
        <VCol cols="12" sm="6" md="4">
          <strong>{{ t('integrations.rabbitEnabled') }}:</strong>
          {{ integrations.rabbitMqEnabled ? t('integrations.yes') : t('integrations.no') }}
        </VCol>
        <VCol cols="12" sm="6" md="4">
          <strong>{{ t('integrations.rabbitReachable') }}:</strong>
          <template v-if="integrations.rabbitMqEnabled">
            {{ integrations.rabbitMqReachable ? t('integrations.yes') : t('integrations.unreachable') }}
          </template>
          <template v-else>
            —
          </template>
        </VCol>
        <VCol cols="12" sm="6" md="4">
          <strong>{{ t('integrations.outboxPending') }}:</strong> {{ integrations.outboxPending }}
        </VCol>
        <VCol cols="12" sm="6" md="4">
          <strong>{{ t('integrations.outboxFailed') }}:</strong> {{ integrations.outboxFailed }}
        </VCol>
        <VCol cols="12" sm="6" md="4">
          <strong>{{ t('integrations.outboxSent') }}:</strong> {{ integrations.outboxSentLast24Hours }}
        </VCol>
      </VRow>
    </VCardText>
  </VCard>

  <TaraPublishPanel @published="onPublished" />

  <TaraConfigurationVersions
    ref="versionsPanel"
    :environment-id="environmentId"
    @activated="loadActive"
  />

  <TaraDialog
    v-model="importDialogOpen"
    :max-width="480"
    :adaptive-fullscreen="false"
  >
    <VCard :title="t('config.importWizardTitle')">
      <VCardText>
        <p class="mb-3">
          {{ t('config.importWizardBody') }}
        </p>
        <VCheckbox
          v-model="importBackupFirst"
          hide-details
        >
          <template #label>
            <TaraFieldLabel
              :label="t('config.importBackupFirst')"
              hint-key="config.fieldHints.importBackupFirst"
            />
          </template>
        </VCheckbox>
      </VCardText>
      <TaraDialogActions>
        <TaraBtnCancel @click="importDialogOpen = false">
          {{ t('clusters.cancel') }}
        </TaraBtnCancel>
        <TaraBtnSave @click="confirmImport">
          {{ t('config.importConfirm') }}
        </TaraBtnSave>
      </TaraDialogActions>
    </VCard>
  </TaraDialog>
</template>