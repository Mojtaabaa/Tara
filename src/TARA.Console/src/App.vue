<script setup lang="ts">
import { useTheme } from 'vuetify'
import ScrollToTop from '@core/components/ScrollToTop.vue'
import initCore from '@core/initCore'
import { initConfigStore, useConfigStore } from '@core/stores/config'
import { hexToRgb } from '@core/utils/colorConverter'

const { global } = useTheme()
const { t } = useI18n()

// Sync current theme with initial loader theme
initCore()
initConfigStore()

const configStore = useConfigStore()
</script>

<template>
  <VLocaleProvider :rtl="configStore.isAppRTL">
    <!-- Required to set the background color of active nav link based on currently active global theme's primary -->
    <VApp :style="`--v-global-theme-primary: ${hexToRgb(global.current.value.colors.primary)}`">
      <a class="tara-skip-link" href="#main-content">
        {{ t('a11y.skipToContent') }}
      </a>
      <RouterView />

      <TaraNotifyHost />
      <TaraUnsavedChangesHost />
      <ScrollToTop />
    </VApp>
  </VLocaleProvider>
</template>
