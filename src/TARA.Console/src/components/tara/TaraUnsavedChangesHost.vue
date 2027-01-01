<script setup lang="ts">
import { resolveUnsavedConfirmation, useTaraUnsavedState } from '@/composables/useTaraUnsavedChangesGuard'

const state = useTaraUnsavedState()
const { t } = useI18n()

const visible = computed({
  get: () => state.value.visible,
  set: (value: boolean) => {
    if (!value)
      resolveUnsavedConfirmation(false)
  },
})

function stay() {
  resolveUnsavedConfirmation(false)
}

function leave() {
  resolveUnsavedConfirmation(true)
}
</script>

<template>
  <TaraConfirmDialog
    v-model="visible"
    :title="t('common.unsavedChanges')"
    :message="t('common.unsavedChanges')"
    :confirm-label="t('actions.back')"
    :cancel-label="t('actions.cancel')"
    action="warning"
    @confirm="leave"
    @cancel="stay"
  />
</template>
