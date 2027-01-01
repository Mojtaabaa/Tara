<script setup lang="ts">
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

const { t } = useI18n()
const linkCaps = useLinkCapabilitiesStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

interface CategoryDto { id: string; name: string; description?: string | null; sortOrder: number; isActive: boolean; linkCount: number }

const items = ref<CategoryDto[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
const busy = ref(false)
const dialogOpen = ref(false)
const editingId = ref<string | null>(null)
const deleteOpen = ref(false)
const deleteTarget = ref<CategoryDto | null>(null)
const form = reactive({ name: '', description: '', sortOrder: 0, isActive: true })

const headers = computed(() => [
  { title: t('links.categories.name'), key: 'name' },
  { title: t('links.form.description'), key: 'description' },
  { title: t('links.domains.links'), key: 'linkCount', align: 'end' as const },
  { title: t('links.categories.active'), key: 'isActive' },
  { title: '', key: 'actions', sortable: false, align: 'end' as const },
])

async function load() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled)
      return
    items.value = await $api<CategoryDto[]>(`/environments/${environmentId.value}/link-categories`)
  }
  catch (e) { error.value = parseApiError(e) }
  finally { loading.value = false }
}

function openCreate() {
  editingId.value = null
  Object.assign(form, { name: '', description: '', sortOrder: 0, isActive: true })
  dialogOpen.value = true
}

function openEdit(item: CategoryDto) {
  editingId.value = item.id
  Object.assign(form, { name: item.name, description: item.description ?? '', sortOrder: item.sortOrder, isActive: item.isActive })
  dialogOpen.value = true
}

async function save() {
  if (!environmentId.value || busy.value)
    return
  if (!form.name.trim()) {
    error.value = t('validation.required')
    return
  }
  busy.value = true
  error.value = null
  try {
    const body = { name: form.name.trim(), description: form.description.trim() || null, sortOrder: Number(form.sortOrder), isActive: form.isActive }
    if (editingId.value)
      await $api(`/environments/${environmentId.value}/link-categories/${editingId.value}`, { method: 'PUT', body })
    else
      await $api(`/environments/${environmentId.value}/link-categories`, { method: 'POST', body })
    dialogOpen.value = false
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

function askRemove(item: CategoryDto) {
  deleteTarget.value = item
  deleteOpen.value = true
}

async function confirmRemove() {
  if (!environmentId.value || busy.value || !deleteTarget.value)
    return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-categories/${deleteTarget.value.id}`, { method: 'DELETE' })
    deleteOpen.value = false
    deleteTarget.value = null
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

watch(environmentId, load)
whenReady(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.menu.categories')" :subtitle="t('links.categories.subtitle')" :loading="loading">
    <template #actions>
      <TaraActionButton action="refresh" :loading="loading" @click="load">{{ t('links.common.refresh') }}</TaraActionButton>
      <TaraActionButton v-if="linkCaps.can('links.update')" action="create" data-testid="category-add" @click="openCreate">{{ t('links.common.create') }}</TaraActionButton>
    </template>
    <TaraErrorState v-if="error" :message="error" compact class="mb-3" @retry="load" />
    <TaraDataTable
      :headers="headers"
      :items="items"
      :loading="loading"
      :mobile="false"
      item-value="id"
      :items-per-page="-1"
      hide-default-footer
      :empty-title="t('links.common.empty')"
      empty-icon="ri-price-tag-2-line"
    >
      <template #item.description="{ item }">
        <span>{{ dataTableItem(item).description || '—' }}</span>
      </template>
      <template #item.linkCount="{ item }">
        <div class="text-end">{{ dataTableItem(item).linkCount }}</div>
      </template>
      <template #item.isActive="{ item }">
        <TaraStatusBadge
          :status="dataTableItem(item).isActive ? 'Enabled' : 'Disabled'"
          :label="dataTableItem(item).isActive ? t('links.common.yes') : t('links.common.no')"
        />
      </template>
      <template #item.actions="{ item }">
        <div class="d-flex justify-end gap-1">
          <TaraActionButton
            v-if="linkCaps.can('links.update')"
            action="edit"
            variant="text"
            size="small"
            no-icon
            @click="openEdit(dataTableItem(item))"
          >
            {{ t('links.common.edit') }}
          </TaraActionButton>
          <TaraActionButton
            v-if="linkCaps.can('links.delete')"
            action="delete"
            variant="text"
            color="error"
            size="small"
            no-icon
            @click="askRemove(dataTableItem(item))"
          >
            {{ t('links.common.delete') }}
          </TaraActionButton>
        </div>
      </template>
    </TaraDataTable>
  </TaraPageCard>

  <TaraDialog
    v-model="dialogOpen"
    :title="editingId ? t('links.common.edit') : t('links.common.create')"
    :max-width="480"
    :persistent="busy"
    type="form"
  >
    <VForm @submit.prevent="save">
      <VTextField v-model="form.name" :label="t('links.categories.name')" data-testid="category-name" />
      <VTextField v-model="form.description" :label="t('links.form.description')" class="mt-2" />
      <VTextField v-model.number="form.sortOrder" type="number" :label="t('links.categories.sortOrder')" class="mt-2" />
      <VSwitch v-model="form.isActive" :label="t('links.categories.active')" class="mt-2" />
    </VForm>
    <template #actions>
      <TaraActionButton action="cancel" :disabled="busy" @click="dialogOpen = false">{{ t('links.common.cancel') }}</TaraActionButton>
      <TaraActionButton action="save" :loading="busy" data-testid="category-save" @click="save">{{ t('links.common.save') }}</TaraActionButton>
    </template>
  </TaraDialog>

  <TaraConfirmDialog
    v-model="deleteOpen"
    :title="t('links.common.delete')"
    :message="t('links.common.confirmDelete')"
    :entity-name="deleteTarget?.name"
    action="delete"
    :loading="busy"
    @confirm="confirmRemove"
  />
</template>
