<script setup lang="ts">
import type { TaraAction } from '@/design-system/actions'

const props = withDefaults(defineProps<{
  title?: string
  message?: string
  entityName?: string
  confirmLabel?: string
  cancelLabel?: string
  action?: Extract<TaraAction, 'confirm' | 'delete' | 'purge' | 'restore' | 'warning' | 'archive' | 'reject'>
  loading?: boolean
  icon?: string
  ackLabel?: string
  ackRequired?: boolean
}>(), {
  title: undefined,
  message: undefined,
  entityName: undefined,
  confirmLabel: undefined,
  cancelLabel: undefined,
  action: 'confirm',
  loading: false,
  icon: undefined,
  ackLabel: undefined,
  ackRequired: false,
})

const emit = defineEmits<{ confirm: []; cancel: [] }>()
const open = defineModel<boolean>({ required: true })
const { t } = useI18n()
const ack = ref(false)

watch(open, value => {
  if (value)
    ack.value = false
})

const isDanger = computed(() => ['delete', 'purge', 'reject'].includes(props.action))
const type = computed(() => {
  if (isDanger.value)
    return 'danger'
  if (props.action === 'warning' || props.action === 'archive')
    return 'warning'
  if (props.action === 'restore')
    return 'success'
  return 'info'
})
const icon = computed(() => props.icon ?? (isDanger.value ? 'ri-delete-bin-6-line' : props.action === 'restore' ? 'ri-restart-line' : 'ri-question-line'))
const confirmText = computed(() => props.confirmLabel ?? t(`actions.${props.action}`))
const cancelText = computed(() => props.cancelLabel ?? t('actions.cancel'))
const canConfirm = computed(() => !props.loading && (!props.ackRequired || ack.value))

function confirm() {
  if (!canConfirm.value)
    return
  emit('confirm')
}

function cancel() {
  if (props.loading)
    return
  open.value = false
  emit('cancel')
}
</script>

<template>
  <TaraDialog
    v-model="open"
    :max-width="520"
    :persistent="props.loading"
    :title="props.title"
    :icon="icon"
    :type="type"
    :show-close="!props.loading"
    :close-label="t('actions.close')"
    @close="emit('cancel')"
  >
    <p
      v-if="props.message"
      class="mb-3"
    >
      {{ props.message }}
    </p>
    <VAlert
      v-if="props.entityName"
      :type="isDanger ? 'error' : props.action === 'warning' ? 'warning' : 'info'"
      variant="tonal"
      density="compact"
      class="mb-3"
    >
      {{ props.entityName }}
    </VAlert>
    <VCheckbox
      v-if="props.ackRequired && props.ackLabel"
      v-model="ack"
      hide-details
      class="mt-2"
      :label="props.ackLabel"
    />
    <template #actions>
      <TaraActionButton
        action="cancel"
        :disabled="props.loading"
        @click="cancel"
      >
        {{ cancelText }}
      </TaraActionButton>
      <TaraActionButton
        :action="props.action"
        :loading="props.loading"
        :disabled="!canConfirm"
        :label="confirmText"
        @click="confirm"
      >
        {{ confirmText }}
      </TaraActionButton>
    </template>
  </TaraDialog>
</template>
