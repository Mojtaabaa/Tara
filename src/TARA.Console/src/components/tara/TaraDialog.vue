<script setup lang="ts">
/**
 * Standard TARA dialog.
 * Backward compatible: without a title/actions it renders the default slot directly.
 * With a title it renders a consistent header, body, close button and optional actions footer.
 */
import { zIndex } from '@/design-system/tokens/metrics'

const props = withDefaults(defineProps<{
  maxWidth?: number | string
  persistent?: boolean
  /** When true (default), dialogs use full-screen below the `sm` breakpoint. */
  adaptiveFullscreen?: boolean
  title?: string
  subtitle?: string
  icon?: string
  type?: 'form' | 'info' | 'warning' | 'danger' | 'success'
  showClose?: boolean
  closeLabel?: string
}>(), {
  maxWidth: 560,
  adaptiveFullscreen: true,
  title: undefined,
  subtitle: undefined,
  icon: undefined,
  type: 'form',
  showClose: true,
  closeLabel: undefined,
})

const emit = defineEmits<{ close: [] }>()
const open = defineModel<boolean>({ required: true })
const { t } = useI18n()

/** Same breakpoint as Vuetify `sm` / {@link useTaraResponsiveTable}. */
const smAndDown = useMediaQuery('(max-width: 599.98px)')

const fullscreen = computed(() => props.adaptiveFullscreen && smAndDown.value)
const hasStructuredHeader = computed(() => !!(props.title || props.icon || props.subtitle))
const titleId = `tara-dialog-title-${Math.random().toString(36).slice(2, 10)}`

const semanticColor = computed(() => {
  switch (props.type) {
    case 'danger':
      return 'error'
    case 'warning':
      return 'warning'
    case 'success':
      return 'success'
    case 'info':
      return 'info'
    default:
      return 'primary'
  }
})

function close() {
  if (props.persistent)
    return
  open.value = false
  emit('close')
}
</script>

<template>
  <VDialog
    v-model="open"
    :fullscreen="fullscreen"
    :max-width="fullscreen ? undefined : props.maxWidth"
    :persistent="props.persistent"
    scrollable
    :transition="fullscreen ? 'dialog-bottom-transition' : 'dialog-transition'"
    content-class="tara-dialog-surface"
    :aria-labelledby="hasStructuredHeader ? titleId : undefined"
    :z-index="zIndex.dialog"
  >
    <template v-if="hasStructuredHeader || $slots.actions || $slots.header">
      <VCard>
        <slot name="header">
          <VCardTitle
            :id="titleId"
            class="d-flex align-start justify-space-between gap-3"
          >
            <span class="d-flex align-center gap-2 min-w-0">
              <VIcon
                v-if="props.icon"
                :icon="props.icon"
                :color="semanticColor"
                size="22"
                aria-hidden="true"
              />
              <span class="min-w-0">
                <span class="d-block text-break">{{ props.title }}</span>
                <span
                  v-if="props.subtitle"
                  class="d-block text-body-2 text-medium-emphasis font-weight-regular mt-1"
                >
                  {{ props.subtitle }}
                </span>
              </span>
            </span>
            <TaraIconButton
              v-if="props.showClose && !props.persistent"
              icon="ri-close-line"
              :aria-label="props.closeLabel ?? t('actions.close')"
              size="small"
              @click="close"
            />
          </VCardTitle>
        </slot>
        <VCardText>
          <slot />
        </VCardText>
        <TaraDialogActions v-if="$slots.actions">
          <slot name="actions" />
        </TaraDialogActions>
      </VCard>
    </template>
    <slot v-else />
  </VDialog>
</template>

<style scoped>
:global(.tara-dialog-surface) {
  margin: 12px;
}

@media (min-width: 600px) {
  :global(.tara-dialog-surface) {
    margin: 24px;
  }
}
</style>
