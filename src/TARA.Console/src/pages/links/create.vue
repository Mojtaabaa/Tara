<script setup lang="ts">
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'

const { t } = useI18n()
const linkCaps = useLinkCapabilitiesStore()
onMounted(() => { void linkCaps.ensureLoaded() })
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.menu.create')" :subtitle="t('links.create.subtitle')">
    <TaraPermissionGuard
      :allowed="linkCaps.can('links.create')"
      :loading="!linkCaps.loaded"
      :message="t('links.common.forbidden')"
      test-id="permission-denied"
    >
      <LinkForm />
    </TaraPermissionGuard>
  </TaraPageCard>
</template>
