<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { parseApiError } from '@/utils/parseApiError'
import { useTaraFieldRules } from '@/composables/useTaraFieldRules'

const {
  resourceId,
  destinationWeight,
  maxLength,
  required,
  decimalBetween,
  integerBetween,
  TARA_LIMITS,
} = useTaraFieldRules()
const remedialTargetRules = [required, maxLength(TARA_LIMITS.resourceId)]

const { t } = useI18n()
const auth = useAuthStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

interface IntelligenceSettings {
  environmentId: string
  adaptiveEnabled: boolean
  shadowMode: boolean
  killSwitchActive: boolean
  resourceRoutingEnabled: boolean
  minWeight: number
  maxWeight: number
  cooldownSeconds: number
  metricStaleSeconds: number
  anomalyZScoreThreshold: number
}

interface OverrideRow {
  id: string
  clusterId: string
  destinationId: string
  weight: number
  createdUtc: string
  expiresUtc?: string | null
}

interface RemedialRow {
  id: string
  actionType: string
  targetId: string
  status: string
  createdUtc?: string
}

const settings = ref<IntelligenceSettings | null>(null)
const suggestions = ref<{ recommendation: string, rationale: string, confidencePercent: number }[]>([])
const remedial = ref<RemedialRow[]>([])
const overrides = ref<OverrideRow[]>([])
const message = ref('')
const error = ref<string | null>(null)
const loading = ref(false)

const remedialActionType = ref('DRAIN_DESTINATION')
const remedialTargetId = ref('cluster-lms/lms-primary')

const overrideForm = ref({
  clusterId: '',
  destinationId: '',
  weight: 50,
})

const remedialActionOptions = computed(() => ([
  { title: t('intelligence.remedialActions.DRAIN_DESTINATION'), value: 'DRAIN_DESTINATION' },
  { title: t('intelligence.remedialActions.ROLLBACK_CANARY'), value: 'ROLLBACK_CANARY' },
  { title: t('intelligence.remedialActions.KILL_SWITCH_ON'), value: 'KILL_SWITCH_ON' },
]))

function remedialStatusLabel(status: string) {
  const key = `intelligence.remedialStatus.${status}`
  const label = t(key)
  return label === key ? status : label
}

async function load() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    settings.value = await $api<IntelligenceSettings>(
      `/environments/${environmentId.value}/intelligence/settings`,
    )
    suggestions.value = await $api(
      `/environments/${environmentId.value}/intelligence/suggestions`,
    )
    remedial.value = await $api(
      `/environments/${environmentId.value}/intelligence/remedial-actions`,
    )
    overrides.value = await $api(
      `/environments/${environmentId.value}/intelligence/overrides`,
    )
  }
  catch (e: unknown) {
    error.value = parseApiError(e)
  }
  finally {
    loading.value = false
  }
}

async function saveSettings() {
  if (!auth.isAdmin || !settings.value || !environmentId.value)
    return
  settings.value = await $api<IntelligenceSettings>(
    `/environments/${environmentId.value}/intelligence/settings`,
    {
      method: 'PUT',
      body: {
        adaptiveEnabled: settings.value.adaptiveEnabled,
        shadowMode: settings.value.shadowMode,
        resourceRoutingEnabled: settings.value.resourceRoutingEnabled,
        minWeight: settings.value.minWeight,
        maxWeight: settings.value.maxWeight,
        cooldownSeconds: settings.value.cooldownSeconds,
        metricStaleSeconds: settings.value.metricStaleSeconds,
        anomalyZScoreThreshold: settings.value.anomalyZScoreThreshold,
      },
    },
  )
  message.value = t('intelligence.saved')
}

async function toggleKillSwitch() {
  if (!auth.isAdmin || !settings.value || !environmentId.value)
    return
  settings.value = await $api<IntelligenceSettings>(
    `/environments/${environmentId.value}/intelligence/settings`,
    {
      method: 'PUT',
      body: { killSwitchActive: !settings.value.killSwitchActive },
    },
  )
  message.value = t('intelligence.saved')
}

async function upsertOverride() {
  if (!auth.isAdmin || !environmentId.value)
    return
  await $api(`/environments/${environmentId.value}/intelligence/overrides`, {
    method: 'PUT',
    body: {
      clusterId: overrideForm.value.clusterId.trim(),
      destinationId: overrideForm.value.destinationId.trim(),
      weight: overrideForm.value.weight,
      expiresUtc: null,
    },
  })
  message.value = t('intelligence.overrideSaved')
  await load()
}

async function deleteOverride(id: string) {
  if (!auth.isAdmin || !environmentId.value)
    return
  await $api(`/environments/${environmentId.value}/intelligence/overrides/${id}`, {
    method: 'DELETE',
  })
  await load()
}

async function proposeRemedial() {
  if (!auth.isAdmin || !environmentId.value)
    return
  await $api(`/environments/${environmentId.value}/intelligence/remedial-actions`, {
    method: 'POST',
    body: {
      actionType: remedialActionType.value,
      targetId: remedialTargetId.value.trim(),
      payloadJson: null,
    },
  })
  message.value = t('intelligence.remedialProposed')
  await load()
}

async function approveRemedial(id: string) {
  if (!auth.isAdmin || !environmentId.value)
    return
  await $api(
    `/environments/${environmentId.value}/intelligence/remedial-actions/${id}/approve`,
    { method: 'POST' },
  )
  await load()
}

async function executeRemedial(id: string) {
  if (!auth.isAdmin || !environmentId.value)
    return
  try {
    await $api(
      `/environments/${environmentId.value}/intelligence/remedial-actions/${id}/execute`,
      { method: 'POST' },
    )
    message.value = t('intelligence.remedialExecuted')
    await load()
  }
  catch (e: unknown) {
    error.value = parseApiError(e)
  }
}

whenReady(load)
watchEnvironment(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraConsoleHelp
    guide-anchor="#scenario-step-release"
    text-key="consoleHelp.intelligence"
  />
  <div>
    <VAlert
      v-if="message"
      type="success"
      class="mb-4"
      closable
      @click:close="message = ''"
    >
      {{ message }}
    </VAlert>
    <VAlert
      v-if="error"
      type="error"
      class="mb-4"
      variant="tonal"
    >
      {{ error }}
    </VAlert>
    <div class="d-flex flex-wrap justify-end mb-4">
      <VBtn
        variant="tonal"
        prepend-icon="ri-refresh-line"
        :loading="loading"
        @click="load"
      >
        {{ t('intelligence.refresh') }}
      </VBtn>
    </div>

    <VCard
      v-if="settings"
      class="mb-4 pa-4"
    >
      <h3 class="text-h6 mb-3">
        {{ t('intelligence.settingsTitle') }}
      </h3>
      <VRow v-if="auth.isAdmin">
        <VCol
          cols="12"
          md="4"
        >
          <VSwitch
            v-model="settings.adaptiveEnabled"
            density="compact"
            hide-details
          >
            <template #label>
              <TaraFieldLabel
                :label="t('intelligence.adaptiveEnabled')"
                hint-key="intelligence.fieldHints.adaptiveEnabled"
              />
            </template>
          </VSwitch>
        </VCol>
        <VCol
          cols="12"
          md="4"
        >
          <VSwitch
            v-model="settings.shadowMode"
            density="compact"
            hide-details
          >
            <template #label>
              <TaraFieldLabel
                :label="t('intelligence.shadowMode')"
                hint-key="intelligence.fieldHints.shadowMode"
              />
            </template>
          </VSwitch>
        </VCol>
        <VCol
          cols="12"
          md="4"
        >
          <VSwitch
            v-model="settings.resourceRoutingEnabled"
            density="compact"
            hide-details
          >
            <template #label>
              <TaraFieldLabel
                :label="t('intelligence.resourceRouting')"
                hint-key="intelligence.fieldHints.resourceRouting"
              />
            </template>
          </VSwitch>
        </VCol>
        <VCol
          cols="6"
          md="3"
        >
          <VTextField
            v-model.number="settings.minWeight"
            type="number"
            density="compact"
            hide-details="auto"
            :rules="destinationWeight"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('intelligence.minWeight')"
                hint-key="intelligence.fieldHints.minWeight"
              />
            </template>
          </VTextField>
        </VCol>
        <VCol
          cols="6"
          md="3"
        >
          <VTextField
            v-model.number="settings.maxWeight"
            type="number"
            density="compact"
            hide-details="auto"
            :rules="destinationWeight"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('intelligence.maxWeight')"
                hint-key="intelligence.fieldHints.maxWeight"
              />
            </template>
          </VTextField>
        </VCol>
        <VCol
          cols="6"
          md="3"
        >
          <VTextField
            v-model.number="settings.cooldownSeconds"
            type="number"
            density="compact"
            hide-details="auto"
            :rules="integerBetween(1, 86400)"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('intelligence.cooldown')"
                hint-key="intelligence.fieldHints.cooldown"
              />
            </template>
          </VTextField>
        </VCol>
        <VCol
          cols="6"
          md="3"
        >
          <VTextField
            v-model.number="settings.anomalyZScoreThreshold"
            type="number"
            step="0.1"
            density="compact"
            hide-details="auto"
            :rules="decimalBetween(0.1, 20)"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('intelligence.anomalyZ')"
                hint-key="intelligence.fieldHints.anomalyZ"
              />
            </template>
          </VTextField>
        </VCol>
      </VRow>
      <div
        v-else
        class="text-body-2"
      >
        <div>{{ t('intelligence.adaptiveEnabled') }}: {{ settings.adaptiveEnabled }}</div>
        <div>{{ t('intelligence.shadowMode') }}: {{ settings.shadowMode }}</div>
        <div>{{ t('intelligence.killSwitch') }}: {{ settings.killSwitchActive ? t('common.yes') : t('common.no') }}</div>
      </div>
      <div
        v-if="auth.isAdmin"
        class="d-flex flex-wrap gap-2 mt-3"
      >
        <VBtn
          variant="tonal"
          @click="saveSettings"
        >
          {{ t('intelligence.saveSettings') }}
        </VBtn>
        <VBtn
          variant="outlined"
          color="warning"
          @click="toggleKillSwitch"
        >
          {{ t('intelligence.toggleKillSwitch') }}
        </VBtn>
      </div>
    </VCard>

    <VCard
      v-if="auth.isAdmin"
      class="mb-4 pa-4"
    >
      <h3 class="text-h6 mb-2">
        {{ t('intelligence.overridesTitle') }}
      </h3>
      <p class="text-body-2 text-medium-emphasis mb-3">
        {{ t('intelligence.overridesHint') }}
      </p>
      <VRow class="mb-3">
        <VCol cols="12" md="4">
          <VTextField
            v-model="overrideForm.clusterId"
            density="compact"
            hide-details="auto"
            :rules="resourceId"
            :maxlength="TARA_LIMITS.resourceId"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('intelligence.overrideCluster')"
                hint-key="intelligence.fieldHints.overrideCluster"
              />
            </template>
          </VTextField>
        </VCol>
        <VCol cols="12" md="4">
          <VTextField
            v-model="overrideForm.destinationId"
            density="compact"
            hide-details="auto"
            :rules="resourceId"
            :maxlength="TARA_LIMITS.resourceId"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('intelligence.overrideDestination')"
                hint-key="intelligence.fieldHints.overrideDestination"
              />
            </template>
          </VTextField>
        </VCol>
        <VCol cols="12" md="2">
          <VTextField
            v-model.number="overrideForm.weight"
            type="number"
            density="compact"
            hide-details="auto"
            :rules="destinationWeight"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('intelligence.overrideWeight')"
                hint-key="intelligence.fieldHints.overrideWeight"
              />
            </template>
          </VTextField>
        </VCol>
        <VCol
          cols="12"
          md="2"
          class="d-flex align-center"
        >
          <VBtn
            block
            @click="upsertOverride"
          >
            {{ t('intelligence.overrideSave') }}
          </VBtn>
        </VCol>
      </VRow>
      <div
        v-if="overrides.length"
        class="tara-table-responsive"
      >
      <VTable
        density="compact"
      >
        <thead>
          <tr>
            <th scope="col">{{ t('intelligence.overrideCluster') }}</th>
            <th scope="col">{{ t('intelligence.overrideDestination') }}</th>
            <th scope="col">{{ t('intelligence.overrideWeight') }}</th>
            <th scope="col" />
          </tr>
        </thead>
        <tbody>
          <tr
            v-for="o in overrides"
            :key="o.id"
          >
            <td>{{ o.clusterId }}</td>
            <td>{{ o.destinationId }}</td>
            <td>{{ o.weight }}</td>
            <td>
              <VBtn
                size="small"
                variant="text"
                color="error"
                @click="deleteOverride(o.id)"
              >
                {{ t('intelligence.overrideDelete') }}
              </VBtn>
            </td>
          </tr>
        </tbody>
      </VTable>
      </div>
      <TaraEmptyState
        v-else
        icon="ri-scales-3-line"
        :title="t('intelligence.overridesEmpty')"
        :description="t('intelligence.overridesEmptyHint')"
      />
    </VCard>

    <h3 class="text-h6">
      {{ t('intelligence.suggestions') }}
    </h3>
    <VList v-if="suggestions.length">
      <VListItem
        v-for="(s, i) in suggestions"
        :key="i"
      >
        <VListItemTitle>{{ s.recommendation }}</VListItemTitle>
        <VListItemSubtitle>{{ s.rationale }} ({{ s.confidencePercent }}%)</VListItemSubtitle>
      </VListItem>
    </VList>
    <TaraEmptyState
      v-else
      icon="ri-lightbulb-line"
      :title="t('intelligence.noSuggestions')"
      :description="t('intelligence.noSuggestionsHint')"
    />

    <h3 class="text-h6 mt-4">
      {{ t('intelligence.remedial') }}
    </h3>
  <VCard
      v-if="auth.isAdmin"
      class="mb-3 pa-4"
      variant="outlined"
    >
      <VRow>
        <VCol cols="12" md="4">
          <VSelect
            v-model="remedialActionType"
            :items="remedialActionOptions"
            density="compact"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('intelligence.remedialType')"
                hint-key="intelligence.fieldHints.remedialType"
              />
            </template>
          </VSelect>
        </VCol>
        <VCol cols="12" md="6">
          <VTextField
            v-model="remedialTargetId"
            :hint="t('intelligence.remedialTargetHint')"
            persistent-hint
            density="compact"
            hide-details="auto"
            :rules="remedialTargetRules"
            :maxlength="TARA_LIMITS.resourceId"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('intelligence.remedialTarget')"
                hint-key="intelligence.fieldHints.remedialTarget"
              />
            </template>
          </VTextField>
        </VCol>
        <VCol
          cols="12"
          md="2"
          class="d-flex align-center"
        >
          <VBtn
            block
            @click="proposeRemedial"
          >
            {{ t('intelligence.remedialPropose') }}
          </VBtn>
        </VCol>
      </VRow>
    </VCard>
    <div
      v-if="remedial.length"
      class="tara-table-responsive"
    >
    <VTable
      density="compact"
    >
      <thead>
        <tr>
          <th scope="col">{{ t('intelligence.remedialType') }}</th>
          <th scope="col">{{ t('intelligence.remedialTarget') }}</th>
          <th scope="col">{{ t('nodes.state') }}</th>
          <th scope="col" v-if="auth.isAdmin" />
        </tr>
      </thead>
      <tbody>
        <tr
          v-for="r in remedial"
          :key="r.id"
        >
          <td>{{ remedialActionOptions.find(o => o.value === r.actionType)?.title ?? r.actionType }}</td>
          <td><code>{{ r.targetId }}</code></td>
          <td>{{ remedialStatusLabel(r.status) }}</td>
          <td
            v-if="auth.isAdmin"
            class="d-flex gap-1"
          >
            <VBtn
              v-if="r.status === 'PendingApproval'"
              size="small"
              variant="text"
              @click="approveRemedial(r.id)"
            >
              {{ t('intelligence.remedialApprove') }}
            </VBtn>
            <VBtn
              v-if="r.status === 'Approved'"
              size="small"
              variant="text"
              color="primary"
              @click="executeRemedial(r.id)"
            >
              {{ t('intelligence.remedialExecute') }}
            </VBtn>
          </td>
        </tr>
      </tbody>
    </VTable>
    </div>
    <TaraEmptyState
      v-else
      icon="ri-first-aid-kit-line"
      :title="t('intelligence.noRemedial')"
      :description="t('intelligence.noRemedialHint')"
    />
  </div>
</template>