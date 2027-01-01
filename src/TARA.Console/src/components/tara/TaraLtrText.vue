<script setup lang="ts">
defineOptions({ inheritAttrs: false })
</script>

<template>
  <span
    v-bind="$attrs"
    class="tara-ltr-text"
    dir="ltr"
  >
    <slot />
  </span>
</template>
