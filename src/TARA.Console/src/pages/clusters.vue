<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { provideTaraPublish } from '@/composables/taraPublishContext'
import { parseApiError } from '@/utils/parseApiError'
import { dataTableItem } from '@/utils/dataTableItem'
import { useTaraFieldRules } from '@/composables/useTaraFieldRules'
import type { VForm } from 'vuetify/components/VForm'

provideTaraPublish()

const { t } = useI18n()
const auth = useAuthStore()
const {
  resourceId,
  absoluteHttpUrl,
  destinationWeight,
  validateForm,
  TARA_LIMITS,
} = useTaraFieldRules()

interface DestinationDto {
  id: string
  address: string
  weight: number
  enabled: boolean
  draining?: boolean
}

interface DestinationFormRow extends DestinationDto {
  _uid: number
  editing: boolean
}

let nextDestUid = 1

interface ClusterDto {
  id: string
  policy: string
  health: Record<string, unknown>
  destinations: DestinationDto[]
}

const policyOptions = [
  'RoundRobin',
  'LeastRequests',
  'Random',
  'PowerOfTwoChoices',
  'WeightedRoundRobin',
  'IpHash',
  'ConsistentHash',
  'WeightedLeastRequests',
  'FirstAlphabetical',
]

const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()
const { mobile: tableMobile } = useTaraResponsiveTable()
const clusters = ref<ClusterDto[]>([])
const loading = ref(false)
const saving = ref(false)
const error = ref<string | null>(null)

const clusterFormRef = ref<VForm | null>(null)

const dialogOpen = ref(false)
const dialogMode = ref<'create' | 'edit'>('create')
const formId = ref('')
const formPolicy = ref('RoundRobin')
const formSessionAffinity = ref(false)
function emptyDestinationDto(index = 0): DestinationDto {
  const suffix = index === 0 ? 'primary' : `dest-${index + 1}`
  return { id: suffix, address: '', weight: 100, enabled: true, draining: false }
}

function toDestRow(d: DestinationDto, editing: boolean): DestinationFormRow {
  return { ...d, draining: d.draining ?? false, _uid: nextDestUid++, editing }
}

const formDestinations = ref<DestinationFormRow[]>([toDestRow(emptyDestinationDto(0), true)])
const destDeleteOpen = ref(false)
const destDeleteIndex = ref<number | null>(null)

const deleteDialog = ref(false)
const clusterToDelete = ref<string | null>(null)
const dialogError = ref<string | null>(null)
const deleting = ref(false)
const deleteError = ref<string | null>(null)

const headers = computed(() => ([
  { title: 'ID', key: 'id' },
  { title: t('clusters.policy'), key: 'policy' },
  { title: t('clusters.destinations'), key: 'destinations' },
  { title: '', key: 'actions', sortable: false, width: 120 },
]))

function resetForm() {
  formId.value = 'backend'
  formPolicy.value = 'RoundRobin'
  formSessionAffinity.value = false
  formDestinations.value = [toDestRow(emptyDestinationDto(0), true)]
}

function openCreate() {
  dialogMode.value = 'create'
  dialogError.value = null
  resetForm()
  dialogOpen.value = true
}

function openEdit(cluster: ClusterDto) {
  dialogMode.value = 'edit'
  dialogError.value = null
  formId.value = cluster.id
  formPolicy.value = cluster.policy
  formSessionAffinity.value = (cluster as { sessionAffinityEnabled?: boolean }).sessionAffinityEnabled ?? false
  formDestinations.value = cluster.destinations.map(d => toDestRow({ ...d, draining: d.draining ?? false }, false))
  dialogOpen.value = true
}

function addDestinationRow() {
  formDestinations.value.forEach(r => { r.editing = false })
  formDestinations.value.push(toDestRow(emptyDestinationDto(formDestinations.value.length), true))
}

function openDestEdit(index: number) {
  formDestinations.value.forEach((r, i) => { r.editing = i === index })
}

function requestRemoveDestination(index: number) {
  if (formDestinations.value.length <= 1)
    return
  destDeleteIndex.value = index
  destDeleteOpen.value = true
}

function confirmRemoveDestination() {
  if (destDeleteIndex.value === null || formDestinations.value.length <= 1)
    return
  formDestinations.value.splice(destDeleteIndex.value, 1)
  destDeleteOpen.value = false
  destDeleteIndex.value = null
}

const destPendingDelete = computed(() => {
  if (destDeleteIndex.value === null)
    return null
  return formDestinations.value[destDeleteIndex.value] ?? null
})

async function loadClusters() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    clusters.value = await $api<ClusterDto[]>(
      `/environments/${environmentId.value}/clusters`,
    )
  }
  catch (e) {
    error.value = parseApiError(e)
  }
  finally {
    loading.value = false
  }
}

function validateDestinationIdsUnique(): string | null {
  const seen = new Set<string>()
  for (const dest of formDestinations.value) {
    const id = dest.id.trim()
    if (seen.has(id))
      return t('validation.duplicateDestinationId')
    seen.add(id)
  }
  return null
}

async function saveCluster() {
  if (!auth.isAdmin)
    return
  if (!environmentId.value) {
    dialogError.value = t('clusters.noEnvironment')
    return
  }
  formDestinations.value.forEach(r => { r.editing = true })
  await nextTick()
  const valid = await validateForm(clusterFormRef.value)
  if (!valid) {
    dialogError.value = t('validation.formInvalid')
    return
  }
  const dup = validateDestinationIdsUnique()
  if (dup) {
    dialogError.value = dup
    formDestinations.value.forEach(r => { r.editing = true })
    return
  }
  dialogError.value = null
  saving.value = true
  error.value = null
  try {
    if (dialogMode.value === 'create') {
      await $api(`/environments/${environmentId.value}/clusters`, {
        method: 'POST',
        body: {
          id: formId.value.trim(),
          policy: formPolicy.value,
          destinations: formDestinations.value.map(d => ({
            id: d.id.trim(),
            address: d.address.trim(),
            weight: Number(d.weight),
            enabled: d.enabled,
            draining: !!d.draining,
          })),
          sessionAffinityEnabled: formSessionAffinity.value,
        },
      })
    }
    else {
      await $api(`/environments/${environmentId.value}/clusters/${encodeURIComponent(formId.value)}`, {
        method: 'PUT',
        body: {
          policy: formPolicy.value,
          destinations: formDestinations.value.map(d => ({
            id: d.id.trim(),
            address: d.address.trim(),
            weight: Number(d.weight),
            enabled: d.enabled,
            draining: !!d.draining,
          })),
          sessionAffinityEnabled: formSessionAffinity.value,
        },
      })
    }
    dialogOpen.value = false
    await loadClusters()
  }
  catch (e) {
    dialogError.value = parseApiError(e)
  }
  finally {
    saving.value = false
  }
}

function confirmDelete(clusterId: string) {
  clusterToDelete.value = clusterId
  deleteError.value = null
  deleteDialog.value = true
}

async function deleteCluster() {
  if (!auth.isAdmin || !clusterToDelete.value || !environmentId.value)
    return
  deleting.value = true
  error.value = null
  try {
    await $api(
      `/environments/${environmentId.value}/clusters/${encodeURIComponent(clusterToDelete.value)}`,
      { method: 'DELETE' },
    )
    deleteDialog.value = false
    clusterToDelete.value = null
    await loadClusters()
  }
  catch (e) {
    deleteError.value = parseApiError(e)
  }
  finally {
    deleting.value = false
  }
}

whenReady(loadClusters)
watchEnvironment(loadClusters)

watch(dialogOpen, open => {
  if (open)
    nextTick(() => clusterFormRef.value?.resetValidation())
})
</script>

<template>
  <TaraEnvironmentBar />
  <TaraConsoleHelp
    :guide-anchor="auth.isAdmin ? '#scenario-step-clusters' : '#scenario-viewer-menu'"
    :text-key="auth.isAdmin ? 'consoleHelp.clusters' : 'consoleHelp.clustersViewer'"
  />
  <VAlert
    v-if="auth.isAdmin"
    type="info"
    variant="tonal"
    density="compact"
    class="mb-4"
  >
    {{ t('clusters.pageHint') }}
  </VAlert>
  <VCard>
    <VCardTitle class="d-flex align-center justify-space-between flex-wrap gap-3">
      <span>{{ t('clusters.title') }}</span>
      <div class="d-flex gap-2">
        <TaraBtnSecondary
          v-if="auth.isAdmin"
          @click="openCreate"
        >
          {{ t('clusters.add') }}
        </TaraBtnSecondary>
        <TaraBtnTonal
          :loading="loading"
          @click="loadClusters"
        >
          {{ t('clusters.refresh') }}
        </TaraBtnTonal>
      </div>
    </VCardTitle>
    <VCardText>
      <VAlert
        v-if="error"
        type="error"
        variant="tonal"
        class="mb-4"
      >
        {{ error }}
      </VAlert>
      <VDataTable
        :headers="headers"
        :items="clusters"
        :loading="loading"
        :mobile="tableMobile"
        item-value="id"
        class="text-no-wrap"
      >
        <template #item.destinations="{ item }">
          <span class="text-body-2">
            {{ item.destinations.map(d => d.id).join(', ') }}
          </span>
        </template>
        <template #item.actions="{ item: row }">
          <template v-if="auth.isAdmin">
            <VBtn
              size="small"
              variant="text"
              @click.stop="openEdit(dataTableItem(row))"
            >
              {{ t('clusters.edit') }}
            </VBtn>
            <VBtn
              size="small"
              variant="text"
              color="error"
              @click.stop="confirmDelete(dataTableItem(row).id)"
            >
              {{ t('clusters.delete') }}
            </VBtn>
          </template>
        </template>
        <template #no-data>
          {{ t('clusters.noData') }}
        </template>
      </VDataTable>
    </VCardText>
  </VCard>

  <TaraPublishWorkflowHelp
    v-if="auth.isAdmin"
    i18n-prefix="clusters.publishWorkflow"
    guide-anchor="#scenario-step-publish"
  />
  <TaraPublishPanel @published="loadClusters" />

  <TaraDialog
    v-model="dialogOpen"
    :max-width="760"
  >
    <VCard>
      <VCardTitle>
        {{ dialogMode === 'create' ? t('clusters.add') : t('clusters.edit') }}
      </VCardTitle>
      <VCardText class="pb-2">
        <VAlert
          v-if="dialogError"
          type="error"
          variant="tonal"
          density="compact"
          class="mb-3"
        >
          {{ dialogError }}
        </VAlert>
        <VForm
          ref="clusterFormRef"
          @submit.prevent="saveCluster"
        >
          <VTextField
            v-model="formId"
            :disabled="dialogMode === 'edit'"
            :rules="dialogMode === 'create' ? resourceId : []"
            :maxlength="TARA_LIMITS.resourceId"
            class="mb-2"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('clusters.clusterId')"
                hint-key="clusters.fieldHints.clusterId"
              />
            </template>
          </VTextField>
          <VRow
            dense
            class="mb-1"
          >
            <VCol
              cols="12"
              md="8"
            >
              <VSelect
                v-model="formPolicy"
                :items="policyOptions"
              >
                <template #label>
                  <TaraFieldLabel
                    :label="t('clusters.policy')"
                    hint-key="clusters.fieldHints.policy"
                  />
                </template>
              </VSelect>
            </VCol>
            <VCol
              cols="12"
              md="4"
              class="d-flex align-center"
            >
              <VSwitch
                v-model="formSessionAffinity"
                density="compact"
                hide-details
                color="primary"
                class="ms-md-2"
              >
                <template #label>
                  <span class="text-body-2 d-inline-flex align-center gap-1">
                    {{ t('clusters.sessionAffinity') }}
                    <TaraFieldHelp hint-key="clusters.fieldHints.sessionAffinity" />
                  </span>
                </template>
              </VSwitch>
            </VCol>
          </VRow>
          <TaraClusterPolicyHelp
            :policy="formPolicy"
            class="mb-3"
          />
          <div class="d-flex align-center flex-wrap gap-2 mb-1">
            <p class="text-subtitle-2 mb-0">
              {{ t('clusters.destinations') }}
            </p>
            <TaraFieldHelp hint-key="clusters.fieldHints.destId" />
          </div>
          <p class="text-caption text-medium-emphasis mb-2">
            {{ t('clusters.addressHint') }}
          </p>
          <div
            v-for="(dest, index) in formDestinations"
            :key="dest._uid"
            class="cluster-dest-row mb-2"
          >
            <div
              v-if="!dest.editing"
              class="d-flex align-center gap-2 pa-2 rounded border cluster-dest-summary"
            >
              <span class="font-weight-medium text-truncate cluster-dest-id">{{ dest.id || '—' }}</span>
              <span class="text-truncate text-medium-emphasis flex-grow-1 cluster-dest-addr">{{ dest.address || '—' }}</span>
              <span class="text-caption shrink-0">{{ dest.weight }}%</span>
              <VChip
                v-if="!dest.enabled"
                size="x-small"
                variant="tonal"
              >
                off
              </VChip>
              <VChip
                v-if="dest.draining"
                size="x-small"
                color="warning"
                variant="tonal"
              >
                drain
              </VChip>
              <div class="d-flex shrink-0 gap-0">
                <VBtn
                  size="x-small"
                  variant="text"
                  :aria-label="t('clusters.editDestination')"
                  @click="openDestEdit(index)"
                >
                  {{ t('clusters.edit') }}
                </VBtn>
                <VBtn
                  size="x-small"
                  variant="text"
                  color="error"
                  :aria-label="t('clusters.removeDestination')"
                  :disabled="formDestinations.length <= 1"
                  @click="requestRemoveDestination(index)"
                >
                  {{ t('clusters.delete') }}
                </VBtn>
              </div>
            </div>
            <VCard
              v-else
              variant="outlined"
              class="pa-2"
            >
              <VRow
                dense
                align="start"
              >
                <VCol
                  cols="12"
                  sm="3"
                >
                  <VTextField
                    v-model="dest.id"
                    density="compact"
                    :rules="resourceId"
                    :maxlength="TARA_LIMITS.resourceId"
                    hide-details="auto"
                  >
                    <template #label>
                      <TaraFieldLabel
                        :label="t('clusters.destId')"
                        hint-key="clusters.fieldHints.destId"
                      />
                    </template>
                  </VTextField>
                </VCol>
                <VCol
                  cols="12"
                  sm="5"
                >
                  <VTextField
                    v-model="dest.address"
                    :placeholder="t('clusters.addressPlaceholder')"
                    density="compact"
                    :rules="absoluteHttpUrl"
                    :maxlength="TARA_LIMITS.destinationAddress"
                    hide-details="auto"
                  >
                    <template #label>
                      <TaraFieldLabel
                        :label="t('clusters.address')"
                        hint-key="clusters.fieldHints.address"
                      />
                    </template>
                  </VTextField>
                </VCol>
                <VCol
                  cols="4"
                  sm="1"
                >
                  <VTextField
                    v-model.number="dest.weight"
                    type="number"
                    density="compact"
                    :rules="destinationWeight"
                    hide-details="auto"
                    :min="TARA_LIMITS.weightMin"
                    :max="TARA_LIMITS.weightMax"
                  >
                    <template #label>
                      <TaraFieldLabel
                        :label="t('clusters.weight')"
                        hint-key="clusters.fieldHints.weight"
                      />
                    </template>
                  </VTextField>
                </VCol>
                <VCol
                  cols="8"
                  sm="3"
                  class="d-flex align-center justify-end flex-wrap gap-1 pt-sm-2"
                >
                  <div
                    class="d-inline-flex align-center gap-1"
                    :title="t('clusters.enabled')"
                  >
                    <span class="text-caption">On</span>
                    <VSwitch
                      v-model="dest.enabled"
                      density="compact"
                      hide-details
                      color="primary"
                    />
                  </div>
                  <div
                    class="d-inline-flex align-center gap-1"
                    :title="t('clusters.draining')"
                  >
                    <span class="text-caption">Drain</span>
                    <VSwitch
                      v-model="dest.draining"
                      density="compact"
                      hide-details
                      color="warning"
                    />
                  </div>
                  <VBtn
                    size="x-small"
                    variant="text"
                    color="error"
                    :disabled="formDestinations.length <= 1"
                    @click="requestRemoveDestination(index)"
                  >
                    {{ t('clusters.delete') }}
                  </VBtn>
                </VCol>
              </VRow>
            </VCard>
          </div>
          <TaraBtnTonal @click="addDestinationRow">
            {{ t('clusters.addDestination') }}
          </TaraBtnTonal>
        </VForm>
      </VCardText>
      <TaraDialogActions>
        <TaraBtnCancel :disabled="saving" @click="dialogOpen = false">
          {{ t('clusters.cancel') }}
        </TaraBtnCancel>
        <TaraBtnSave
          :loading="saving"
          @click="saveCluster"
        >
          {{ t('clusters.save') }}
        </TaraBtnSave>
      </TaraDialogActions>
    </VCard>
  </TaraDialog>

  <TaraDialog
    v-model="destDeleteOpen"
    :max-width="400"
    :adaptive-fullscreen="false"
  >
    <VCard>
      <VCardTitle>{{ t('clusters.removeDestination') }}</VCardTitle>
      <VCardText>
        {{ t('clusters.deleteDestinationConfirm', { id: destPendingDelete?.id ?? '' }) }}
      </VCardText>
      <TaraDialogActions>
        <TaraBtnCancel @click="destDeleteOpen = false">
          {{ t('clusters.cancel') }}
        </TaraBtnCancel>
        <TaraBtnDanger @click="confirmRemoveDestination">
          {{ t('clusters.delete') }}
        </TaraBtnDanger>
      </TaraDialogActions>
    </VCard>
  </TaraDialog>

  <TaraDialog
    v-model="deleteDialog"
    :max-width="420"
    :adaptive-fullscreen="false"
  >
    <VCard>
      <VCardTitle>{{ t('clusters.deleteConfirmTitle') }}</VCardTitle>
      <VCardText>
        <VAlert
          v-if="deleteError"
          type="error"
          variant="tonal"
          density="compact"
          class="mb-3"
        >
          {{ deleteError }}
        </VAlert>
        {{ t('clusters.deleteConfirmBody', { id: clusterToDelete }) }}
      </VCardText>
      <TaraDialogActions>
        <TaraBtnCancel @click="deleteDialog = false">
          {{ t('clusters.cancel') }}
        </TaraBtnCancel>
        <TaraBtnDanger
          :loading="deleting"
          @click="deleteCluster"
        >
          {{ t('clusters.delete') }}
        </TaraBtnDanger>
      </TaraDialogActions>
    </VCard>
  </TaraDialog>
</template>

<style scoped>
.cluster-dest-summary {
  border-color: rgba(var(--v-border-color), var(--v-border-opacity));
}
.cluster-dest-id {
  max-width: 6.5rem;
}
.cluster-dest-addr {
  min-width: 0;
}
</style>