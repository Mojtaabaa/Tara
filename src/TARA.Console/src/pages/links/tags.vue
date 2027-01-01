<script setup lang="ts">
import { staticPrimaryColor } from '@/design-system/tokens/colors'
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
const color = ref(staticPrimaryColor)
const deleteOpen = ref(false)
const deleteTarget = ref<TagDto | null>(null)

const headers = computed(() => [
  { title: t('links.tags.name'), key: 'name' },
  { title: t('links.tags.color'), key: 'color' },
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
    items.value = await $api<TagDto[]>(`/environments/${environmentId.value}/link-tags`)
  }
  catch (e) { error.value = parseApiError(e) }
  finally { loading.value = false }
}

async function create() {
  if (!environmentId.value || busy.value)
    return
  if (!name.value.trim()) {
    error.value = t('validation.required')
    return
  }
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

function askRemove(item: TagDto) {
  deleteTarget.value = item
  deleteOpen.value = true
}

async function confirmRemove() {
  if (!environmentId.value || busy.value || !deleteTarget.value)
    return
  busy.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/link-tags/${deleteTarget.value.id}`, { method: 'DELETE' })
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
  <TaraPageCard :title="t('links.menu.tags')" :subtitle="t('links.tags.subtitle')" :loading="loading">
    <template #actions>
      <TaraActionButton action="refresh" :loading="loading" @click="load">{{ t('links.common.refresh') }}</TaraActionButton>
    </template>
    <TaraErrorState v-if="error" :message="error" compact class="mb-3" @retry="load" />
    <VRow v-if="linkCaps.can('links.update')" class="mb-3 align-center">
      <VCol cols="12" md="5"><VTextField v-model="name" :label="t('links.tags.name')" density="compact" hide-details data-testid="tag-name" /></VCol>
      <VCol cols="6" md="3"><VTextField v-model="color" type="color" :label="t('links.tags.color')" density="compact" hide-details /></VCol>
      <VCol cols="12" md="3">
        <TaraActionButton action="create" :loading="busy" :disabled="!name.trim()" data-testid="tag-add" @click="create">{{ t('links.common.create') }}</TaraActionButton>
      </VCol>
    </VRow>
    <TaraDataTable
      :headers="headers"
      :items="items"
      :loading="loading"
      :mobile="false"
      item-value="id"
      density="compact"
      :items-per-page="-1"
      hide-default-footer
      :empty-title="t('links.common.empty')"
      empty-icon="ri-hashtag"
    >
      <template #item.color="{ item }">
        <VChip v-if="dataTableItem(item).color" size="small" :color="dataTableItem(item).color" variant="flat">{{ dataTableItem(item).color }}</VChip>
        <span v-else>—</span>
      </template>
      <template #item.actions="{ item }">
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
      </template>
    </TaraDataTable>
  </TaraPageCard>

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
