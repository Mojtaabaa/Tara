<script setup lang="ts">
import {
  TECHNICAL_GUIDE_LABEL_EN,
  TECHNICAL_GUIDE_LABEL_FA,
  TECHNICAL_GUIDE_URL,
} from '@/constants/technicalGuide'

withDefaults(defineProps<{
  variant?: 'text' | 'flat' | 'tonal' | 'outlined'
  size?: 'x-small' | 'small' | 'default'
  showIcon?: boolean
}>(), {
  variant: 'text',
  size: 'small',
  showIcon: true,
})
</script>

<template>
  <VBtn
    :href="TECHNICAL_GUIDE_URL"
    target="_blank"
    rel="noopener noreferrer"
    :variant="variant"
    :size="size"
    class="technical-guide-link"
  >
    <VIcon
      v-if="showIcon"
      icon="ri-tools-line"
      start
    />
    <span class="guide-label-fa">{{ TECHNICAL_GUIDE_LABEL_FA }}</span>
    <span
      lang="en"
      dir="ltr"
      class="guide-label-en ms-1"
    >({{ TECHNICAL_GUIDE_LABEL_EN }})</span>
  </VBtn>
</template>

<style scoped>
.guide-label-en {
  unicode-bidi: isolate;
  font-family: "Segoe UI", system-ui, sans-serif;
  font-size: 0.85em;
  opacity: 0.85;
}
</style>