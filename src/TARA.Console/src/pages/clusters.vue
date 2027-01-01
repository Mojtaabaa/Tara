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
const router = useRouter()
const {
  resourceId,
  absoluteHttpUrl,
  destinationWeight,
  maxLength,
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

interface RouteRow {
  id: string
  clusterId: string
  matchPath: string
  matchHosts: string[]
  order: number
  pathRemovePrefix?: string | null
}

interface SingleRouteNotice {
  type: 'success' | 'warning'
  kind: 'created' | 'existing'
  routeId: string
}

const SINGLE_ROUTE_PATH = '/{**catch-all}'
const SINGLE_ROUTE_ORDER = 10000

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

const singleRouteDialogOpen = ref(false)
const singleRouteFormRef = ref<VForm | null>(null)
const singleRouteClusterId = ref('')
const singleRouteId = ref('')
const singleRouteHosts = ref('')
const singleRouteError = ref<string | null>(null)
const singleRouteSaving = ref(false)
const singleRouteChecking = ref(false)
const singleRouteCheckingCluster = ref<string | null>(null)
const singleRouteConflictRoutes = ref<RouteRow[]>([])
const singleRouteNotice = ref<SingleRouteNotice | null>(null)
const singleRoutePromptOpen = ref(false)
const singleRoutePromptClusterId = ref('')

const headers = computed(() => ([
  { title: 'ID', key: 'id' },
  { title: t('clusters.policy'), key: 'policy' },
  { title: t('clusters.destinations'), key: 'destinations' },
  { title: '', key: 'actions', sortable: false, width: 270 },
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

function isCatchAllPath(path: string) {
  return String(path ?? '').trim().toLowerCase() === SINGLE_ROUTE_PATH
}

function parseSingleRouteHosts(value: string): string[] | null {
  const parts = value
    .split(/[,;\n]/u)
    .map(s => s.trim())
    .filter(Boolean)
  return parts.length > 0 ? parts : null
}

function nextSingleRouteId(clusterId: string, existingRouteIds: string[]) {
  const base = `route-${clusterId}`.replace(/[^A-Za-z0-9._-]/g, '-')
  const taken = new Set(existingRouteIds.map(id => id.toLowerCase()))
  const build = (index: number) => {
    const suffix = index === 1 ? '' : `-${index}`
    return `${base.slice(0, Math.max(1, 64 - suffix.length))}${suffix}`
  }
  let index = 1
  let candidate = build(index)
  while (taken.has(candidate.toLowerCase()))
    candidate = build(++index)
  return candidate
}

const singleRouteConflictSummary = computed(() =>
  singleRouteConflictRoutes.value.map(route => route.id).join(', '),
)

const singleRouteNoticeText = computed(() => {
  if (!singleRouteNotice.value)
    return ''
  if (singleRouteNotice.value.kind === 'existing') {
    return t('routes.singleRouteExistingSameCluster', {
      routeId: singleRouteNotice.value.routeId,
    })
  }
  return t('routes.singleRouteCreated', {
    routeId: singleRouteNotice.value.routeId,
  })
})

async function prepareSingleRoute(clusterId: string) {
  if (!auth.isAdmin || !clusterId)
    return
  if (!environmentId.value) {
    error.value = t('clusters.noEnvironment')
    return
  }

  singleRouteChecking.value = true
  singleRouteCheckingCluster.value = clusterId
  error.value = null
  singleRouteNotice.value = null
  try {
    const routes = await $api<RouteRow[]>(
      `/environments/${environmentId.value}/routes`,
    )
    const allRoutes = routes ?? []
    const existing = allRoutes.find(route =>
      route.clusterId === clusterId && isCatchAllPath(route.matchPath),
    )
    if (existing) {
      singleRouteNotice.value = {
        type: 'warning',
        kind: 'existing',
        routeId: existing.id,
      }
      return
    }

    singleRouteClusterId.value = clusterId
    singleRouteId.value = nextSingleRouteId(clusterId, allRoutes.map(route => route.id))
    singleRouteHosts.value = ''
    singleRouteConflictRoutes.value = allRoutes.filter(route =>
      route.clusterId !== clusterId && isCatchAllPath(route.matchPath),
    )
    singleRouteError.value = null
    singleRouteDialogOpen.value = true
  }
  catch (e) {
    error.value = parseApiError(e)
  }
  finally {
    singleRouteChecking.value = false
    singleRouteCheckingCluster.value = null
  }
}

async function createSingleRouteFromPrompt() {
  const clusterId = singleRoutePromptClusterId.value
  singleRoutePromptOpen.value = false
  if (clusterId)
    await prepareSingleRoute(clusterId)
}

async function saveSingleRoute() {
  if (!auth.isAdmin || !environmentId.value || singleRouteSaving.value)
    return
  if (!(await validateForm(singleRouteFormRef.value))) {
    singleRouteError.value = t('validation.formInvalid')
    return
  }

  singleRouteError.value = null
  singleRouteSaving.value = true
  const routeId = singleRouteId.value.trim()
  try {
    await $api(`/environments/${environmentId.value}/routes`, {
      method: 'POST',
      body: {
        id: routeId,
        clusterId: singleRouteClusterId.value,
        matchPath: SINGLE_ROUTE_PATH,
        matchHosts: parseSingleRouteHosts(singleRouteHosts.value),
        order: SINGLE_ROUTE_ORDER,
        pathRemovePrefix: null,
      },
    })
    singleRouteDialogOpen.value = false
    singleRouteNotice.value = {
      type: 'success',
      kind: 'created',
      routeId,
    }
  }
  catch (e) {
    singleRouteError.value = parseApiError(e)
  }
  finally {
    singleRouteSaving.value = false
  }
}

function destinationSummary(item: unknown) {
  const cluster = item as ClusterDto
  return (cluster.destinations ?? []).map(d => d.id).join(', ')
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
  let createdClusterId: string | null = null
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
      createdClusterId = formId.value.trim()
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
    if (createdClusterId) {
      singleRoutePromptClusterId.value = createdClusterId
      singleRoutePromptOpen.value = true
    }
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

watch(singleRouteDialogOpen, open => {
  if (open)
    nextTick(() => singleRouteFormRef.value?.resetValidation())
})
</script>

<template>
  <TaraEnvironmentBar />
  <TaraConsoleHelp
    :guide-anchor="auth.isAdmin ? '#scenario-step-clusters' : '#scenario-viewer-menu'"
    :text-key="auth.isAdmin ? 'consoleHelp.clusters' : 'consoleHelp.clustersViewer'"
  />
  <VAlert
    v-if="singleRouteNotice"
    :type="singleRouteNotice.type"
    variant="tonal"
    density="compact"
    class="mb-4"
    closable
    @click:close="singleRouteNotice = null"
  >
    <div class="d-flex flex-wrap align-center justify-space-between gap-2">
      <span>{{ singleRouteNoticeText }}</span>
      <TaraActionButton
        variant="tonal"
        size="small"
        no-icon
        @click="router.push('/routes')"
      >
        {{ t('routes.goToRoutes') }}
      </TaraActionButton>
    </div>
  </VAlert>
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
      <div class="d-flex flex-wrap gap-2">
        <TaraActionButton
          v-if="auth.isAdmin"
          action="create"
          @click="openCreate"
        >
          {{ t('clusters.add') }}
        </TaraActionButton>
        <TaraActionButton
          action="refresh"
          :loading="loading"
          @click="loadClusters"
        >
          {{ t('clusters.refresh') }}
        </TaraActionButton>
      </div>
    </VCardTitle>
    <VCardText>
      <TaraErrorState
        v-if="error"
        :message="error"
        compact
        class="mb-4"
        @retry="loadClusters"
      />
      <TaraDataTable
        :headers="headers"
        :items="clusters"
        :loading="loading"
        :mobile="tableMobile"
        item-value="id"
        class="text-no-wrap"
        :empty-title="t('clusters.noData')"
        empty-icon="ri-server-line"
      >
        <template #item.destinations="{ item }">
          <span class="text-body-2">
            {{ destinationSummary(item) }}
          </span>
        </template>
        <template #item.actions="{ item: row }">
          <div class="d-flex flex-wrap justify-end gap-1">
            <TaraActionButton
              v-if="auth.isAdmin"
              variant="text"
              size="small"
              no-icon
              :loading="singleRouteChecking && singleRouteCheckingCluster === dataTableItem(row).id"
              :disabled="singleRouteChecking"
              @click.stop="prepareSingleRoute(dataTableItem(row).id)"
            >
              {{ t('clusters.createSingleRoute') }}
            </TaraActionButton>
            <TaraActionButton
              v-if="auth.isAdmin"
              action="edit"
              variant="text"
              size="small"
              no-icon
              @click.stop="openEdit(dataTableItem(row))"
            >
              {{ t('clusters.edit') }}
            </TaraActionButton>
            <TaraActionButton
              v-if="auth.isAdmin"
              action="delete"
              variant="text"
              color="error"
              size="small"
              no-icon
              @click.stop="confirmDelete(dataTableItem(row).id)"
            >
              {{ t('clusters.delete') }}
            </TaraActionButton>
          </div>
        </template>
      </TaraDataTable>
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
              class="pa-3"
            >
              <VRow
                dense
                align="start"
              >
                <VCol
                  cols="12"
                  sm="4"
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
                  sm="8"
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
              </VRow>
              <VRow
                dense
                align="center"
                class="mt-1"
              >
                <VCol
                  cols="12"
                  sm="3"
                >
                  <VTextField
                    v-model.number="dest.weight"
                    type="number"
                    density="compact"
                    :rules="destinationWeight"
                    hide-details="auto"
                    :min="TARA_LIMITS.weightMin"
                    :max="TARA_LIMITS.weightMax"
                    suffix="%"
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
                  cols="12"
                  sm="9"
                  class="d-flex align-center justify-sm-end flex-wrap gap-3"
                >
                  <div
                    class="d-inline-flex align-center gap-2"
                    :title="t('clusters.enabled')"
                  >
                    <span class="text-caption text-no-wrap">{{ t('clusters.enabled') }}</span>
                    <VSwitch
                      v-model="dest.enabled"
                      density="compact"
                      hide-details
                      color="primary"
                      :aria-label="t('clusters.enabled')"
                    />
                  </div>
                  <div
                    class="d-inline-flex align-center gap-2"
                    :title="t('clusters.draining')"
                  >
                    <span class="text-caption text-no-wrap">{{ t('clusters.draining') }}</span>
                    <VSwitch
                      v-model="dest.draining"
                      density="compact"
                      hide-details
                      color="warning"
                      :aria-label="t('clusters.draining')"
                    />
                  </div>
                  <VBtn
                    size="small"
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
    v-model="singleRoutePromptOpen"
    :max-width="460"
    :adaptive-fullscreen="false"
  >
    <VCard>
      <VCardTitle>{{ t('clusters.singleRoutePromptTitle') }}</VCardTitle>
      <VCardText>
        {{ t('clusters.singleRoutePromptBody', { clusterId: singleRoutePromptClusterId }) }}
      </VCardText>
      <TaraDialogActions>
        <TaraBtnCancel @click="singleRoutePromptOpen = false">
          {{ t('clusters.singleRoutePromptNo') }}
        </TaraBtnCancel>
        <TaraBtnSave @click="createSingleRouteFromPrompt">
          {{ t('clusters.createSingleRoute') }}
        </TaraBtnSave>
      </TaraDialogActions>
    </VCard>
  </TaraDialog>

  <TaraDialog
    v-model="singleRouteDialogOpen"
    :max-width="560"
    :persistent="singleRouteSaving"
  >
    <VCard>
      <VCardTitle>
        {{ t('routes.singleRouteTitle', { clusterId: singleRouteClusterId }) }}
      </VCardTitle>
      <VCardText class="pb-2">
        <VAlert
          v-if="singleRouteError"
          type="error"
          variant="tonal"
          density="compact"
          class="mb-3"
        >
          {{ singleRouteError }}
        </VAlert>
        <p class="text-body-2 text-medium-emphasis mb-3">
          {{ t('routes.singleRouteHint', { path: SINGLE_ROUTE_PATH }) }}
        </p>
        <VAlert
          v-if="singleRouteConflictRoutes.length"
          type="warning"
          variant="tonal"
          density="compact"
          class="mb-3"
        >
          {{ t('routes.singleRouteConflictWarning', { routes: singleRouteConflictSummary }) }}
        </VAlert>
        <VForm
          ref="singleRouteFormRef"
          @submit.prevent="saveSingleRoute"
        >
          <VTextField
            v-model="singleRouteId"
            :rules="resourceId"
            :maxlength="TARA_LIMITS.resourceId"
            class="mb-3"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('routes.routeId')"
                hint-key="routes.fieldHints.routeId"
              />
            </template>
          </VTextField>
          <VTextField
            v-model="singleRouteHosts"
            :hint="t('routes.singleRouteHostHint')"
            persistent-hint
            :rules="[maxLength(TARA_LIMITS.matchPath)]"
            :maxlength="TARA_LIMITS.matchPath"
            class="mb-3"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('routes.matchHosts')"
                hint-key="routes.fieldHints.matchHosts"
              />
            </template>
          </VTextField>
          <div class="single-route-summary rounded border pa-3 text-body-2">
            <div>
              <span class="text-medium-emphasis">{{ t('routes.cluster') }}:</span>
              <code>{{ singleRouteClusterId }}</code>
            </div>
            <div>
              <span class="text-medium-emphasis">{{ t('routes.matchPath') }}:</span>
              <code>{{ SINGLE_ROUTE_PATH }}</code>
            </div>
            <div>
              <span class="text-medium-emphasis">{{ t('routes.order') }}:</span>
              <code>{{ SINGLE_ROUTE_ORDER }}</code>
            </div>
            <div>
              <span class="text-medium-emphasis">{{ t('routes.pathRemovePrefix') }}:</span>
              {{ t('routes.singleRouteNoPrefix') }}
            </div>
          </div>
        </VForm>
      </VCardText>
      <TaraDialogActions>
        <TaraBtnCancel
          :disabled="singleRouteSaving"
          @click="singleRouteDialogOpen = false"
        >
          {{ t('clusters.cancel') }}
        </TaraBtnCancel>
        <TaraBtnSave
          :loading="singleRouteSaving"
          @click="saveSingleRoute"
        >
          {{ t('routes.singleRouteCreate') }}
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
.single-route-summary {
  display: grid;
  gap: 4px;
  border-color: rgba(var(--v-border-color), var(--v-border-opacity));
}
</style>