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
  <TaraActionButton
    v-bind="$attrs"
    action="cancel"
    :size="size"
    :disabled="disabled"
  >
    <slot />
  </TaraActionButton>
</template>
