<script setup lang="ts">
withDefaults(defineProps<{
  icon?: string
  title?: string
  description?: string
}>(), {
  icon: 'ri-inbox-line',
})
</script>

<template>
  <div class="tara-empty-state text-center pa-8">
    <VIcon
      :icon="icon"
      size="48"
      class="text-disabled mb-3"
    />
    <p
      v-if="title"
      class="text-subtitle-1 font-weight-medium mb-2"
    >
      {{ title }}
    </p>
    <p
      v-if="description"
      class="text-body-2 text-medium-emphasis mb-4 mx-auto"
      style="max-width: 28rem;"
    >
      {{ description }}
    </p>
    <div
      v-if="$slots.action"
      class="d-flex justify-center flex-wrap gap-2"
    >
      <slot name="action" />
    </div>
  </div>
</template>