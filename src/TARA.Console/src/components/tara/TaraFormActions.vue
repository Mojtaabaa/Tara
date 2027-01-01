<script setup lang="ts">
withDefaults(defineProps<{
  align?: 'start' | 'end'
}>(), {
  align: 'end',
})
</script>

<template>
  <div
    class="tara-form-actions d-flex flex-wrap gap-2 align-center"
    :class="align === 'end' ? 'justify-end' : 'justify-start'"
  >
    <slot />
  </div>
</template>

<style scoped>
@media (max-width: 599.98px) {
  .tara-form-actions {
    flex-direction: column-reverse;
    align-items: stretch;
  }

  .tara-form-actions :deep(.v-btn) {
    width: 100%;
    min-block-size: 44px;
  }
}
</style>
