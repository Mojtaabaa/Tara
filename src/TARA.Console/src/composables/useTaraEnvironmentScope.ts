import { useTaraEnvironmentStore } from '@/stores/tara-environment'

/** Selected management environment (replaces hard-coded dev GUID). */
export function useTaraEnvironmentScope() {
  const envStore = useTaraEnvironmentStore()
  const environmentId = computed(() => {
    const id = envStore.environmentId
    if (id)
      return id
    return envStore.environments[0]?.id ?? ''
  })

  async function whenReady(fn: () => void | Promise<void>) {
    await envStore.ensureLoaded()
    if (environmentId.value)
      await fn()
  }

  function watchEnvironment(fn: () => void | Promise<void>) {
    watch(environmentId, id => {
      if (id)
        fn()
    })
  }

  return { envStore, environmentId, whenReady, watchEnvironment }
}