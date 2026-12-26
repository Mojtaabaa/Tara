<script setup lang="ts">
withDefaults(defineProps<{
  title?: string
  subtitle?: string
  loading?: boolean
}>(), {
  loading: false,
})
</script>

<template>
  <VCard
    :loading="loading"
    class="mb-4"
  >
    <VCardTitle
      v-if="title || subtitle || $slots.title || $slots.actions"
      class="d-flex flex-wrap align-center justify-space-between gap-3"
    >
      <div class="min-w-0">
        <slot name="title">
          <span v-if="title">{{ title }}</span>
        </slot>
        <p
          v-if="subtitle"
          class="text-body-2 text-medium-emphasis font-weight-regular mb-0 mt-1"
        >
          {{ subtitle }}
        </p>
      </div>
      <div
        v-if="$slots.actions"
        class="d-flex flex-wrap gap-2"
      >
        <slot name="actions" />
      </div>
    </VCardTitle>
    <VCardText>
      <slot />
    </VCardText>
  </VCard>
</template>