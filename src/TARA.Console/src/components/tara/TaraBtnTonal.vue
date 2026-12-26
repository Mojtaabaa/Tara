<script setup lang="ts">
defineOptions({ inheritAttrs: false })

withDefaults(defineProps<{
  loading?: boolean
  disabled?: boolean
  size?: 'x-small' | 'small' | 'default' | 'large'
}>(), {
  size: 'small',
})
</script>

<template>
  <VBtn
    variant="tonal"
    color="primary"
    :size="size"
    :loading="loading"
    :disabled="disabled"
    v-bind="$attrs"
  >
    <slot />
  </VBtn>
</template>