<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useTaraPublishContext } from '@/composables/taraPublishContext'

const props = withDefaults(defineProps<{
  compact?: boolean
}>(), {
  compact: false,
})

const emit = defineEmits<{
  published: []
}>()

const { t } = useI18n()
const auth = useAuthStore()
const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()
const publish = useTaraPublishContext()

/** Nested refs on `publish` are not unwrapped in templates — use explicit computeds. */
const publishBusy = computed(() => publish.busy.value)
const canRunPublishActions = computed(() => !!environmentId.value && !publishBusy.value)
const isProduction = computed(() => publish.isProduction.value)
const publishPlan = computed(() => publish.plan.value)
const pendingApprovals = computed(() => publish.pendingApprovals.value)
const selectedApprovalId = computed({
  get: () => publish.selectedApprovalId.value,
  set: (v: string | null) => { publish.selectedApprovalId.value = v },
})

const successText = computed(() => {
  switch (publish.lastSuccess.value) {
    case 'valid': return t('publish.validOk')
    case 'plan': return t('publish.planOk')
    case 'approval': return t('publish.approvalCreated')
    case 'published': return t('publish.publishedOk')
    case 'rollback': return t('publish.rollbackOk')
    default: return ''
  }
})

const errorText = computed(() => {
  if (publish.lastError.value === 'approval-required')
    return t('publish.approvalRequired')
  return publish.lastError.value
})

async function onPublish() {
  if (!environmentId.value)
    return
  const result = await publish.publishSnapshot(environmentId.value)
  if (result)
    emit('published')
}

async function init() {
  if (!environmentId.value || !auth.isAdmin)
    return
  await publish.refreshApprovals(environmentId.value)
}

whenReady(init)
watchEnvironment(init)

onMounted(() => publish.resetBusy())
</script>

<template>
  <VCard
    v-if="auth.isAdmin"
    variant="outlined"
    class="mt-4"
  >
    <VCardTitle class="text-subtitle-1">
      {{ t('publish.title') }}
    </VCardTitle>
    <VCardText>
      <VAlert
        type="info"
        variant="tonal"
        class="mb-3"
        density="compact"
      >
        {{ isProduction ? t('publish.productionFlowHint') : t('publish.flowHint') }}
      </VAlert>
      <VAlert
        v-if="isProduction"
        type="warning"
        variant="tonal"
        class="mb-3"
        density="compact"
      >
        {{ t('publish.productionHint') }}
      </VAlert>
      <VAlert
        v-if="errorText"
        type="error"
        variant="tonal"
        class="mb-3"
        density="compact"
      >
        {{ errorText }}
      </VAlert>
      <VAlert
        v-if="successText"
        type="success"
        variant="tonal"
        class="mb-3"
        density="compact"
      >
        {{ successText }}
      </VAlert>

      <div class="d-flex flex-wrap gap-2 mb-3">
        <TaraBtnTonal
          :loading="publish.isActionBusy('validate')"
          :disabled="!canRunPublishActions"
          @click="environmentId && publish.validate(environmentId)"
        >
          {{ t('publish.validate') }}
        </TaraBtnTonal>
        <TaraBtnSecondary
          v-if="!compact"
          size="small"
          :loading="publish.isActionBusy('plan')"
          :disabled="!canRunPublishActions"
          @click="environmentId && publish.loadPlan(environmentId)"
        >
          {{ t('publish.plan') }}
        </TaraBtnSecondary>
        <TaraBtnSave
          size="small"
          :loading="publish.isActionBusy('publish')"
          :disabled="!canRunPublishActions"
          @click="onPublish"
        >
          {{ t('publish.snapshot') }}
        </TaraBtnSave>
      </div>

      <div
        v-if="publishPlan && !compact"
        class="text-body-2 mb-3"
      >
        <p class="text-medium-emphasis mb-2">
          {{ t('publish.planExplain') }}
        </p>
        <div v-if="publishPlan.nextVersion">
          <strong>{{ t('publish.nextVersion') }}:</strong> {{ publishPlan.nextVersion }}
        </div>
        <div
          v-if="publishPlan.sha256Preview"
          class="text-break text-medium-emphasis"
        >
          <strong>{{ t('publish.shaPreview') }}:</strong>
          {{ publishPlan.sha256Preview }}
        </div>
        <ul
          v-if="publishPlan.validationErrors?.length"
          class="mt-2"
        >
          <li
            v-for="(err, i) in publishPlan.validationErrors"
            :key="i"
          >
            {{ err }}
          </li>
        </ul>
      </div>

      <template v-if="isProduction">
        <VDivider class="my-3" />
        <div class="text-body-2 mb-2">
          {{ t('publish.approvalSection') }}
        </div>
        <div class="d-flex flex-wrap gap-2 align-center">
          <VSelect
            v-model="selectedApprovalId"
            :items="pendingApprovals"
            item-title="approvalId"
            item-value="approvalId"
            density="compact"
            style="min-width: 16rem; max-width: 100%;"
            hide-details
            :no-data-text="t('publish.noPendingApproval')"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('publish.selectApproval')"
                hint-key="publish.fieldHints.selectApproval"
              />
            </template>
          </VSelect>
          <TaraBtnTonal
            :loading="publish.isActionBusy('approval')"
            :disabled="!canRunPublishActions"
            @click="environmentId && publish.createApproval(environmentId)"
          >
            {{ t('publish.createApproval') }}
          </TaraBtnTonal>
          <TaraBtnCancel
            size="small"
            :disabled="!canRunPublishActions"
            @click="environmentId && publish.refreshApprovals(environmentId)"
          >
            {{ t('publish.refreshApprovals') }}
          </TaraBtnCancel>
        </div>
      </template>
    </VCardText>
  </VCard>
</template>