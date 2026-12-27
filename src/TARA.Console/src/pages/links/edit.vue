<script setup lang="ts">
const { t } = useI18n()
const route = useRoute()
const linkId = computed(() => String(route.query.id ?? ''))
</script>

<template>
  <TaraEnvironmentBar />
  <TaraPageCard :title="t('links.common.edit')" :subtitle="t('links.edit.subtitle')">
    <VAlert v-if="!linkId" type="warning" variant="tonal">{{ t('links.edit.missingId') }}</VAlert>
    <LinkForm v-else :link-id="linkId" />
  </TaraPageCard>
</template>
