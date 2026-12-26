<script setup lang="ts">
const { t } = useI18n()
</script>

<template>
  <VAlert
    type="info"
    variant="tonal"
    class="mb-4"
  >
    <div class="text-subtitle-2 mb-1">
      {{ t('gateway.adminScenarioTitle') }}
    </div>
    <ul class="text-body-2 ps-4 mb-2">
      <li>{{ t('gateway.adminScenario1') }}</li>
      <li>{{ t('gateway.adminScenario2') }}</li>
      <li>{{ t('gateway.adminScenario3') }}</li>
    </ul>
    <p class="text-body-2 text-medium-emphasis mb-0">
      {{ t('gateway.adminScenarioFooter') }}
    </p>
  </VAlert>
</template>