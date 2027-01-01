<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { parseApiError } from '@/utils/parseApiError'
import { useTaraFieldRules } from '@/composables/useTaraFieldRules'

const { t } = useI18n()
const { formatDateTime } = useTaraLocaleFormat()
const { required, maxLength, TARA_LIMITS } = useTaraFieldRules()
const reasonRules = [required, maxLength(TARA_LIMITS.maintenanceReason)]
const auth = useAuthStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

interface MaintenanceWindow {
  id: string
  environmentId: string
  startsUtc: string
  endsUtc: string
  reason: string
  createdBy: string
}

const status = ref<{ inMaintenance: boolean, activeWindow?: MaintenanceWindow | null } | null>(null)
const windows = ref<MaintenanceWindow[]>([])
const reason = ref(t('maintenance.defaultReason'))
const hours = ref(2)

const templates = computed(() => [
  {
    key: 'db',
    label: t('maintenance.templateDb'),
    reason: t('maintenance.templateDbReason'),
    hours: 4,
  },
  {
    key: 'server',
    label: t('maintenance.templateServer'),
    reason: t('maintenance.templateServerReason'),
    hours: 3,
  },
  {
    key: 'release',
    label: t('maintenance.templateRelease'),
    reason: t('maintenance.templateReleaseReason'),
    hours: 2,
  },
])

function applyTemplate(tpl: { reason: string, hours: number }) {
  reason.value = tpl.reason
  hours.value = tpl.hours
}
const message = ref<string | null>(null)
const error = ref<string | null>(null)
const loading = ref(false)

function windowState(w: MaintenanceWindow): 'active' | 'upcoming' | 'past' {
  const now = Date.now()
  const start = new Date(w.startsUtc).getTime()
  const end = new Date(w.endsUtc).getTime()
  if (now >= start && now < end)
    return 'active'
  if (now < start)
    return 'upcoming'
  return 'past'
}

async function refresh() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    status.value = await $api(`/environments/${environmentId.value}/maintenance/status`)
    windows.value = await $api(`/environments/${environmentId.value}/maintenance/windows`)
  }
  catch (e: unknown) {
    error.value = parseApiError(e)
  }
  finally {
    loading.value = false
  }
}

async function schedule() {
  if (!auth.isAdmin || !environmentId.value)
    return
  if (!reason.value.trim()) {
    error.value = t('validation.required')
    return
  }
  if (reason.value.length > TARA_LIMITS.maintenanceReason) {
    error.value = t('validation.maxLength', { max: TARA_LIMITS.maintenanceReason })
    return
  }
  if (hours.value < TARA_LIMITS.maintenanceHoursMin || hours.value > TARA_LIMITS.maintenanceHoursMax) {
    error.value = t('validation.between', { min: TARA_LIMITS.maintenanceHoursMin, max: TARA_LIMITS.maintenanceHoursMax })
    return
  }
  const start = new Date()
  const end = new Date(start.getTime() + hours.value * 3600_000)
  message.value = null
  try {
    await $api(`/environments/${environmentId.value}/maintenance/windows`, {
      method: 'POST',
      body: { startsUtc: start.toISOString(), endsUtc: end.toISOString(), reason: reason.value },
    })
    message.value = t('maintenance.scheduled')
    await refresh()
  }
  catch (e: unknown) {
    error.value = parseApiError(e)
  }
}

async function cancelWindow(windowId: string) {
  if (!auth.isAdmin || !environmentId.value)
    return
  await $api(`/environments/${environmentId.value}/maintenance/windows/${windowId}`, { method: 'DELETE' })
  await refresh()
}

whenReady(refresh)
watchEnvironment(refresh)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraConsoleHelp
    guide-anchor="#scenario-step-release"
    :text-key="auth.isAdmin ? 'consoleHelp.maintenance' : 'consoleHelp.maintenanceViewer'"
  />
  <div>
    <VAlert
      v-if="error"
      type="error"
      class="mb-4"
    >
      {{ error }}
    </VAlert>
    <VAlert
      v-if="message"
      type="success"
      class="mb-4"
    >
      {{ message }}
    </VAlert>
    <VAlert
      v-if="status?.inMaintenance"
      type="warning"
      variant="tonal"
      class="mb-4"
      prominent
    >
      {{ t('maintenance.bannerActive') }}
      <template v-if="status.activeWindow">
        — {{ status.activeWindow.reason }}
        ({{ t('maintenance.until') }} {{ formatDateTime(status.activeWindow.endsUtc) }})
      </template>
    </VAlert>

    <VCard
      class="mb-4"
      :loading="loading"
    >
      <VCardTitle>{{ t('maintenance.title') }}</VCardTitle>
      <VCardText>
        <p class="mb-3">
          {{ t('maintenance.inMaintenance') }}:
          <strong>{{ status?.inMaintenance ? t('integrations.yes') : t('integrations.no') }}</strong>
        </p>
        <VBtn
          size="small"
          variant="tonal"
          @click="refresh"
        >
          {{ t('maintenance.refresh') }}
        </VBtn>
      </VCardText>
    </VCard>

    <VCard
      v-if="auth.isAdmin"
      class="mb-4 pa-4"
    >
      <VCardTitle class="px-0 pt-0">
        {{ t('maintenance.scheduleNew') }}
      </VCardTitle>
      <p class="text-body-2 text-medium-emphasis mb-2">
        {{ t('maintenance.templatesHint') }}
      </p>
      <div class="d-flex flex-wrap gap-2 mb-4">
        <VChip
          v-for="tpl in templates"
          :key="tpl.key"
          variant="tonal"
          class="cursor-pointer"
          @click="applyTemplate(tpl)"
        >
          {{ tpl.label }}
        </VChip>
      </div>
      <VTextField
        v-model="reason"
        class="mb-2"
        hide-details="auto"
        :rules="reasonRules"
        :maxlength="TARA_LIMITS.maintenanceReason"
      >
        <template #label>
          <TaraFieldLabel
            :label="t('maintenance.reason')"
            hint-key="maintenance.fieldHints.reason"
          />
        </template>
      </VTextField>
      <div class="d-flex align-center gap-2 mb-2">
        <span class="text-body-2">{{ t('maintenance.hours') }}</span>
        <TaraFieldHelp hint-key="maintenance.fieldHints.hours" />
      </div>
      <VSlider
        v-model="hours"
        :min="1"
        :max="48"
        class="mb-4"
        thumb-label
      />
      <VBtn
        color="primary"
        @click="schedule"
      >
        {{ t('maintenance.schedule') }}
      </VBtn>
    </VCard>

    <VCard :loading="loading">
      <VCardTitle>{{ t('maintenance.windowsTitle') }}</VCardTitle>
      <VCardText>
        <div
          v-if="windows.length"
          class="tara-table-responsive"
        >
        <VTable
          density="compact"
        >
          <thead>
            <tr>
              <th scope="col">{{ t('maintenance.colState') }}</th>
              <th scope="col">{{ t('maintenance.reason') }}</th>
              <th scope="col">{{ t('maintenance.colStart') }}</th>
              <th scope="col">{{ t('maintenance.colEnd') }}</th>
              <th scope="col">{{ t('activities.actor') }}</th>
              <th scope="col" v-if="auth.isAdmin" />
            </tr>
          </thead>
          <tbody>
            <tr
              v-for="w in windows"
              :key="w.id"
            >
              <td>
                <VChip
                  size="x-small"
                  :color="windowState(w) === 'active' ? 'warning' : windowState(w) === 'upcoming' ? 'info' : undefined"
                >
                  {{ t(`maintenance.state.${windowState(w)}`) }}
                </VChip>
              </td>
              <td>{{ w.reason }}</td>
              <td>{{ formatDateTime(w.startsUtc) }}</td>
              <td>{{ formatDateTime(w.endsUtc) }}</td>
              <td>{{ w.createdBy }}</td>
              <td v-if="auth.isAdmin">
                <VBtn
                  v-if="windowState(w) !== 'past'"
                  size="x-small"
                  variant="text"
                  color="error"
                  @click="cancelWindow(w.id)"
                >
                  {{ t('maintenance.cancel') }}
                </VBtn>
              </td>
            </tr>
          </tbody>
        </VTable>
        </div>
        <TaraEmptyState
          v-else
          icon="ri-calendar-schedule-line"
          :title="t('maintenance.windowsEmpty')"
          :description="t('maintenance.windowsEmptyHint')"
        />
      </VCardText>
    </VCard>
  </div>
</template>