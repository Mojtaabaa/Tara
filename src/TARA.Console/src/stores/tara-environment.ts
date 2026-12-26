import { defineStore } from 'pinia'

export interface TaraEnvironmentSummary {
  id: string
  name: string
  isProduction: boolean
}

const storageKey = 'tara-environment-id'

export const useTaraEnvironmentStore = defineStore('tara-environment', () => {
  const environments = ref<TaraEnvironmentSummary[]>([])
  const environmentId = ref<string | null>(null)
  const loading = ref(false)
  const error = ref<string | null>(null)
  const ready = ref(false)

  function reconcileSelection() {
    if (environments.value.length === 0) {
      environmentId.value = null
      return
    }
    const current = environmentId.value
    const stillValid = current && environments.value.some(e => e.id === current)
    if (!stillValid)
      selectEnvironment(environments.value[0].id)
  }

  async function ensureLoaded() {
    const needsFetch = !ready.value
      || environments.value.length === 0
      || !environmentId.value
    if (!needsFetch)
      return
    await refresh()
    reconcileSelection()
  }

  async function refresh() {
    loading.value = true
    error.value = null
    try {
      const list = await $api<TaraEnvironmentSummary[]>('/environments')
      environments.value = list
      const stored = localStorage.getItem(storageKey)
      if (stored && list.some(e => e.id === stored))
        environmentId.value = stored
      else if (list.length > 0)
        environmentId.value = list[0].id
      else
        environmentId.value = null
      reconcileSelection()
      ready.value = true
    }
    catch (e: unknown) {
      error.value = e instanceof Error ? e.message : String(e)
      ready.value = true
    }
    finally {
      loading.value = false
    }
  }

  function selectEnvironment(id: string) {
    if (!id)
      return
    environmentId.value = id
    localStorage.setItem(storageKey, id)
  }

  async function patchEnvironment(id: string, patch: { name?: string, isProduction?: boolean }) {
    const updated = await $api<TaraEnvironmentSummary>(`/environments/${id}`, {
      method: 'PATCH',
      body: patch,
    })
    await refresh()
    selectEnvironment(updated.id)
    return updated
  }

  async function deleteEnvironment(id: string, cascade = false) {
    await $api(`/environments/${id}`, {
      method: 'DELETE',
      query: cascade ? { cascade: 'true' } : undefined,
    })
    await refresh()
    reconcileSelection()
  }

  async function createEnvironment(name: string, isProduction = false) {
    const created = await $api<TaraEnvironmentSummary>('/environments', {
      method: 'POST',
      body: { name, isProduction },
    })
    await refresh()
    const id = (created as TaraEnvironmentSummary | undefined)?.id
    if (id)
      selectEnvironment(id)
    return created
  }

  return {
    environments,
    environmentId,
    loading,
    error,
    ready,
    ensureLoaded,
    refresh,
    selectEnvironment,
    createEnvironment,
    patchEnvironment,
    deleteEnvironment,
  }
})