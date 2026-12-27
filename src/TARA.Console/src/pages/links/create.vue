<script setup lang="ts">
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'

const { t } = useI18n()
const linkCaps = useLinkCapabilitiesStore()
onMounted(() => { void linkCaps.ensureLoaded() })
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.menu.create')" :subtitle="t('links.create.subtitle')">
    <VAlert v-if="linkCaps.loaded && !linkCaps.can('links.create')" type="error" variant="tonal" data-testid="permission-denied">
      {{ t('links.common.forbidden') }}
    </VAlert>
    <LinkForm v-else-if="!linkCaps.loaded || linkCaps.can('links.create')" />
  </TaraPageCard>
</template>
