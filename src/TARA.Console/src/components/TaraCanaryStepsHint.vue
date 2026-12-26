<script setup lang="ts">
const emit = defineEmits<{
  applyWeight: [percent: number]
}>()

const { t } = useI18n()

const steps = [
  { percent: 5, key: 'step5' },
  { percent: 25, key: 'step25' },
  { percent: 50, key: 'step50' },
  { percent: 100, key: 'step100' },
]
</script>

<template>
  <VCard
    variant="tonal"
    class="mb-4"
  >
    <VCardTitle class="text-subtitle-1">
      {{ t('releases.stepsTitle') }}
    </VCardTitle>
    <VCardText>
      <p class="text-body-2 text-medium-emphasis mb-3">
        {{ t('releases.stepsHint') }}
      </p>
      <VList density="compact">
        <VListItem
          v-for="step in steps"
          :key="step.percent"
        >
          <VListItemTitle>{{ t(`releases.${step.key}`) }}</VListItemTitle>
          <template #append>
            <VBtn
              size="x-small"
              variant="outlined"
              @click="emit('applyWeight', step.percent)"
            >
              {{ step.percent }}%
            </VBtn>
          </template>
        </VListItem>
      </VList>
    </VCardText>
  </VCard>
</template>