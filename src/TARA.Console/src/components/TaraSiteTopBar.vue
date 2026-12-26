<script setup lang="ts">
import TaraBrandLogo from '@/components/branding/TaraBrandLogo.vue'

defineProps<{
  showHealth?: boolean
}>()
</script>

<template>
  <header class="tara-site-top-bar">
    <RouterLink to="/" class="tara-site-top-bar__logo">
      <TaraBrandLogo variant="horizontal" locale="fa" />
    </RouterLink>
    <VSpacer />
    <VBtn
      v-if="showHealth"
      variant="text"
      size="small"
      :to="{ name: 'health' }"
    >
      {{ $t('health.menu') }}
    </VBtn>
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