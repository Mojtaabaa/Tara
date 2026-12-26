<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { parseApiError } from '@/utils/parseApiError'
import { useTaraFieldRules } from '@/composables/useTaraFieldRules'
import type { VForm } from 'vuetify/components/VForm'

const { t } = useI18n()
const { resourceId, validateForm, TARA_LIMITS } = useTaraFieldRules()
const releaseFormRef = ref<VForm | null>(null)
const auth = useAuthStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()

interface ReleasePolicy {
  id: string
  routeId: string
  canaryClusterId: string
  canaryWeightPercent: number
}

const policies = ref<ReleasePolicy[]>([])
const routeId = ref('')
const canaryClusterId = ref('')
const weight = ref(10)
const message = ref('')
const error = ref<string | null>(null)
const loading = ref(false)
const saving = ref(false)

async function load() {
  if (!environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    policies.value = await $api(`/environments/${environmentId.value}/releases`)
  }
  catch (e) {
    error.value = parseApiError(e)
    policies.value = []
  }
  finally {
    loading.value = false
  }
}

async function save() {
  if (!auth.isAdmin || !environmentId.value)
    return
  if (!(await validateForm(releaseFormRef.value))) {
    error.value = t('validation.formInvalid')
    return
  }
  if (weight.value < 0 || weight.value > TARA_LIMITS.weightMax) {
    error.value = t('validation.between', { min: 0, max: TARA_LIMITS.weightMax })
    return
  }
  saving.value = true
  error.value = null
  try {
    await $api(`/environments/${environmentId.value}/releases`, {
      method: 'PUT',
      body: {
        routeId: routeId.value.trim(),
        canaryClusterId: canaryClusterId.value.trim(),
        canaryWeightPercent: weight.value,
      },
    })
    message.value = t('releases.saved')
    await load()
  }
  catch (e) {
    error.value = parseApiError(e)
  }
  finally {
    saving.value = false
  }
}

async function rollback(route: string) {
  if (!auth.isAdmin || !environmentId.value)
    return
  loading.value = true
  error.value = null
  try {
    const res = await $api<{ publishedVersion?: number }>(
      `/environments/${environmentId.value}/releases/${encodeURIComponent(route)}/rollback`,
      { method: 'POST' },
    )
    message.value = res.publishedVersion
      ? `${t('releases.rolledBack')} (v${res.publishedVersion})`
      : t('releases.rolledBack')
    await load()
  }
  catch (e) {
    error.value = parseApiError(e)
  }
  finally {
    loading.value = false
  }
}

whenReady(load)
watchEnvironment(load)
</script>

<template>
  <TaraEnvironmentBar />
  <TaraConsoleHelp
    guide-anchor="#scenario-step-release"
    text-key="consoleHelp.releases"
  />
  <VAlert
    v-if="message"
    type="success"
    variant="tonal"
    class="mb-4"
    closable
    @click:close="message = ''"
  >
    {{ message }}
  </VAlert>
  <VAlert
    v-if="error"
    type="error"
    variant="tonal"
    class="mb-4"
    closable
    @click:close="error = null"
  >
    {{ error }}
  </VAlert>
  <TaraCanaryStepsHint
    v-if="auth.isAdmin"
    @apply-weight="(p) => { weight = p }"
  />
  <TaraPageCard
    v-if="auth.isAdmin"
    :title="t('releases.formTitle')"
    :subtitle="t('releases.formHint')"
    class="mb-4"
  >
    <VForm
      ref="releaseFormRef"
      @submit.prevent="save"
    >
      <VTextField
        v-model="routeId"
        :hint="t('releases.routeIdHint')"
        persistent-hint
        hide-details="auto"
        :rules="resourceId"
        :maxlength="TARA_LIMITS.resourceId"
        class="mb-3"
      >
      <template #label>
        <TaraFieldLabel
          :label="t('releases.routeId')"
          hint-key="releases.fieldHints.routeId"
        />
      </template>
    </VTextField>
      <VTextField
        v-model="canaryClusterId"
        :hint="t('releases.canaryClusterHint')"
        persistent-hint
        hide-details="auto"
        :rules="resourceId"
        :maxlength="TARA_LIMITS.resourceId"
        class="mb-3"
      >
      <template #label>
        <TaraFieldLabel
          :label="t('releases.canaryCluster')"
          hint-key="releases.fieldHints.canaryCluster"
        />
      </template>
    </VTextField>
      <div class="d-flex align-center gap-2 mb-2">
        <span class="text-body-2">{{ t('releases.weight') }}</span>
        <TaraFieldHelp hint-key="releases.fieldHints.weight" />
      </div>
      <VSlider
        v-model="weight"
        :min="0"
        :max="100"
        class="mb-4"
        thumb-label
      />
      <TaraBtnSave
        :loading="saving"
        @click="save"
      >
        {{ t('releases.save') }}
      </TaraBtnSave>
    </VForm>
  </TaraPageCard>
  <TaraPageCard
    :title="t('releases.policiesTitle')"
    :subtitle="t('releases.subtitle')"
    :loading="loading"
  >
    <template #actions>
      <TaraBtnTonal
        :loading="loading"
        prepend-icon="ri-refresh-line"
        @click="load"
      >
        {{ t('releases.refresh') }}
      </TaraBtnTonal>
    </template>
    <VList
      v-if="policies.length"
      lines="two"
    >
      <VListItem
        v-for="p in policies"
        :key="p.id"
      >
        <VListItemTitle>{{ p.routeId }}</VListItemTitle>
        <VListItemSubtitle>
          {{ p.canaryClusterId }} — {{ p.canaryWeightPercent }}%
        </VListItemSubtitle>
        <template
          v-if="auth.isAdmin"
          #append
        >
          <VBtn
            size="small"
            variant="tonal"
            :loading="loading"
            @click="rollback(p.routeId)"
          >
            {{ t('releases.rollback') }}
          </VBtn>
        </template>
      </VListItem>
    </VList>
    <TaraEmptyState
      v-else-if="!loading"
      icon="ri-percent-line"
      :title="t('releases.empty')"
      :description="t('releases.emptyHint')"
    >
      <template
        v-if="auth.isAdmin"
        #action
      >
        <VBtn
          variant="tonal"
          :to="{ name: 'routes' }"
        >
          {{ t('releases.goRoutes') }}
        </VBtn>
      </template>
    </TaraEmptyState>
  </TaraPageCard>
</template>