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
  required,
  maxLength,
  integerBetween,
  validateForm,
  TARA_LIMITS,
} = useTaraFieldRules()
const routeFormRef = ref<VForm | null>(null)
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()
const { mobile: tableMobile } = useTaraResponsiveTable()

interface RouteRow {
  id: string
  clusterId: string
  matchPath: string
  matchHosts: string[]
  order: number
  pathRemovePrefix?: string | null
}

interface ClusterRef {
  id: string
}

const routes = ref<RouteRow[]>([])
const clusters = ref<ClusterRef[]>([])
const loading = ref(false)
const saving = ref(false)
const error = ref<string | null>(null)
const usingSandboxFallback = ref(false)

const dialogOpen = ref(false)
const dialogMode = ref<'create' | 'edit'>('create')
const formId = ref('')
const formClusterId = ref('')
const formMatchPath = ref('/{**catch-all}')
const formHosts = ref('')
const formOrder = ref(0)
const formPathPrefix = ref('')

const deleteDialog = ref(false)
const routeToDelete = ref<string | null>(null)
const deleting = ref(false)
const deleteError = ref<string | null>(null)

const headers = computed(() => ([
  { title: 'ID', key: 'id' },
  { title: t('routes.cluster'), key: 'clusterId' },
  { title: t('routes.matchPath'), key: 'matchPath' },
  { title: t('routes.matchHosts'), key: 'matchHosts' },
  { title: t('routes.order'), key: 'order', width: 90 },
  { title: '', key: 'actions', sortable: false, width: 120 },
]))

function parseHostsField(value: string): string[] | null {
  const parts = value
    .split(/[,;\n]/u)
    .map(s => s.trim())
    .filter(Boolean)
  return parts.length > 0 ? parts : null
}

function hostsDisplay(hosts: string[]) {
  return hosts?.length ? hosts.join(', ') : '—'
}

function resetForm() {
  formId.value = 'app'
  formClusterId.value = clusters.value[0]?.id ?? ''
  formMatchPath.value = '/{**catch-all}'
  formHosts.value = ''
  formOrder.value = 0
  formPathPrefix.value = ''
}

function openCreate() {
  dialogMode.value = 'create'
  resetForm()
  dialogOpen.value = true
}

function openEdit(route: RouteRow) {
  dialogMode.value = 'edit'
  formId.value = route.id
  formClusterId.value = route.clusterId
  formMatchPath.value = route.matchPath
  formHosts.value = route.matchHosts.join(', ')
  formOrder.value = route.order
  formPathPrefix.value = route.pathRemovePrefix ?? ''
  dialogOpen.value = true
}

async function loadClusters() {
  if (!environmentId.value)
    return
  clusters.value = await $api<ClusterRef[]>(`/environments/${environmentId.value}/clusters`)
}

async function loadRoutes() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    await loadClusters()
    routes.value = await $api<RouteRow[]>(`/environments/${environmentId.value}/routes`)
    usingSandboxFallback.value = routes.value.length === 0
  }
  catch (e) {
    error.value = parseApiError(e)
  }
  finally {
    loading.value = false
  }
}

async function saveRoute() {
  if (!auth.isAdmin || !environmentId.value)
    return
  if (!(await validateForm(routeFormRef.value))) {
    error.value = t('validation.formInvalid')
    return
  }
  saving.value = true
  error.value = null
  const hosts = parseHostsField(formHosts.value)
  const body = {
    clusterId: formClusterId.value,
    matchPath: formMatchPath.value,
    matchHosts: hosts,
    order: formOrder.value,
    pathRemovePrefix: formPathPrefix.value.trim() || null,
  }
  try {
    if (dialogMode.value === 'create') {
      await $api(`/environments/${environmentId.value}/routes`, {
        method: 'POST',
        body: { id: formId.value.trim(), ...body },
      })
    }
    else {
      await $api(
        `/environments/${environmentId.value}/routes/${encodeURIComponent(formId.value)}`,
        { method: 'PUT', body },
      )
    }
    dialogOpen.value = false
    await loadRoutes()
  }
  catch (e) {
    error.value = parseApiError(e)
  }
  finally {
    saving.value = false
  }
}

function confirmDelete(routeId: string) {
  routeToDelete.value = routeId
  deleteError.value = null
  deleteDialog.value = true
}

async function deleteRoute() {
  if (!auth.isAdmin || !routeToDelete.value || !environmentId.value)
    return
  deleting.value = true
  try {
    await $api(
      `/environments/${environmentId.value}/routes/${encodeURIComponent(routeToDelete.value)}`,
      { method: 'DELETE' },
    )
    deleteDialog.value = false
    routeToDelete.value = null
    await loadRoutes()
  }
  catch (e) {
    deleteError.value = parseApiError(e)
  }
  finally {
    deleting.value = false
  }
}

whenReady(loadRoutes)
watchEnvironment(loadRoutes)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraConsoleHelp
    :guide-anchor="auth.isAdmin ? '#scenario-step-routes' : '#scenario-viewer-menu'"
    :text-key="auth.isAdmin ? 'consoleHelp.routes' : 'consoleHelp.routesViewer'"
  />
  <VCard :loading="loading">
    <VCardTitle class="d-flex align-center justify-space-between flex-wrap gap-3">
      <span>{{ t('routes.title') }}</span>
      <div class="d-flex flex-wrap gap-2">
        <TaraActionButton
          v-if="auth.isAdmin"
          action="create"
          @click="openCreate"
        >
          {{ t('routes.add') }}
        </TaraActionButton>
        <TaraActionButton
          action="refresh"
          :loading="loading"
          @click="loadRoutes"
        >
          {{ t('clusters.refresh') }}
        </TaraActionButton>
      </div>
    </VCardTitle>
    <VCardText>
      <VAlert
        v-if="usingSandboxFallback"
        type="info"
        variant="tonal"
        density="compact"
        class="mb-4"
      >
        {{ t('routes.sandboxFallback') }}
      </VAlert>
      <TaraErrorState
        v-if="error"
        :message="error"
        compact
        class="mb-4"
        @retry="loadRoutes"
      />
      <VDataTable
        v-if="routes.length"
        :headers="headers"
        :items="routes"
        :loading="loading"
        :mobile="tableMobile"
        item-value="id"
        density="comfortable"
      >
        <template #item.matchHosts="{ item }">
          {{ hostsDisplay(item.matchHosts) }}
        </template>
        <template #item.actions="{ item: row }">
          <div
            v-if="auth.isAdmin"
            class="d-flex flex-wrap justify-end gap-1"
          >
            <TaraActionButton
              action="edit"
              variant="text"
              size="small"
              no-icon
              @click.stop="openEdit(dataTableItem(row))"
            >
              {{ t('clusters.edit') }}
            </TaraActionButton>
            <TaraActionButton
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
      </VDataTable>
      <TaraEmptyState
        v-else
        icon="ri-route-line"
        :title="t('routes.none')"
        :description="t('routes.emptyHint')"
      >
        <template
          v-if="auth.isAdmin"
          #action
        >
          <TaraActionButton
            action="create"
            @click="openCreate"
          >
            {{ t('routes.add') }}
          </TaraActionButton>
          <TaraActionButton
            variant="text"
            no-icon
            :to="{ name: 'clusters' }"
          >
            {{ t('routes.goClusters') }}
          </TaraActionButton>
        </template>
      </TaraEmptyState>
    </VCardText>
  </VCard>

  <TaraPublishPanel
    compact
    @published="loadRoutes"
  />

  <TaraDialog
    v-model="dialogOpen"
    :max-width="560"
    :persistent="saving"
  >
    <VCard>
      <VCardTitle>
        {{ dialogMode === 'create' ? t('routes.add') : t('routes.edit') }}
      </VCardTitle>
      <VCardText class="pb-2">
        <VForm
          ref="routeFormRef"
          @submit.prevent="saveRoute"
        >
          <VTextField
            v-if="dialogMode === 'create'"
            v-model="formId"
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
          <VSelect
            v-model="formClusterId"
            :items="clusters"
            item-title="id"
            item-value="id"
            :rules="[required]"
            class="mb-3"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('routes.cluster')"
                hint-key="routes.fieldHints.cluster"
              />
            </template>
          </VSelect>
          <VTextField
            v-model="formMatchPath"
            hint="/lms/{**catch-all}"
            persistent-hint
            :rules="[required, maxLength(TARA_LIMITS.matchPath)]"
            :maxlength="TARA_LIMITS.matchPath"
            class="mb-3"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('routes.matchPath')"
                hint-key="routes.fieldHints.matchPath"
              />
            </template>
          </VTextField>
          <VTextField
            v-model="formHosts"
            :hint="t('routes.hostsHint')"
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
          <VTextField
            v-model.number="formOrder"
            type="number"
            :rules="integerBetween(TARA_LIMITS.routeOrderMin, TARA_LIMITS.routeOrderMax)"
            class="mb-3"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('routes.order')"
                hint-key="routes.fieldHints.order"
              />
            </template>
          </VTextField>
          <VTextField
            v-model="formPathPrefix"
            hint="/service-b"
            persistent-hint
            :rules="[maxLength(TARA_LIMITS.pathRemovePrefix)]"
            :maxlength="TARA_LIMITS.pathRemovePrefix"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('routes.pathRemovePrefix')"
                hint-key="routes.fieldHints.pathRemovePrefix"
              />
            </template>
          </VTextField>
        </VForm>
      </VCardText>
      <TaraDialogActions>
        <TaraBtnCancel :disabled="saving" @click="dialogOpen = false">
          {{ t('clusters.cancel') }}
        </TaraBtnCancel>
        <TaraBtnSave
          :loading="saving"
          @click="saveRoute"
        >
          {{ t('clusters.save') }}
        </TaraBtnSave>
      </TaraDialogActions>
    </VCard>
  </TaraDialog>

  <TaraDialog
    v-model="deleteDialog"
    :max-width="420"
    :adaptive-fullscreen="false"
  >
    <VCard>
      <VCardTitle>{{ t('routes.deleteTitle') }}</VCardTitle>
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
        {{ t('routes.deleteBody', { id: routeToDelete }) }}
      </VCardText>
      <TaraDialogActions>
        <TaraBtnCancel @click="deleteDialog = false">
          {{ t('clusters.cancel') }}
        </TaraBtnCancel>
        <TaraBtnDanger
          :loading="deleting"
          @click="deleteRoute"
        >
          {{ t('clusters.delete') }}
        </TaraBtnDanger>
      </TaraDialogActions>
    </VCard>
  </TaraDialog>
</template>