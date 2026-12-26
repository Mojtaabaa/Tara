<script setup lang="ts">
import { USER_GUIDE_URL } from '@/constants/userGuide'

const props = defineProps<{
  guideAnchor: string
  textKey: string
}>()

const { t } = useI18n()
const href = computed(() => `${USER_GUIDE_URL}${props.guideAnchor}`)
</script>

<template>
  <VExpansionPanels
    variant="accordion"
    class="mb-4 tara-console-help"
  >
    <VExpansionPanel>
      <VExpansionPanelTitle class="text-body-2 py-2 min-height-auto">
        <VIcon
          icon="ri-information-line"
          size="18"
          class="me-2 text-medium-emphasis"
        />
        {{ t('consoleHelp.toggle') }}
      </VExpansionPanelTitle>
      <VExpansionPanelText class="text-body-2">
        <span>{{ t(textKey) }}</span>
        <VBtn
          class="ms-2 mt-1 mt-sm-0"
          size="x-small"
          variant="outlined"
          :href="href"
          target="_blank"
          rel="noopener"
        >
          {{ t('dashboard.readStep') }}
        </VBtn>
      </VExpansionPanelText>
    </VExpansionPanel>
  </VExpansionPanels>
</template>

<style scoped>
.tara-console-help :deep(.v-expansion-panel-text__wrapper) {
  padding-block: 8px 12px;
}
</style>