<script setup lang="ts">
const props = withDefaults(defineProps<{
  title?: string
  subtitle?: string
  divider?: boolean
}>(), {
  title: undefined,
  subtitle: undefined,
  divider: true,
})
</script>

<template>
  <div class="tara-form-section mb-5">
    <VDivider
      v-if="props.divider"
      class="mb-4"
    />
    <div
      v-if="props.title || props.subtitle"
      class="mb-3"
    >
      <h3
        v-if="props.title"
        class="text-subtitle-1 font-weight-medium mb-1"
      >
        {{ props.title }}
      </h3>
      <p
        v-if="props.subtitle"
        class="text-body-2 text-medium-emphasis mb-0"
      >
        {{ props.subtitle }}
      </p>
    </div>
    <slot />
  </div>
</template>
