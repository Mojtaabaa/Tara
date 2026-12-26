<script setup lang="ts">
defineProps<{
  label: string
  hintKey?: string
}>()
</script>

<template>
  <span class="d-inline-flex align-center flex-wrap gap-1">
    <span>{{ label }}</span>
    <TaraFieldHelp
      v-if="hintKey"
      :hint-key="hintKey"
    />
  </span>
</template>