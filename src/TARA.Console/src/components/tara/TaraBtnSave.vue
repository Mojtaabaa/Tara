<script setup lang="ts">
defineOptions({ inheritAttrs: false })

withDefaults(defineProps<{
  loading?: boolean
  disabled?: boolean
  size?: 'x-small' | 'small' | 'default' | 'large'
}>(), {
  size: 'default',
})
</script>

<template>
  <VBtn
    color="primary"
    variant="elevated"
    :size="size"
    :loading="loading"
    :disabled="disabled"
    v-bind="$attrs"
  >
    <slot />
  </VBtn>
</template>