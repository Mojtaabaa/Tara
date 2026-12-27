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
const form = reactive({ name: '', description: '', sortOrder: 0, isActive: true })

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

async function remove(item: CategoryDto) {
  if (!environmentId.value || busy.value || !globalThis.confirm(t('links.common.confirmDelete')))
    return
  busy.value = true
  try {
    await $api(`/environments/${environmentId.value}/link-categories/${item.id}`, { method: 'DELETE' })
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
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.common.refresh') }}</VBtn>
      <VBtn v-if="linkCaps.can('links.update')" color="primary" prepend-icon="ri-add-line" data-testid="category-add" @click="openCreate">{{ t('links.common.create') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VTable density="compact">
      <thead><tr><th>{{ t('links.categories.name') }}</th><th>{{ t('links.form.description') }}</th><th class="text-end">{{ t('links.domains.links') }}</th><th>{{ t('links.categories.active') }}</th><th /></tr></thead>
      <tbody>
        <tr v-for="item in items" :key="item.id">
          <td>{{ item.name }}</td>
          <td>{{ item.description || '—' }}</td>
          <td class="text-end">{{ item.linkCount }}</td>
          <td><VChip size="small" :color="item.isActive ? 'success' : 'default'" variant="tonal">{{ item.isActive ? t('links.common.yes') : t('links.common.no') }}</VChip></td>
          <td class="text-end">
            <VBtn v-if="linkCaps.can('links.update')" size="small" variant="text" @click="openEdit(item)">{{ t('links.common.edit') }}</VBtn>
            <VBtn v-if="linkCaps.can('links.delete')" size="small" variant="text" color="error" @click="remove(item)">{{ t('links.common.delete') }}</VBtn>
          </td>
        </tr>
        <tr v-if="!items.length && !loading"><td colspan="5" class="text-center text-medium-emphasis py-6">{{ t('links.common.empty') }}</td></tr>
      </tbody>
    </VTable>
  </TaraPageCard>
  <VDialog v-model="dialogOpen" max-width="480">
    <VCard :title="editingId ? t('links.common.edit') : t('links.common.create')">
      <VCardText>
        <VTextField v-model="form.name" :label="t('links.categories.name')" data-testid="category-name" />
        <VTextField v-model="form.description" :label="t('links.form.description')" class="mt-2" />
        <VTextField v-model.number="form.sortOrder" type="number" :label="t('links.categories.sortOrder')" class="mt-2" />
        <VSwitch v-model="form.isActive" :label="t('links.categories.active')" class="mt-2" />
      </VCardText>
      <VCardActions>
        <VSpacer />
        <VBtn variant="tonal" @click="dialogOpen = false">{{ t('links.common.cancel') }}</VBtn>
        <VBtn color="primary" :loading="busy" data-testid="category-save" @click="save">{{ t('links.common.save') }}</VBtn>
      </VCardActions>
    </VCard>
  </VDialog>
</template>
