<script setup lang="ts">
import { TARA_DEV_ENVIRONMENT_ID } from '@/constants/tara'
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const auth = useAuthStore()
const environmentId = TARA_DEV_ENVIRONMENT_ID
const status = ref<{ inMaintenance: boolean } | null>(null)
const reason = ref('Planned upgrade')
const hours = ref(1)
const message = ref('')

async function refresh() {
  status.value = await $fetch(`/api/v1/environments/${environmentId}/maintenance/status`)
}

async function schedule() {
  if (!auth.isAdmin) return
  const start = new Date()
  const end = new Date(start.getTime() + hours.value * 3600_000)
  await $fetch(`/api/v1/environments/${environmentId}/maintenance/windows`, {
    method: 'POST',
    body: { startsUtc: start.toISOString(), endsUtc: end.toISOString(), reason: reason.value },
  })
  message.value = t('maintenance.scheduled')
  await refresh()
}

onMounted(refresh)
</script>

<template>
  <div>
    <h1 class="text-h4 mb-4">
      {{ t('maintenance.title') }}
    </h1>
    <VAlert v-if="message" type="success" class="mb-4">
      {{ message }}
    </VAlert>
    <VCard class="mb-4 pa-4">
      <div>{{ t('maintenance.inMaintenance') }}: {{ status?.inMaintenance }}</div>
      <VBtn class="mt-2" @click="refresh">
        {{ t('maintenance.refresh') }}
      </VBtn>
    </VCard>
    <VCard v-if="auth.isAdmin" class="pa-4">
      <VTextField v-model="reason" :label="t('maintenance.reason')" class="mb-2" />
      <VSlider v-model="hours" :min="1" :max="24" :label="t('maintenance.hours')" />
      <VBtn color="primary" @click="schedule">
        {{ t('maintenance.schedule') }}
      </VBtn>
    </VCard>
  </div>
</template>