<script setup lang="ts">
/**
 * Material-friendly dialog: scrollable body, full-screen on small viewports for long forms.
 */
const props = withDefaults(defineProps<{
  maxWidth?: number | string
  persistent?: boolean
  /** When true (default), form dialogs use full-screen below the `sm` breakpoint. */
  adaptiveFullscreen?: boolean
}>(), {
  maxWidth: 560,
  adaptiveFullscreen: true,
})

const open = defineModel<boolean>({ required: true })

/** Same breakpoint as Vuetify `sm` / {@link useTaraResponsiveTable}. */
const smAndDown = useMediaQuery('(max-width: 599.98px)')

const fullscreen = computed(() => props.adaptiveFullscreen && smAndDown.value)
</script>

<template>
  <VDialog
    v-model="open"
    :fullscreen="fullscreen"
    :max-width="fullscreen ? undefined : maxWidth"
    :persistent="persistent"
    scrollable
    :transition="fullscreen ? 'dialog-bottom-transition' : 'dialog-transition'"
    content-class="tara-dialog-surface"
    :z-index="2400"
  >
    <slot />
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