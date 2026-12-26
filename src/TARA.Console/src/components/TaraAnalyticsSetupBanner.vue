<script setup lang="ts">
import { USER_GUIDE_URL } from '@/constants/userGuide'

defineProps<{
  compact?: boolean
}>()

const { t } = useI18n()
const dismissed = ref(false)

const techGuideUrl = `${USER_GUIDE_URL}#scenario-what-tech-does`

onMounted(() => {
  dismissed.value = sessionStorage.getItem('tara-analytics-banner-dismiss') === '1'
})

function dismiss() {
  sessionStorage.setItem('tara-analytics-banner-dismiss', '1')
  dismissed.value = true
}

function copyRequest() {
  const text = t('analyticsSetup.techRequest')
  if (navigator.clipboard?.writeText)
    navigator.clipboard.writeText(text)
}
</script>

<template>
  <VAlert
    v-if="!dismissed"
    type="info"
    variant="tonal"
    class="mb-4"
    :density="compact ? 'compact' : 'default'"
    closable
    @click:close="dismiss"
  >
    <div class="text-subtitle-2 mb-1">
      {{ t('analyticsSetup.title') }}
    </div>
    <p class="text-body-2 mb-2">
      {{ t('analyticsSetup.body') }}
    </p>
    <ul class="text-body-2 ps-4 mb-2">
      <li>{{ t('analyticsSetup.itemProxy') }}</li>
      <li>{{ t('analyticsSetup.itemUntil') }}</li>
    </ul>
    <div class="d-flex flex-wrap gap-2">
      <VBtn
        size="small"
        variant="outlined"
        :href="techGuideUrl"
        target="_blank"
        rel="noopener"
      >
        {{ t('analyticsSetup.techGuide') }}
      </VBtn>
      <VBtn
        size="small"
        variant="tonal"
        @click="copyRequest"
      >
        {{ t('analyticsSetup.copyRequest') }}
      </VBtn>
    </div>
  </VAlert>
</template>