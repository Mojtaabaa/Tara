<script setup lang="ts">
import { TARA_DEV_ENVIRONMENT_ID } from '@/constants/tara'
import { useAuthStore } from '@/stores/auth'

const { t } = useI18n()
const auth = useAuthStore()
const environmentId = TARA_DEV_ENVIRONMENT_ID
const settings = ref<Record<string, unknown> | null>(null)
const suggestions = ref<{ recommendation: string; rationale: string; confidencePercent: number }[]>([])
const remedial = ref<{ id: string; actionType: string; status: string }[]>([])
const message = ref('')

async function load() {
  settings.value = await $fetch(`/api/v1/environments/${environmentId}/intelligence/settings`)
  suggestions.value = await $fetch(`/api/v1/environments/${environmentId}/intelligence/suggestions`)
  remedial.value = await $fetch(`/api/v1/environments/${environmentId}/intelligence/remedial-actions`)
}

async function toggleKillSwitch() {
  if (!auth.isAdmin || !settings.value) return
  settings.value = await $fetch(`/api/v1/environments/${environmentId}/intelligence/settings`, {
    method: 'PUT',
    body: { killSwitchActive: !settings.value.killSwitchActive },
  })
  message.value = t('intelligence.saved')
}

onMounted(load)
</script>

<template>
  <div>
    <h1 class="text-h4 mb-4">
      {{ t('intelligence.title') }}
    </h1>
    <VAlert v-if="message" type="success" class="mb-4">
      {{ message }}
    </VAlert>
    <VBtn class="mb-4" @click="load">
      {{ t('intelligence.refresh') }}
    </VBtn>
    <VCard v-if="settings" class="mb-4">
      <VCardText>
        <div>Adaptive: {{ settings.adaptiveEnabled }} | Shadow: {{ settings.shadowMode }}</div>
        <div>Kill switch: {{ settings.killSwitchActive }} | Resource routing: {{ settings.resourceRoutingEnabled }}</div>
        <VBtn v-if="auth.isAdmin" class="mt-2" @click="toggleKillSwitch">
          {{ t('intelligence.toggleKillSwitch') }}
        </VBtn>
      </VCardText>
    </VCard>
    <h2 class="text-h6">
      {{ t('intelligence.suggestions') }}
    </h2>
    <VList>
      <VListItem v-for="(s, i) in suggestions" :key="i" :title="s.recommendation" :subtitle="s.rationale" />
    </VList>
    <h2 class="text-h6 mt-4">
      {{ t('intelligence.remedial') }}
    </h2>
    <VTable>
      <thead><tr><th>Action</th><th>Status</th></tr></thead>
      <tbody>
        <tr v-for="r in remedial" :key="r.id"><td>{{ r.actionType }}</td><td>{{ r.status }}</td></tr>
      </tbody>
    </VTable>
  </div>
</template>