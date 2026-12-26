<script setup lang="ts">
const { t } = useI18n()
</script>

<template>
  <VAlert
    type="info"
    variant="tonal"
    class="mb-4"
    density="comfortable"
  >
    <div class="text-subtitle-2 mb-1">
      {{ t('config.gitopsHelpTitle') }}
    </div>
    <p class="text-body-2 mb-0">
      {{ t('config.gitopsHelpBody') }}
    </p>
  </VAlert>
</template>