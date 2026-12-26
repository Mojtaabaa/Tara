<script setup lang="ts">
defineOptions({ inheritAttrs: false })

withDefaults(defineProps<{
  disabled?: boolean
  size?: 'x-small' | 'small' | 'default' | 'large'
}>(), {
  size: 'default',
})
</script>

<template>
  <VBtn
    variant="text"
    color="secondary"
    :size="size"
    :disabled="disabled"
    v-bind="$attrs"
  >
    <slot />
  </VBtn>
</template>