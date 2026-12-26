<script setup lang="ts">
const props = defineProps<{
  policy: string
}>()

const { t } = useI18n()

const titleKey = computed(() => `clusters.policyHelp.${props.policy}.title`)
const bodyKey = computed(() => `clusters.policyHelp.${props.policy}.body`)
const hasHelp = computed(() => {
  const k = `clusters.policyHelp.${props.policy}.body`
  return t(k) !== k
})
</script>

<template>
  <VAlert
    v-if="hasHelp"
    type="info"
    variant="tonal"
    density="compact"
    class="mb-4"
  >
    <div class="text-subtitle-2 font-weight-medium mb-1">
      {{ t(titleKey) }}
    </div>
    <p class="text-body-2 mb-0">
      {{ t(bodyKey) }}
    </p>
  </VAlert>
</template>