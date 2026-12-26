<script setup lang="ts">
import { useAuthStore } from '@/stores/auth'
import { useTaraInboxStore } from '@/stores/inbox'

definePage({
  meta: {
    layout: 'blank',
    public: true,
  },
})

const { t } = useI18n()
const router = useRouter()
const auth = useAuthStore()
const inbox = useTaraInboxStore()
const error = ref<string | null>(null)

onMounted(async () => {
  const hash = window.location.hash.startsWith('#')
    ? window.location.hash.slice(1)
  : window.location.hash
  const params = new URLSearchParams(hash)
  const token = params.get('access_token')
  const role = params.get('role')
  const displayName = params.get('display_name')

  if (!token || !role) {
    error.value = t('login.oidcError')
    return
  }

  const name = displayName ?? role
  auth.setSession(token, role, name)
  inbox.hydrate()
  inbox.maybeEnqueueWelcome(t, name, role)
  await router.replace('/')
})
</script>

<template>
  <div class="pa-8 text-center">
    <VProgressCircular v-if="!error" indeterminate color="primary" class="mb-4" />
    <VAlert v-if="error" type="error" variant="tonal">
      {{ error }}
    </VAlert>
    <p v-else class="text-medium-emphasis">
      {{ t('login.oidcCompleting') }}
    </p>
  </div>
</template>