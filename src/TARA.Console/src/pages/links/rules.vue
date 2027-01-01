<script setup lang="ts">
import type { RuleConditionNode } from '@/components/links/RuleConditionEditor.vue'
import type { LinkL3Destination } from '@/composables/useLinkL3'
import { toL3Iso, toL3LocalInput, useLinkL3Base } from '@/composables/useLinkL3'

interface RoutingRuleDto {
  id: string
  name: string
  description?: string | null
  priority: number
  isEnabled: boolean
  startUtc?: string | null
  endUtc?: string | null
  conditions: RuleConditionNode
  targetDestinationId?: string | null
  etag?: string | null
}

const base = useLinkL3Base()
const { t, linkCaps, environmentId, whenReady, watchEnvironment, selectedLinkId, linkItems, error, notice,
  canView, canManage, routingEnabled, showNotice, loadLinks, handleError, linkBase } = base

const rules = ref<RoutingRuleDto[]>([])
const destinations = ref<LinkL3Destination[]>([])
const loadingData = ref(false)
const busy = ref(false)
const dialogOpen = ref(false)
const editing = ref(false)

const form = reactive({
  id: '',
  name: '',
  description: '',
  priority: 10,
  isEnabled: true,
  startUtc: '',
  endUtc: '',
  targetDestinationId: '' as string,
  etag: null as string | null,
  conditions: defaultConditions() as RuleConditionNode,
})

const destinationItems = computed(() => destinations.value.map(d => ({ title: `${d.name} (${d.targetUrl})`, value: d.id })))

function defaultConditions(): RuleConditionNode {
  return {
    type: 'group',
    groupOperator: 'and',
    not: false,
    children: [{ type: 'condition', field: 'country', operator: 'equals', value: '' }],
  }
}

async function loadData() {
  if (!environmentId.value) return
  loadingData.value = true
  error.value = null
  try {
    await linkCaps.ensureLoaded()
    if (!linkCaps.enabled) return
    await loadLinks()
    if (!selectedLinkId.value) {
      rules.value = []
      destinations.value = []
      return
    }
    const [ruleList, destList] = await Promise.all([
      $api<RoutingRuleDto[]>(`${linkBase()}/routing-rules`),
      $api<LinkL3Destination[]>(`${linkBase()}/destinations`),
    ])
    rules.value = ruleList ?? []
    destinations.value = destList ?? []
  }
  catch (e) { handleError(e) }
  finally { loadingData.value = false }
}

function openCreate() {
  editing.value = false
  Object.assign(form, {
    id: '',
    name: '',
    description: '',
    priority: rules.value.length ? Math.max(...rules.value.map(r => r.priority)) + 10 : 10,
    isEnabled: true,
    startUtc: '',
    endUtc: '',
    targetDestinationId: destinations.value[0]?.id ?? '',
    etag: null,
    conditions: defaultConditions(),
  })
  dialogOpen.value = true
}

function openEdit(rule: RoutingRuleDto) {
  editing.value = true
  Object.assign(form, {
    id: rule.id,
    name: rule.name,
    description: rule.description ?? '',
    priority: rule.priority,
    isEnabled: rule.isEnabled,
    startUtc: toL3LocalInput(rule.startUtc),
    endUtc: toL3LocalInput(rule.endUtc),
    targetDestinationId: rule.targetDestinationId ?? '',
    etag: rule.etag ?? null,
    conditions: JSON.parse(JSON.stringify(rule.conditions)) as RuleConditionNode,
  })
  dialogOpen.value = true
}

async function saveRule() {
  if (!selectedLinkId.value || busy.value) return
  busy.value = true
  error.value = null
  try {
    const body = {
      name: form.name.trim(),
      description: form.description.trim() || null,
      priority: Number(form.priority),
      isEnabled: form.isEnabled,
      startUtc: toL3Iso(form.startUtc),
      endUtc: toL3Iso(form.endUtc),
      targetDestinationId: form.targetDestinationId || null,
      conditions: form.conditions,
    }
    if (editing.value) {
      await $api(`${linkBase()}/routing-rules/${form.id}`, {
        method: 'PUT',
        headers: { 'If-Match': form.etag ?? '' },
        body,
      })
    }
    else {
      await $api(`${linkBase()}/routing-rules`, { method: 'POST', body })
    }
    dialogOpen.value = false
    showNotice(t('links.l3.rules.saved'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

async function removeRule(rule: RoutingRuleDto) {
  if (busy.value) return
  busy.value = true
  error.value = null
  try {
    await $api(`${linkBase()}/routing-rules/${rule.id}`, {
      method: 'DELETE',
      headers: { 'If-Match': rule.etag ?? '' },
    })
    showNotice(t('links.l3.rules.deleted'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

async function toggleRule(rule: RoutingRuleDto) {
  if (busy.value || !destinationItems.value.length) return
  busy.value = true
  error.value = null
  try {
    await $api(`${linkBase()}/routing-rules/${rule.id}`, {
      method: 'PUT',
      headers: { 'If-Match': rule.etag ?? '' },
      body: {
        name: rule.name,
        description: rule.description ?? null,
        priority: rule.priority,
        isEnabled: !rule.isEnabled,
        startUtc: rule.startUtc ?? null,
        endUtc: rule.endUtc ?? null,
        targetDestinationId: rule.targetDestinationId,
        conditions: rule.conditions,
      },
    })
    showNotice(t('links.l3.rules.updated'))
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

async function moveRule(index: number, direction: -1 | 1) {
  const target = index + direction
  if (busy.value || target < 0 || target >= rules.value.length) return
  busy.value = true
  error.value = null
  try {
    const ids = rules.value.map(r => r.id)
    const [item] = ids.splice(index, 1)
    ids.splice(target, 0, item!)
    await $api(`${linkBase()}/routing-rules/reorder`, { method: 'POST', body: { ruleIds: ids } })
    await loadData()
  }
  catch (e) { handleError(e) }
  finally { busy.value = false }
}

function destinationName(id?: string | null) {
  return destinations.value.find(d => d.id === id)?.name ?? '—'
}

function summarize(node: RuleConditionNode): string {
  if (node.type === 'group')
    return `${node.not ? 'NOT ' : ''}(${(node.children ?? []).map(summarize).join(` ${node.groupOperator ?? 'and'} `)})`
  const values = node.values?.length ? node.values.join(',') : node.value ?? ''
  const second = node.operator === 'between' ? `..${node.value2 ?? ''}` : ''
  return `${node.field} ${node.operator} ${values}${second}`.trim()
}

watch(environmentId, loadData)
watch(selectedLinkId, () => { if (!loadingData.value) loadData() })
whenReady(loadData)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.l3.rules.title')" :subtitle="t('links.l3.rules.subtitle')" :loading="loadingData">
    <template #actions>
      <VBtn variant="tonal" prepend-icon="ri-refresh-line" @click="loadData">{{ t('links.l3.common.refresh') }}</VBtn>
    </template>
    <VAlert v-if="error" type="error" variant="tonal" class="mb-3" data-testid="rules-error">{{ error }}</VAlert>
    <VAlert v-if="notice" type="success" variant="tonal" class="mb-3">{{ notice }}</VAlert>
    <VAlert v-if="linkCaps.loaded && !routingEnabled" type="info" variant="tonal" class="mb-3" data-testid="routing-disabled">{{ t('links.l3.common.disabled') }}</VAlert>
    <VAlert v-if="linkCaps.loaded && routingEnabled && !canView" type="warning" variant="tonal" class="mb-3">{{ t('links.l3.common.forbidden') }}</VAlert>

    <template v-if="canView && routingEnabled">
      <div class="d-flex flex-wrap align-center ga-2 mb-3">
        <VSelect v-model="selectedLinkId" :items="linkItems" :label="t('links.l3.common.selectLink')" style="max-width: 460px" data-testid="rules-link-select" />
        <VSpacer />
        <VBtn color="primary" prepend-icon="ri-add-line" :disabled="!canManage || !destinations.length" data-testid="rule-create" @click="openCreate">{{ t('links.l3.rules.add') }}</VBtn>
      </div>
      <VAlert type="info" variant="tonal" density="compact" class="mb-3">{{ t('links.l3.rules.safeHint') }}</VAlert>
      <div class="tara-table-responsive">
        <VTable density="compact" data-testid="rules-table">
          <thead>
            <tr>
              <th scope="col">#</th>
              <th scope="col">{{ t('links.l3.rules.name') }}</th>
              <th scope="col">{{ t('links.l3.rules.priority') }}</th>
              <th scope="col">{{ t('links.l3.rules.target') }}</th>
              <th scope="col">{{ t('links.l3.rules.conditions') }}</th>
              <th scope="col">{{ t('links.l3.rules.status') }}</th>
              <th scope="col" />
            </tr>
          </thead>
          <tbody>
            <tr v-for="(rule, index) in rules" :key="rule.id" :data-testid="`rule-row-${rule.name}`">
              <td>{{ index + 1 }}</td>
              <td>
                <div class="font-weight-medium">{{ rule.name }}</div>
                <div v-if="rule.description" class="text-caption text-medium-emphasis">{{ rule.description }}</div>
              </td>
              <td>{{ rule.priority }}</td>
              <td>{{ destinationName(rule.targetDestinationId) }}</td>
              <td dir="ltr" class="text-caption" style="max-width: 320px; white-space: normal">{{ summarize(rule.conditions) }}</td>
              <td><VChip size="small" :color="rule.isEnabled ? 'success' : 'default'" variant="tonal">{{ rule.isEnabled ? t('links.l3.common.enabled') : t('links.l3.common.disabledState') }}</VChip></td>
              <td class="text-end text-no-wrap">
                <VBtn size="small" variant="text" :disabled="!canManage || index === 0 || busy" @click="moveRule(index, -1)">↑</VBtn>
                <VBtn size="small" variant="text" :disabled="!canManage || index === rules.length - 1 || busy" @click="moveRule(index, 1)">↓</VBtn>
                <VBtn size="small" variant="text" :disabled="!canManage" data-testid="rule-edit" @click="openEdit(rule)">{{ t('links.l3.common.edit') }}</VBtn>
                <VBtn size="small" variant="text" :disabled="!canManage" @click="toggleRule(rule)">{{ rule.isEnabled ? t('links.l3.common.disable') : t('links.l3.common.enable') }}</VBtn>
                <VBtn size="small" variant="text" color="error" :disabled="!canManage" @click="removeRule(rule)">{{ t('links.l3.common.delete') }}</VBtn>
              </td>
            </tr>
            <tr v-if="!rules.length"><td colspan="7" class="text-center text-medium-emphasis">{{ t('links.l3.rules.empty') }}</td></tr>
          </tbody>
        </VTable>
      </div>
    </template>
  </TaraPageCard>

  <VDialog v-model="dialogOpen" max-width="900">
    <VCard :title="editing ? t('links.l3.rules.editTitle') : t('links.l3.rules.addTitle')">
      <VCardText>
        <VRow>
          <VCol cols="12" md="6"><VTextField v-model="form.name" :label="t('links.l3.rules.name')" data-testid="rule-name" /></VCol>
          <VCol cols="6" md="2"><VTextField v-model.number="form.priority" type="number" :label="t('links.l3.rules.priority')" data-testid="rule-priority" /></VCol>
          <VCol cols="6" md="4"><VSelect v-model="form.targetDestinationId" :items="destinationItems" :label="t('links.l3.rules.target')" data-testid="rule-target" /></VCol>
          <VCol cols="12" md="6"><VTextField v-model="form.description" :label="t('links.l3.rules.description')" /></VCol>
          <VCol cols="6" md="3"><TaraDatePicker v-model="form.startUtc" type="datetime-local" :label="t('links.l3.rules.startUtc')" /></VCol>
          <VCol cols="6" md="3"><TaraDatePicker v-model="form.endUtc" type="datetime-local" :label="t('links.l3.rules.endUtc')" /></VCol>
          <VCol cols="12"><VSwitch v-model="form.isEnabled" :label="t('links.l3.common.enabled')" /></VCol>
          <VCol cols="12">
            <div class="text-subtitle-2 mb-2">{{ t('links.l3.rules.conditions') }}</div>
            <VSheet border rounded class="pa-3" data-testid="rule-builder">
              <RuleConditionEditor :node="form.conditions" />
            </VSheet>
          </VCol>
        </VRow>
      </VCardText>
      <VCardActions>
        <VSpacer />
        <VBtn variant="text" @click="dialogOpen = false">{{ t('links.l3.common.cancel') }}</VBtn>
        <VBtn color="primary" :loading="busy" data-testid="rule-save" @click="saveRule">{{ t('links.l3.common.save') }}</VBtn>
      </VCardActions>
    </VCard>
  </VDialog>
</template>
