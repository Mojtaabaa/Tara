import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { useAuthStore } from '@/stores/auth'
import { $api } from '@/utils/api'

export const useLinkCapabilitiesStore = defineStore('tara-link-capabilities', () => {
  const auth = useAuthStore()
  const enabled = ref(false)
  const permissions = ref<string[]>([])
  const features = ref<Record<string, boolean>>({})
  const loaded = ref(false)
  const loading = ref(false)
  let lastToken: string | null = null
  let inflight: Promise<void> | null = null

  async function ensureLoaded(force = false) {
    const token = auth.accessToken ?? null
    if (!token) {
      enabled.value = false
      permissions.value = []
      features.value = {}
      loaded.value = false
      lastToken = null
      return
    }
    if (!force && loaded.value && lastToken === token)
      return
    if (inflight)
      return inflight

    inflight = (async () => {
      loading.value = true
      try {
        const response = await $api<{ enabled: boolean; permissions: string[]; features?: Record<string, boolean> }>('/link-capabilities')
        enabled.value = !!response.enabled
        permissions.value = response.permissions ?? []
        features.value = response.features ?? {}
        loaded.value = true
        lastToken = token
      }
      catch {
        enabled.value = false
        permissions.value = []
        features.value = {}
        loaded.value = true
        lastToken = token
      }
      finally {
        loading.value = false
      }
    })()

    try {
      await inflight
    }
    finally {
      inflight = null
    }
  }

  function can(permission: string) {
    return enabled.value && permissions.value.includes(permission)
  }

  function feature(name: string) {
    return enabled.value && features.value[name] === true
  }

  const hasAny = computed(() => enabled.value && permissions.value.length > 0)

  return { enabled, permissions, features, loaded, loading, hasAny, ensureLoaded, can, feature }
})
