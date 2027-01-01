<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import { useTaraPublishContext } from '@/composables/taraPublishContext'

const props = defineProps<{
  environmentId: string | null
}>()

const emit = defineEmits<{
  activated: []
}>()

const { t } = useI18n()
const { formatDateTime } = useTaraLocaleFormat()
const auth = useAuthStore()
const publish = useTaraPublishContext()

const publishErrorText = computed(() => {
  const err = publish.lastError.value
  if (!err?.trim())
    return null
  if (err === 'approval-required')
    return t('publish.approvalRequired')
  return err
})

interface VersionRow {
  version: number
  status: string
  createdUtc: string
  sha256: string
  isActive: boolean
}

const versions = ref<VersionRow[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
const confirmVersion = ref<number | null>(null)
const dialogOpen = ref(false)

async function load() {
  if (!props.environmentId)
    return
  loading.value = true
  error.value = null
  try {
    versions.value = await $api<VersionRow[]>(`/environments/${props.environmentId}/versions`)
    await publish.refreshApprovals(props.environmentId)
  }
  catch (e: unknown) {
    error.value = e instanceof Error ? e.message : String(e)
    versions.value = []
  }
  finally {
    loading.value = false
  }
}

function openActivate(version: number) {
  confirmVersion.value = version
  dialogOpen.value = true
}

async function activateConfirmed() {
  const envId = props.environmentId
  const version = confirmVersion.value
  if (!envId || version == null || !auth.isAdmin)
    return
  dialogOpen.value = false
  const ok = await publish.rollbackToVersion(envId, version)
  if (ok) {
    await load()
    emit('activated')
  }
}

watch(() => props.environmentId, () => load(), { immediate: true })

defineExpose({ load })
</script>

<template>
  <VCard class="mt-4">
    <VCardTitle class="d-flex flex-wrap gap-2 justify-space-between align-center">
      <span>{{ t('versions.title') }}</span>
      <VBtn
        size="small"
        variant="tonal"
        :loading="loading"
        @click="load"
      >
        {{ t('versions.refresh') }}
      </VBtn>
    </VCardTitle>
    <VCardText>
      <p class="text-body-2 text-medium-emphasis mb-3">
        {{ t('versions.hint') }}
      </p>
      <VAlert
        v-if="error"
        type="error"
        class="mb-3"
        density="compact"
      >
        {{ error }}
      </VAlert>
      <VAlert
        v-if="publishErrorText"
        type="error"
        variant="tonal"
        density="compact"
        class="mb-3"
      >
        {{ publishErrorText }}
      </VAlert>
      <VAlert
        v-if="publish.isProduction && auth.isAdmin"
        type="info"
        variant="tonal"
        density="compact"
        class="mb-3"
      >
        {{ t('versions.productionApprovalHint') }}
      </VAlert>
      <VTable
        v-if="versions.length"
        density="compact"
      >
        <thead>
          <tr>
            <th scope="col">{{ t('config.activeVersion') }}</th>
            <th scope="col">{{ t('versions.publishedAt') }}</th>
            <th scope="col">{{ t('config.sha256') }}</th>
            <th scope="col" />
          </tr>
        </thead>
        <tbody>
          <tr
            v-for="row in versions"
            :key="row.version"
          >
            <td>
              {{ row.version }}
              <VChip
                v-if="row.isActive"
                size="x-small"
                color="success"
                class="ms-1"
              >
                {{ t('versions.active') }}
              </VChip>
            </td>
            <td>{{ formatDateTime(row.createdUtc) }}</td>
            <td class="text-truncate" style="max-width: 14rem">
              {{ row.sha256 }}
            </td>
            <td class="text-end">
              <VBtn
                v-if="auth.isAdmin && !row.isActive"
                size="small"
                variant="outlined"
                @click="openActivate(row.version)"
              >
                {{ t('versions.activate') }}
              </VBtn>
            </td>
          </tr>
        </tbody>
      </VTable>
      <p
        v-else-if="!loading"
        class="text-medium-emphasis mb-0"
      >
        {{ t('versions.empty') }}
      </p>
      <TaraVersionCompare
        v-if="auth.isAdmin && versions.length >= 2"
        :environment-id="environmentId"
        :versions="versions.map(v => v.version)"
      />
    </VCardText>
  </VCard>

  <TaraDialog
    v-model="dialogOpen"
    :max-width="440"
    :adaptive-fullscreen="false"
  >
    <VCard>
      <VCardTitle>{{ t('versions.activateConfirmTitle') }}</VCardTitle>
      <VCardText>
        <p>{{ t('versions.activateConfirmBody', { version: confirmVersion ?? '' }) }}</p>
        <p class="text-body-2 text-medium-emphasis mb-0">
          {{ t('versions.rollbackScenario') }}
        </p>
        <VAlert
          v-if="publish.isProduction"
          type="warning"
          variant="tonal"
          density="compact"
          class="mt-3 mb-0"
        >
          {{ t('versions.productionApprovalHint') }}
        </VAlert>
      </VCardText>
      <TaraDialogActions>
        <TaraBtnCancel @click="dialogOpen = false">
          {{ t('clusters.cancel') }}
        </TaraBtnCancel>
        <TaraBtnSave
          :loading="publish.isActionBusy('rollback')"
          @click="activateConfirmed"
        >
          {{ t('versions.activate') }}
        </TaraBtnSave>
      </TaraDialogActions>
    </VCard>
  </TaraDialog>
</template>