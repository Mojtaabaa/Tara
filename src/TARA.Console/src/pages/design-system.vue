<script setup lang="ts">
import { useTaraNotify } from '@/composables/useTaraNotify'
import { actionMap, type TaraAction } from '@/design-system/actions'
import { staticPrimaryColor } from '@/design-system/tokens/colors'
import { radius, spacing, zIndex } from '@/design-system/tokens/metrics'
import { typography } from '@/design-system/tokens/typography'

definePage({
  meta: {
    requiresAdmin: true,
  },
})

const { t } = useI18n()
const notify = useTaraNotify()
const sampleSearch = ref('')

const actionKeys = Object.keys(actionMap) as TaraAction[]
const statuses = ['Active', 'Enabled', 'Pending', 'Draining', 'Healthy', 'Degraded', 'Unhealthy', 'Draft', 'Published', 'Archived', 'Error', 'Disabled']
const dialogOpen = ref(false)
const confirmOpen = ref(false)

const palette = [
  { name: 'primary', color: 'primary' },
  { name: 'secondary', color: 'secondary' },
  { name: 'success', color: 'success' },
  { name: 'info', color: 'info' },
  { name: 'warning', color: 'warning' },
  { name: 'error', color: 'error' },
]
</script>

<template>
  <TaraPageCard
    :title="t('designSystem.title')"
    :subtitle="t('designSystem.subtitle')"
  >
    <VAlert
      type="info"
      variant="tonal"
      class="mb-4"
      role="status"
    >
      {{ t('designSystem.adminOnlyHint') }}
    </VAlert>

    <TaraFormSection :title="t('designSystem.sections.colors')" :divider="false">
      <div class="d-flex flex-wrap gap-3">
        <div
          v-for="item in palette"
          :key="item.color"
          class="d-flex flex-column align-center gap-1"
        >
          <div
            class="rounded-lg"
            :style="{ width: '64px', height: '64px', backgroundColor: `rgb(var(--v-theme-${item.color}))` }"
          />
          <code>{{ item.name }}</code>
        </div>
        <div class="d-flex flex-column align-center gap-1">
          <div
            class="rounded-lg border"
            :style="{ width: '64px', height: '64px', backgroundColor: 'rgb(var(--v-theme-surface))' }"
          />
          <code>surface</code>
        </div>
        <div class="d-flex flex-column align-center gap-1">
          <div
            class="rounded-lg border"
            :style="{ width: '64px', height: '64px', backgroundColor: 'rgb(var(--v-theme-background))' }"
          />
          <code>background</code>
        </div>
      </div>
      <p class="text-caption text-medium-emphasis mt-2 mb-0">
        primary token: <code>{{ staticPrimaryColor }}</code> · spacing scale: {{ Object.values(spacing).join(', ') }} ·
        radius: {{ Object.values(radius).join(', ') }} · z-index dialog: {{ zIndex.dialog }} ·
        font: {{ typography.fontFamily }}
      </p>
    </TaraFormSection>

    <TaraFormSection :title="t('designSystem.sections.typography')">
      <div class="d-flex flex-column gap-1">
        <div class="text-h4">عنوان H4 / Heading H4</div>
        <div class="text-h6">عنوان H6 / Heading H6</div>
        <div class="text-subtitle-1">متن زیرعنوان / Subtitle</div>
        <div class="text-body-1">متن بدنه فارسی و English LTR mixing</div>
        <div class="text-caption text-medium-emphasis">توضیح کوچک / Caption</div>
      </div>
    </TaraFormSection>

    <TaraFormSection :title="t('designSystem.sections.actions')">
      <div class="d-flex flex-wrap gap-2">
        <TaraActionButton
          v-for="action in actionKeys"
          :key="action"
          :action="action"
          size="small"
        />
        <TaraIconButton
          icon="ri-settings-3-line"
          :aria-label="t('actions.more')"
        />
        <TaraActionButton
          action="delete"
          size="small"
          hide-label
        />
      </div>
    </TaraFormSection>

    <TaraFormSection :title="t('designSystem.sections.statuses')">
      <div class="d-flex flex-wrap gap-2">
        <TaraStatusBadge
          v-for="status in statuses"
          :key="status"
          :status="status"
        />
      </div>
    </TaraFormSection>

    <TaraFormSection :title="t('designSystem.sections.forms')">
      <VRow>
        <VCol cols="12" md="4">
          <VTextField
            :label="t('designSystem.sampleField')"
            :placeholder="t('designSystem.samplePlaceholder')"
            :hint="t('designSystem.sampleHint')"
            persistent-hint
            :rules="[v => !!v || t('validation.required')]"
          >
            <template #label>
              <TaraFieldLabel
                :label="t('designSystem.sampleField')"
                hint-key="designSystem.sampleHint"
              />
            </template>
          </VTextField>
        </VCol>
        <VCol cols="12" md="4">
          <VSelect
            :items="['Option A', 'Option B']"
            :label="t('designSystem.sampleSelect')"
          />
        </VCol>
        <VCol cols="12" md="4">
          <TaraSearchBox
            v-model="sampleSearch"
            :label="t('actions.search')"
            :placeholder="t('designSystem.samplePlaceholder')"
          />
        </VCol>
      </VRow>
    </TaraFormSection>

    <TaraFormSection :title="t('designSystem.sections.states')">
      <VRow>
        <VCol cols="12" md="4">
          <TaraLoadingState variant="skeleton" />
        </VCol>
        <VCol cols="12" md="4">
          <TaraEmptyState
            variant="no-results"
            :title="t('common.noResults')"
            :description="t('designSystem.emptyDescription')"
          />
        </VCol>
        <VCol cols="12" md="4">
          <TaraErrorState
            :message="t('designSystem.errorMessage')"
            @retry="() => {}"
          />
        </VCol>
      </VRow>
    </TaraFormSection>

    <TaraFormSection :title="t('designSystem.sections.feedback')">
      <div class="d-flex flex-wrap gap-2">
        <TaraActionButton
          action="confirm"
          size="small"
          @click="notify.success(t('designSystem.demoSuccess'))"
        />
        <TaraActionButton
          action="warning"
          size="small"
          @click="notify.warning(t('designSystem.demoWarning'))"
        />
        <TaraActionButton
          action="close"
          variant="outlined"
          size="small"
          @click="notify.error(t('designSystem.demoError'))"
        />
        <TaraActionButton
          action="view"
          size="small"
          @click="dialogOpen = true"
        >
          {{ t('designSystem.openDialog') }}
        </TaraActionButton>
        <TaraActionButton
          action="delete"
          size="small"
          @click="confirmOpen = true"
        >
          {{ t('designSystem.openConfirm') }}
        </TaraActionButton>
      </div>
    </TaraFormSection>

    <TaraFormSection :title="t('designSystem.sections.table')">
      <TaraDataTable
        :headers="[
          { title: t('links.table.title'), key: 'name' },
          { title: t('links.table.status'), key: 'status' },
        ]"
        :items="[
          { id: 1, name: 'Route A', status: 'Published' },
          { id: 2, name: 'Route B', status: 'Draft' },
        ]"
        :mobile="false"
        item-value="id"
        :items-per-page="-1"
        hide-default-footer
      >
        <template #item.status="{ item }">
          <TaraStatusBadge :status="item.status" />
        </template>
      </TaraDataTable>
    </TaraFormSection>

    <TaraFormSection :title="t('designSystem.sections.dialogs')">
      <div class="d-flex flex-wrap gap-2">
        <TaraActionButton
          action="edit"
          variant="outlined"
          size="small"
          @click="dialogOpen = true"
        >
          {{ t('designSystem.openFormDialog') }}
        </TaraActionButton>
      </div>
    </TaraFormSection>
  </TaraPageCard>

  <TaraDialog
    v-model="dialogOpen"
    :title="t('designSystem.formDialogTitle')"
    :subtitle="t('designSystem.formDialogSubtitle')"
    icon="ri-edit-line"
    type="form"
  >
    <VTextField
      :label="t('designSystem.sampleField')"
      :placeholder="t('designSystem.samplePlaceholder')"
    />
    <template #actions>
      <TaraActionButton action="cancel" @click="dialogOpen = false" />
      <TaraActionButton action="save" @click="dialogOpen = false" />
    </template>
  </TaraDialog>

  <TaraConfirmDialog
    v-model="confirmOpen"
    :title="t('designSystem.confirmTitle')"
    :message="t('designSystem.confirmMessage')"
    entity-name="route-example"
    action="delete"
    @confirm="confirmOpen = false"
  />
</template>
