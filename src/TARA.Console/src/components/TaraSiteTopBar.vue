<script setup lang="ts">
import TaraBrandLogo from '@/components/branding/TaraBrandLogo.vue'
import NavbarThemeSwitcher from '@/layouts/components/NavbarThemeSwitcher.vue'
import NavBarI18n from '@core/components/I18n.vue'
import { themeConfig } from '@themeConfig'

defineProps<{
  showHealth?: boolean
}>()
</script>

<template>
  <header class="tara-site-top-bar">
    <RouterLink to="/" class="tara-site-top-bar__logo" :aria-label="$t('a11y.homeLink')">
      <TaraBrandLogo variant="horizontal" />
    </RouterLink>
    <VSpacer />
    <VBtn
      v-if="showHealth"
      variant="text"
      size="small"
      class="me-1"
      :to="{ name: 'health' }"
    >
      {{ $t('health.menu') }}
    </VBtn>
    <NavBarI18n
      v-if="themeConfig.app.i18n.enable && themeConfig.app.i18n.langConfig?.length"
      :languages="themeConfig.app.i18n.langConfig"
    />
    <NavbarThemeSwitcher />
  </header>
</template>

<style scoped>
.tara-site-top-bar {
  display: flex;
  align-items: center;
  min-height: 56px;
  padding: 0.5rem 1.25rem;
  border-bottom: 1px solid rgba(var(--v-border-color), var(--v-border-opacity));
  background: rgb(var(--v-theme-surface));
  position: sticky;
  top: 0;
  z-index: 10;
}
.tara-site-top-bar__logo {
  text-decoration: none;
  color: inherit;
}
</style>