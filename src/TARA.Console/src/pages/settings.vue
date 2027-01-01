<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import {
  useConsoleSiteSettings,
  type ConsoleSiteSettings,
  type DashboardSlaThresholds,
  resolveDashboardSla,
} from '@/composables/useConsoleSiteSettings'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useTaraFieldRules } from '@/composables/useTaraFieldRules'
import type { VForm } from 'vuetify/components/VForm'

const { t } = useI18n()
const {
  decimalBetween,
  integerBetween,
  maxLength,
  httpsUrlOptional,
  validateForm,
  TARA_LIMITS,
} = useTaraFieldRules()
const settingsFormRef = ref<VForm | null>(null)
const slaPercentRules = decimalBetween(TARA_LIMITS.slaPercentMin, TARA_LIMITS.slaPercentMax)
const slaLatencyRules = integerBetween(1, 600_000)
const auth = useAuthStore()
const router = useRouter()
const siteSettings = useConsoleSiteSettings()
const { envStore, environmentId } = useTaraEnvironmentScope()

const form = ref<ConsoleSiteSettings | null>(null)
const loading = ref(false)
const saving = ref(false)
const message = ref<string | null>(null)
const error = ref<string | null>(null)
const webhookTestMessage = ref<string | null>(null)

const selectedEnv = computed(() =>
  envStore.environments.find(e => e.id === environmentId.value),
)

const envOverrideEnabled = computed({
  get() {
    const id = environmentId.value
    if (!id || !form.value?.environmentDashboardSla)
      return false
    return Object.prototype.hasOwnProperty.call(form.value.environmentDashboardSla, id)
  },
  set(on: boolean) {
    const id = environmentId.value
    if (!id || !form.value)
      return
    if (!form.value.environmentDashboardSla)
      form.value.environmentDashboardSla = {}
    if (on) {
      const base = form.value.dashboardSla
      form.value.environmentDashboardSla[id] = { ...base }
    }
    else {
      delete form.value.environmentDashboardSla[id]
    }
  },
})

const envSla = computed({
  get(): DashboardSlaThresholds | null {
    const id = environmentId.value
    if (!id || !form.value || !envOverrideEnabled.value)
      return null
    return form.value.environmentDashboardSla?.[id] ?? null
  },
  set(v: DashboardSlaThresholds | null) {
    const id = environmentId.value
    if (!id || !form.value || !v)
      return
    if (!form.value.environmentDashboardSla)
      form.value.environmentDashboardSla = {}
    form.value.environmentDashboardSla[id] = v
  },
})

const effectivePreview = computed(() =>
  resolveDashboardSla(form.value, environmentId.value),
)

async function load() {
  loading.value = true
  error.value = null
  try {
    const data = await siteSettings.load(true)
    form.value = JSON.parse(JSON.stringify(data)) as ConsoleSiteSettings
    if (!form.value.environmentDashboardSla)
      form.value.environmentDashboardSla = {}
    if (!form.value.slaAlert) {
      form.value.slaAlert = {
        enabled: false,
        webhookUrl: '',
        webhookSecret: '',
        dispatchFromServer: true,
        alertAfterMinutes: 5,
      }
    }
  }
  catch (e: unknown) {
    error.value = e instanceof Error ? e.message : String(e)
  }
  finally {
    loading.value = false
  }
}

async function save() {
  if (!auth.isAdmin || !form.value)
    return
  if (!(await validateForm(settingsFormRef.value))) {
    error.value = t('validation.formInvalid')
    return
  }
  saving.value = true
  message.value = null
  error.value = null
  try {
    await $api('/console/settings', {
      method: 'PUT',
      body: form.value,
    })
    siteSettings.invalidate()
    await siteSettings.load(true)
    localStorage.setItem('tara-sla-reviewed-v1', '1')
    message.value = t('settings.saved')
  }
  catch (e: unknown) {
    error.value = e instanceof Error ? e.message : String(e)
  }
  finally {
    saving.value = false
  }
}

async function testWebhook() {
  webhookTestMessage.value = null
  const url = form.value?.slaAlert?.webhookUrl?.trim()
  if (!url) {
    webhookTestMessage.value = t('settings.slaAlertTestNeedUrl')
    return
  }
  try {
    const result = await $api<{ delivered: boolean, attempts: number }>('/console/settings/sla-alert/test', {
      method: 'POST',
      body: {
        webhookUrl: url,
        webhookSecret: form.value?.slaAlert?.webhookSecret?.trim() || null,
      },
    })
    webhookTestMessage.value = t('settings.slaAlertTestOk', { attempts: result.attempts })
  }
  catch (e: unknown) {
    webhookTestMessage.value = e instanceof Error ? e.message : String(e)
  }
}

onMounted(() => {
  if (!auth.isAdmin) {
    void router.replace({ name: 'root' })
    return
  }
  void load()
})
</script>

<template>
  <TaraEnvironmentBar />
  <TaraConsoleHelp
    guide-anchor="#scenario-step-publish"
    text-key="consoleHelp.settings"
  />
  <TaraPageCard
    :title="t('settings.title')"
    :loading="loading"
  >
      <VAlert
        v-if="!auth.isAdmin"
        type="info"
        class="mb-4"
        role="status"
      >
        {{ t('settings.adminOnly') }}
      </VAlert>
      <TaraErrorState
        v-if="error"
        :message="error"
        compact
        :show-retry="false"
        class="mb-4"
      />
      <VAlert
        v-if="message"
        type="success"
        class="mb-4"
        closable
        role="status"
        aria-live="polite"
        @click:close="message = null"
      >
        {{ message }}
      </VAlert>
      <TaraLoadingState
        v-if="loading"
        variant="skeleton"
      />
      <template v-else-if="form">
        <VForm ref="settingsFormRef">
          <VAlert
            type="info"
            variant="tonal"
            class="mb-4"
            density="comfortable"
          >
            {{ t('settings.viewerAccessHint') }}
          </VAlert>
          <VSwitch
          v-model="form.registrationEnabled"
          :disabled="!auth.isAdmin"
          color="primary"
          class="mb-4"
        >
          <template #label>
            <TaraFieldLabel
              :label="t('settings.registrationEnabled')"
              hint-key="settings.fieldHints.registrationEnabled"
            />
          </template>
        </VSwitch>
        <p class="text-body-2 text-medium-emphasis mb-6">
          {{ t('settings.registrationHint') }}
        </p>

        <VDivider class="mb-4" />
        <h3 class="text-h6 mb-2">
          {{ t('settings.slaTitle') }}
        </h3>
        <p class="text-body-2 text-medium-emphasis mb-4">
          {{ t('settings.slaHint') }}
        </p>
        <VRow>
          <VCol
            cols="12"
            md="6"
          >
            <VTextField
              v-model.number="form.dashboardSla.availabilityWarnPercent"
              type="number"
              :disabled="!auth.isAdmin"
              hide-details="auto"
              :rules="slaPercentRules"
            >
              <template #label>
                <TaraFieldLabel
                  :label="t('settings.slaAvailWarn')"
                  hint-key="settings.fieldHints.slaAvailWarn"
                />
              </template>
            </VTextField>
          </VCol>
          <VCol
            cols="12"
            md="6"
          >
            <VTextField
              v-model.number="form.dashboardSla.availabilityCritPercent"
              type="number"
              :disabled="!auth.isAdmin"
              hide-details="auto"
              :rules="slaPercentRules"
            >
              <template #label>
                <TaraFieldLabel
                  :label="t('settings.slaAvailCrit')"
                  hint-key="settings.fieldHints.slaAvailCrit"
                />
              </template>
            </VTextField>
          </VCol>
          <VCol
            cols="12"
            md="6"
          >
            <VTextField
              v-model.number="form.dashboardSla.latencyP95WarnMs"
              type="number"
              :disabled="!auth.isAdmin"
              hide-details="auto"
              :rules="slaLatencyRules"
            >
              <template #label>
                <TaraFieldLabel
                  :label="t('settings.slaP95Warn')"
                  hint-key="settings.fieldHints.slaP95Warn"
                />
              </template>
            </VTextField>
          </VCol>
          <VCol
            cols="12"
            md="6"
          >
            <VTextField
              v-model.number="form.dashboardSla.latencyP95CritMs"
              type="number"
              :disabled="!auth.isAdmin"
              hide-details="auto"
              :rules="slaLatencyRules"
            >
              <template #label>
                <TaraFieldLabel
                  :label="t('settings.slaP95Crit')"
                  hint-key="settings.fieldHints.slaP95Crit"
                />
              </template>
            </VTextField>
          </VCol>
        </VRow>

        <VDivider class="my-4" />
        <h3 class="text-h6 mb-2">
          {{ t('settings.slaEnvTitle') }}
        </h3>
        <p class="text-body-2 text-medium-emphasis mb-3">
          {{ t('settings.slaEnvHint') }}
        </p>
        <VChip
          v-if="selectedEnv"
          class="mb-3"
          size="small"
          color="primary"
          variant="tonal"
        >
          {{ selectedEnv.name }}
        </VChip>
        <VSwitch
          v-model="envOverrideEnabled"
          :disabled="!auth.isAdmin || !environmentId"
          color="primary"
          class="mb-3"
        >
          <template #label>
            <TaraFieldLabel
              :label="t('settings.slaEnvOverride')"
              hint-key="settings.fieldHints.slaEnvOverride"
            />
          </template>
        </VSwitch>
        <VRow v-if="envOverrideEnabled && envSla">
          <VCol
            cols="12"
            md="6"
          >
            <VTextField
              v-model.number="envSla.availabilityWarnPercent"
              type="number"
              :disabled="!auth.isAdmin"
              hide-details="auto"
              :rules="slaPercentRules"
            >
              <template #label>
                <TaraFieldLabel
                  :label="t('settings.slaAvailWarn')"
                  hint-key="settings.fieldHints.slaAvailWarn"
                />
              </template>
            </VTextField>
          </VCol>
          <VCol
            cols="12"
            md="6"
          >
            <VTextField
              v-model.number="envSla.availabilityCritPercent"
              type="number"
              :disabled="!auth.isAdmin"
              hide-details="auto"
              :rules="slaPercentRules"
            >
              <template #label>
                <TaraFieldLabel
                  :label="t('settings.slaAvailCrit')"
                  hint-key="settings.fieldHints.slaAvailCrit"
                />
              </template>
            </VTextField>
          </VCol>
          <VCol
            cols="12"
            md="6"
          >
            <VTextField
              v-model.number="envSla.latencyP95WarnMs"
              type="number"
              :disabled="!auth.isAdmin"
              hide-details="auto"
              :rules="slaLatencyRules"
            >
              <template #label>
                <TaraFieldLabel
                  :label="t('settings.slaP95Warn')"
                  hint-key="settings.fieldHints.slaP95Warn"
                />
              </template>
            </VTextField>
          </VCol>
          <VCol
            cols="12"
            md="6"
          >
            <VTextField
              v-model.number="envSla.latencyP95CritMs"
              type="number"
              :disabled="!auth.isAdmin"
              hide-details="auto"
              :rules="slaLatencyRules"
            >
              <template #label>
                <TaraFieldLabel
                  :label="t('settings.slaP95Crit')"
                  hint-key="settings.fieldHints.slaP95Crit"
                />
              </template>
            </VTextField>
          </VCol>
        </VRow>
        <p
          v-if="environmentId"
          class="text-caption text-medium-emphasis mt-2"
        >
          {{ t('settings.slaEffectivePreview', {
            avail: effectivePreview.availabilityWarnPercent,
            crit: effectivePreview.availabilityCritPercent,
          }) }}
        </p>

        <VDivider class="my-4" />
        <h3 class="text-h6 mb-2">
          {{ t('settings.slaAlertTitle') }}
        </h3>
        <p class="text-body-2 text-medium-emphasis mb-3">
          {{ t('settings.slaAlertHint') }}
        </p>
        <VSwitch
          v-model="form.slaAlert!.enabled"
          :disabled="!auth.isAdmin"
          color="primary"
          class="mb-3"
        >
          <template #label>
            <TaraFieldLabel
              :label="t('settings.slaAlertEnabled')"
              hint-key="settings.fieldHints.slaAlertEnabled"
            />
          </template>
        </VSwitch>
        <VSwitch
          v-model="form.slaAlert!.dispatchFromServer"
          :disabled="!auth.isAdmin"
          color="primary"
          class="mb-3"
        >
          <template #label>
            <TaraFieldLabel
              :label="t('settings.slaAlertServerDispatch')"
              hint-key="settings.fieldHints.slaAlertServerDispatch"
            />
          </template>
        </VSwitch>
        <VTextField
          v-model="form.slaAlert!.webhookUrl"
          :disabled="!auth.isAdmin"
          class="mb-3"
          hide-details="auto"
          :rules="httpsUrlOptional"
          :maxlength="TARA_LIMITS.webhookUrl"
        >
          <template #label>
            <TaraFieldLabel
              :label="t('settings.slaAlertWebhook')"
              hint-key="settings.fieldHints.slaAlertWebhook"
            />
          </template>
        </VTextField>
        <VTextField
          v-model="form.slaAlert!.webhookSecret"
          :disabled="!auth.isAdmin"
          type="password"
          :hint="t('settings.slaAlertSecretHint')"
          persistent-hint
          class="mb-3"
          hide-details="auto"
          :rules="[maxLength(TARA_LIMITS.webhookSecret)]"
          :maxlength="TARA_LIMITS.webhookSecret"
        >
          <template #label>
            <TaraFieldLabel
              :label="t('settings.slaAlertSecret')"
              hint-key="settings.fieldHints.slaAlertSecret"
            />
          </template>
        </VTextField>
        <VTextField
          v-model.number="form.slaAlert!.alertAfterMinutes"
          type="number"
          :disabled="!auth.isAdmin"
          class="mb-3"
          hide-details="auto"
          :rules="integerBetween(1, 10_080)"
        >
          <template #label>
            <TaraFieldLabel
              :label="t('settings.slaAlertMinutes')"
              hint-key="settings.fieldHints.slaAlertMinutes"
            />
          </template>
        </VTextField>
        <TaraActionButton
          v-if="auth.isAdmin"
          action="submit"
          size="small"
          class="mb-4"
          @click="testWebhook"
        >
          {{ t('settings.slaAlertTest') }}
        </TaraActionButton>
        <VAlert
          v-if="webhookTestMessage"
          type="info"
          density="compact"
          class="mb-4"
          role="status"
          aria-live="polite"
        >
          {{ webhookTestMessage }}
        </VAlert>

        <div class="d-flex justify-end mt-4">
          <TaraActionButton
            v-if="auth.isAdmin"
            action="save"
            :loading="saving"
            @click="save"
          >
            {{ t('settings.save') }}
          </TaraActionButton>
        </div>
        </VForm>
      </template>
  </TaraPageCard>
</template>