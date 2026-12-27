<script setup lang="ts">
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

const { t } = useI18n()
const linkCaps = useLinkCapabilitiesStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

interface TagDto { id: string; name: string; color?: string | null }

const items = ref<TagDto[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
const busy = ref(false)
const name = ref('')
const color = ref('#3b82f6')

async function load() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled)
      return
    items.value = await $api<TagDto[]>(`/environments/${environmentId.value}/link-tags`)
  }
  catch (e) { error.value = parseApiError(e) }
  finally { loading.value = false }
}

async function create() {
  if (!environmentId.value || busy.value)
    return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-tags`, {
      method: 'POST',
      body: { name: name.value.trim(), color: color.value || null },
    })
    name.value = ''
    await load()
  }
  catch (e) { error.value = parseApiError(e) }
  finally { busy.value = false }
}

async function remove(item: TagDto) {
  if (!environmentId.value || busy.value || !globalThis.confirm(t('links.common.confirmDelete')))
    return
  busy.value = true
  try {
    await $api(`/environments/${environmentId.value}/link-tags/${item.id}`, { method: 'DELETE' })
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
  <TaraPageCard :title="t('links.menu.tags')" :subtitle="t('links.tags.subtitle')" :loading="loading">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="load">{{ t('links.common.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3">{{ error }}</VAlert>
    <VRow v-if="linkCaps.can('links.update')" class="mb-3 align-center">
      <VCol cols="12" md="5"><VTextField v-model="name" :label="t('links.tags.name')" density="compact" hide-details data-testid="tag-name" /></VCol>
      <VCol cols="6" md="3"><VTextField v-model="color" type="color" :label="t('links.tags.color')" density="compact" hide-details /></VCol>
      <VCol cols="12" md="3">
        <VBtn color="primary" :loading="busy" :disabled="!name.trim()" prepend-icon="ri-add-line" data-testid="tag-add" @click="create">{{ t('links.common.create') }}</VBtn>
      </VCol>
    </VRow>
    <VTable density="compact">
      <thead><tr><th>{{ t('links.tags.name') }}</th><th>{{ t('links.tags.color') }}</th><th /></tr></thead>
      <tbody>
        <tr v-for="item in items" :key="item.id">
          <td>{{ item.name }}</td>
          <td><VChip v-if="item.color" size="small" :color="item.color" variant="flat">{{ item.color }}</VChip><span v-else>—</span></td>
          <td class="text-end"><VBtn v-if="linkCaps.can('links.delete')" size="small" variant="text" color="error" @click="remove(item)">{{ t('links.common.delete') }}</VBtn></td>
        </tr>
        <tr v-if="!items.length && !loading"><td colspan="3" class="text-center text-medium-emphasis py-6">{{ t('links.common.empty') }}</td></tr>
      </tbody>
    </VTable>
  </TaraPageCard>
</template>
