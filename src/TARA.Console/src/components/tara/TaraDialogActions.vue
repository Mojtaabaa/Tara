<script setup lang="ts">
/** Dialog actions: end-aligned on desktop; full-width stacked on mobile (primary on top). */
</script>

<template>
  <VCardActions class="tara-dialog-actions px-4 pb-4 pt-2">
    <VSpacer class="tara-dialog-actions__spacer" />
    <div class="tara-dialog-actions__buttons d-flex flex-wrap gap-2 align-center">
      <slot />
    </div>
  </VCardActions>
</template>

<style scoped>
@media (max-width: 599.98px) {
  .tara-dialog-actions {
    flex-direction: column;
    align-items: stretch;
  }

  .tara-dialog-actions__spacer {
    display: none;
  }

  .tara-dialog-actions__buttons {
    width: 100%;
    flex-direction: column-reverse;
    align-items: stretch;
  }

  .tara-dialog-actions__buttons :deep(.v-btn) {
    width: 100%;
    min-height: 48px;
  }
}
</style>