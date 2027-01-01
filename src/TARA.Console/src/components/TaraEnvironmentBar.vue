<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import { useTaraEnvironmentStore } from '@/stores/tara-environment'
import { parseApiError } from '@/utils/parseApiError'
import { useTaraFieldRules } from '@/composables/useTaraFieldRules'

const { t } = useI18n()
const { required, maxLength, validateForm, TARA_LIMITS } = useTaraFieldRules()
const envNameRules = [required, maxLength(TARA_LIMITS.environmentName)]
const auth = useAuthStore()
const envStore = useTaraEnvironmentStore()

const HINT_KEY = 'tara-env-hint-dismissed-v1'
const showHint = ref(localStorage.getItem(HINT_KEY) !== '1')
function dismissHint() {
  showHint.value = false
  localStorage.setItem(HINT_KEY, '1')
}

const createOpen = ref(false)
const newEnvName = ref('')
const newEnvProd = ref(false)
const creating = ref(false)
const createError = ref<string | null>(null)
const patchingProd = ref(false)
const editOpen = ref(false)
const editName = ref('')
const editError = ref<string | null>(null)
const editing = ref(false)
const deleteOpen = ref(false)
const deleteCascade = ref(false)
const deleteError = ref<string | null>(null)
const deleting = ref(false)
const dependencyHint = ref<string | null>(null)
const createFormRef = ref<{ validate: () => Promise<{ valid: boolean }> } | null>(null)
const editFormRef = ref<{ validate: () => Promise<{ valid: boolean }> } | null>(null)

const selectedEnv = computed(() => {
  const id = envStore.environmentId ?? envStore.environments[0]?.id
  if (!id)
    return undefined
  return envStore.environments.find(e => e.id === id)
})

const canDeleteEnvironment = computed(() => auth.isAdmin && !!selectedEnv.value)

onMounted(() => envStore.ensureLoaded())

async function toggleProduction(value: boolean | null) {
  if (!envStore.environmentId || value === null)
    return
  patchingProd.value = true
  try {
    await envStore.patchEnvironment(envStore.environmentId, { isProduction: value })
  }
  finally {
    patchingProd.value = false
  }
}

async function createEnv() {
  if (!(await validateForm(createFormRef.value)))
    return
  creating.value = true
  createError.value = null
  try {
    await envStore.createEnvironment(newEnvName.value.trim(), newEnvProd.value)
    createOpen.value = false
    newEnvName.value = ''
    newEnvProd.value = false
  }
  catch (e: unknown) {
    createError.value = parseApiError(e)
  }
  finally {
    creating.value = false
  }
}

watch(createOpen, open => {
  if (open)
    createError.value = null
})

function openEdit() {
  if (!selectedEnv.value)
    return
  editName.value = selectedEnv.value.name
  editError.value = null
  editOpen.value = true
}

async function saveEdit() {
  if (!envStore.environmentId)
    return
  if (!(await validateForm(editFormRef.value)))
    return
  editing.value = true
  editError.value = null
  try {
    await envStore.patchEnvironment(envStore.environmentId, { name: editName.value.trim() })
    editOpen.value = false
  }
  catch (e: unknown) {
    editError.value = parseApiError(e)
  }
  finally {
    editing.value = false
  }
}

function openDelete() {
  deleteCascade.value = false
  deleteError.value = null
  dependencyHint.value = null
  deleteOpen.value = true
}

function formatDependencies(e: unknown): string | null {
  if (!e || typeof e !== 'object' || !('data' in e))
    return null
  const data = (e as { data?: { dependencies?: Record<string, number> } }).data
  const deps = data?.dependencies
  if (!deps)
    return null
  const parts = Object.entries(deps)
    .filter(([, n]) => n > 0)
    .map(([key, n]) => `${t(`environment.dep.${key}`)}: ${n}`)
  return parts.length ? parts.join(' · ') : null
}

async function confirmDelete() {
  if (!envStore.environmentId)
    return
  deleting.value = true
  deleteError.value = null
  try {
    await envStore.deleteEnvironment(envStore.environmentId, deleteCascade.value)
    deleteOpen.value = false
  }
  catch (e: unknown) {
    dependencyHint.value = formatDependencies(e)
    deleteError.value = parseApiError(e)
  }
  finally {
    deleting.value = false
  }
}
</script>

<template>
  <VAlert v-if="envStore.error" type="error" class="mb-4" closable @click:close="envStore.error = null">
    {{ envStore.error }}
  </VAlert>

  <VCard v-if="envStore.ready && envStore.environments.length === 0" class="mb-4" variant="tonal">
    <VCardText>
      <p class="mb-3">
        {{ t('environment.none') }}
      </p>
      <VBtn v-if="auth.isAdmin" color="primary" @click="createOpen = true">
        {{ t('environment.create') }}
      </VBtn>
    </VCardText>
  </VCard>

  <div v-else-if="envStore.environmentId || envStore.environments.length" class="d-flex flex-wrap align-center gap-3 mb-4">
    <VSelect
      :model-value="envStore.environmentId ?? envStore.environments[0]?.id"
      :items="envStore.environments"
      item-title="name"
      item-value="id"
      density="compact"
      style="max-width: 320px; min-width: 220px;"
      hide-details
      @update:model-value="envStore.selectEnvironment($event)"
    >
      <template #label>
        <TaraFieldLabel
          :label="t('clusters.environment')"
          hint-key="environment.fieldHints.environmentSelect"
        />
      </template>
    </VSelect>
    <VChip
      v-if="selectedEnv?.isProduction"
      color="warning"
      size="small"
      variant="tonal"
    >
      {{ t('breadcrumb.productionTag') }}
    </VChip>
    <VSwitch
      v-if="auth.isAdmin"
      :model-value="selectedEnv?.isProduction ?? false"
      color="warning"
      density="compact"
      hide-details
      :loading="patchingProd"
      @update:model-value="toggleProduction"
    >
      <template #label>
        <TaraFieldLabel
          :label="t('environment.isProduction')"
          hint-key="environment.fieldHints.isProduction"
        />
      </template>
    </VSwitch>
    <VBtn v-if="auth.isAdmin" size="small" variant="tonal" @click="createOpen = true">
      {{ t('environment.create') }}
    </VBtn>
    <VBtn
      v-if="auth.isAdmin && selectedEnv"
      size="small"
      variant="text"
      @click.stop="openEdit"
    >
      {{ t('environment.edit') }}
    </VBtn>
    <VBtn
      v-if="canDeleteEnvironment"
      size="small"
      variant="text"
      color="error"
      @click.stop="openDelete"
    >
      {{ t('environment.delete') }}
    </VBtn>
  </div>

  <VAlert
    v-if="auth.isAdmin && showHint"
    type="info"
    variant="tonal"
    density="compact"
    class="mb-4"
    closable
    @click:close="dismissHint"
  >
    {{ t('environment.barHint') }}
  </VAlert>

  <TaraDialog v-model="createOpen" :max-width="440">
    <VCard :title="t('environment.createTitle')">
      <VCardText>
        <VAlert
          v-if="createError"
          type="error"
          variant="tonal"
          density="compact"
          class="mb-3"
        >
          {{ createError }}
        </VAlert>
        <VForm ref="createFormRef">
          <VTextField
            v-model="newEnvName"
            autofocus
            hide-details="auto"
            :rules="envNameRules"
            :maxlength="TARA_LIMITS.environmentName"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('environment.name')"
                hint-key="environment.fieldHints.name"
              />
            </template>
          </VTextField>
        </VForm>
        <VSwitch
          v-model="newEnvProd"
          color="primary"
        >
          <template #label>
            <TaraFieldLabel
              :label="t('environment.isProduction')"
              hint-key="environment.fieldHints.isProduction"
            />
          </template>
        </VSwitch>
      </VCardText>
      <TaraDialogActions>
        <TaraBtnCancel @click="createOpen = false">
          {{ t('clusters.cancel') }}
        </TaraBtnCancel>
        <TaraBtnSave :loading="creating" @click="createEnv">
          {{ t('clusters.save') }}
        </TaraBtnSave>
      </TaraDialogActions>
    </VCard>
  </TaraDialog>

  <TaraDialog v-model="editOpen" :max-width="440">
    <VCard :title="t('environment.editTitle')">
      <VCardText>
        <VAlert
          v-if="editError"
          type="error"
          variant="tonal"
          density="compact"
          class="mb-3"
        >
          {{ editError }}
        </VAlert>
        <VForm ref="editFormRef">
          <VTextField
            v-model="editName"
            autofocus
            hide-details="auto"
            :rules="envNameRules"
            :maxlength="TARA_LIMITS.environmentName"
            @keyup.enter="saveEdit"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('environment.name')"
                hint-key="environment.fieldHints.name"
              />
            </template>
          </VTextField>
        </VForm>
      </VCardText>
      <TaraDialogActions>
        <TaraBtnCancel @click="editOpen = false">
          {{ t('clusters.cancel') }}
        </TaraBtnCancel>
        <TaraBtnSave :loading="editing" @click="saveEdit">
          {{ t('clusters.save') }}
        </TaraBtnSave>
      </TaraDialogActions>
    </VCard>
  </TaraDialog>

  <TaraDialog v-model="deleteOpen" :max-width="480" :adaptive-fullscreen="false">
    <VCard :title="t('environment.deleteTitle')">
      <VCardText>
        <p class="mb-3">
          {{ t('environment.deleteBody', { name: selectedEnv?.name ?? '' }) }}
        </p>
        <VAlert
          v-if="dependencyHint"
          type="warning"
          variant="tonal"
          density="compact"
          class="mb-3"
        >
          {{ dependencyHint }}
        </VAlert>
        <VAlert
          v-if="deleteError"
          type="error"
          variant="tonal"
          density="compact"
          class="mb-3"
        >
          {{ deleteError }}
        </VAlert>
        <VCheckbox
          v-model="deleteCascade"
          density="compact"
          hide-details
        >
          <template #label>
            <TaraFieldLabel
              :label="t('environment.deleteCascade')"
              hint-key="environment.fieldHints.deleteCascade"
            />
          </template>
        </VCheckbox>
        <p class="text-caption text-medium-emphasis mt-2 mb-0">
          {{ t('environment.deleteCascadeHint') }}
        </p>
        <p
          v-if="envStore.environments.length <= 1"
          class="text-caption text-warning mt-2 mb-0"
        >
          {{ t('environment.deleteLastHint') }}
        </p>
      </VCardText>
      <TaraDialogActions>
        <TaraBtnCancel @click="deleteOpen = false">
          {{ t('clusters.cancel') }}
        </TaraBtnCancel>
        <TaraBtnDanger :loading="deleting" @click="confirmDelete">
          {{ t('environment.delete') }}
        </TaraBtnDanger>
      </TaraDialogActions>
    </VCard>
  </TaraDialog>
</template>