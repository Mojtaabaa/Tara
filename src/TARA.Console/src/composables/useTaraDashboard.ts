import { useAuthStore } from '@/stores/auth'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'

export interface TaraDashboardSnapshot {
  nodeCount: number
  nodesOnline: number
  destinationsHealthy: number
  destinationsTotal: number
  runtimeStale: boolean
  inMaintenance: boolean
  requestCount: number | null
  availabilityPercent: number | null
  latencyP95Ms: number | null
  analyticsUnavailable: boolean
  outboxPending: number | null
  publishMode: string | null
}

export function useTaraDashboard() {
  const auth = useAuthStore()
  const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()
  const loading = ref(false)
  const error = ref<string | null>(null)
  const snapshot = ref<TaraDashboardSnapshot | null>(null)

  async function refresh() {
    if (!environmentId.value) {
      snapshot.value = null
      return
    }
    loading.value = true
    error.value = null
    const envId = environmentId.value
    try {
      const nodesP = $api<Array<{ state: string }>>(`/environments/${envId}/nodes`)
      const healthP = $api<{
        stale: boolean
        destinations: Array<{ status: string }>
      }>(`/environments/${envId}/health`)
      const maintenanceP = $api<{ inMaintenance: boolean }>(`/environments/${envId}/maintenance/status`)
      const summaryP = $api<{
        requestCount: number
        availabilityPercent: number
        latencyP95Ms: number
      }>(`/environments/${envId}/analytics/summary`).catch(() => null)

      const integrationsP = auth.isAdmin
        ? $api<{
            outboxPending: number
            publishMode: string
          }>('/integrations/status').catch(() => null)
        : Promise.resolve(null)

      const [nodes, health, maintenance, summary, integrations] = await Promise.all([
        nodesP,
        healthP,
        maintenanceP,
        summaryP,
        integrationsP,
      ])

      const online = nodes.filter(n => n.state === 'Online').length
      const dests = health.destinations ?? []
      const healthy = dests.filter(d => d.status === 'Healthy').length

      snapshot.value = {
        nodeCount: nodes.length,
        nodesOnline: online,
        destinationsHealthy: healthy,
        destinationsTotal: dests.length,
        runtimeStale: health.stale,
        inMaintenance: maintenance.inMaintenance,
        requestCount: summary?.requestCount ?? null,
        availabilityPercent: summary?.availabilityPercent ?? null,
        latencyP95Ms: summary?.latencyP95Ms ?? null,
        analyticsUnavailable: summary === null,
        outboxPending: integrations?.outboxPending ?? null,
        publishMode: integrations?.publishMode ?? null,
      }
    }
    catch (e: unknown) {
      error.value = e instanceof Error ? e.message : String(e)
      snapshot.value = null
    }
    finally {
      loading.value = false
    }
  }

  whenReady(refresh)
  watchEnvironment(refresh)

  return { snapshot, loading, error, refresh, environmentId }
}