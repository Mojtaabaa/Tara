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
  <TaraActionButton
    v-bind="$attrs"
    action="delete"
    :size="size"
    :loading="loading"
    :disabled="disabled"
  >
    <slot />
  </TaraActionButton>
</template>
