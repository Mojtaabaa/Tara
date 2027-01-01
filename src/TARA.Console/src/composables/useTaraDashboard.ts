import { useAuthStore } from '@/stores/auth'
import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useAsyncData } from '@/composables/useAsyncData'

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
  partialErrors?: string[]
}

interface DashboardNodesResponse { state: string }
interface DashboardHealthResponse { stale: boolean; destinations: Array<{ status: string }> }
interface DashboardMaintenanceResponse { inMaintenance: boolean }
interface DashboardSummaryResponse { requestCount: number; availabilityPercent: number; latencyP95Ms: number }
interface DashboardIntegrationsResponse { outboxPending: number; publishMode: string }

export function useTaraDashboard() {
  const auth = useAuthStore()
  const { environmentId } = useTaraEnvironmentScope()

  let previousSnapshot: TaraDashboardSnapshot | null = null
  let previousEnvironmentId = ''

  const key = computed(() => environmentId.value
    ? `dashboard:${environmentId.value}:${auth.userRole ?? ''}`
    : '')

  const asyncState = useAsyncData<TaraDashboardSnapshot>(
    key,
    async ({ signal }) => {
      const envId = environmentId.value
      if (!envId)
        throw new Error('No environment selected')

      if (previousEnvironmentId !== envId) {
        previousSnapshot = null
        previousEnvironmentId = envId
      }

      const request = <T>(path: string) => $api<T>(path, { signal })
      const summaryPromise = request<DashboardSummaryResponse>(`/environments/${envId}/analytics/summary`)
        .then(value => ({ value, failed: false as const }))
        .catch(() => ({ value: null, failed: true as const }))
      const integrationsPromise = auth.isAdmin
        ? request<DashboardIntegrationsResponse>('/integrations/status')
            .then(value => ({ value, failed: false as const }))
            .catch(() => ({ value: null, failed: true as const }))
        : Promise.resolve({ value: null, failed: false as const })

      const [nodesResult, healthResult, maintenanceResult, summary, integrations] = await Promise.allSettled([
        request<DashboardNodesResponse[]>(`/environments/${envId}/nodes`),
        request<DashboardHealthResponse>(`/environments/${envId}/health`),
        request<DashboardMaintenanceResponse>(`/environments/${envId}/maintenance/status`),
        summaryPromise,
        integrationsPromise,
      ])

      const nodes = nodesResult.status === 'fulfilled' ? nodesResult.value : null
      const health = healthResult.status === 'fulfilled' ? healthResult.value : null
      const maintenance = maintenanceResult.status === 'fulfilled' ? maintenanceResult.value : null
      const summaryValue = summary.status === 'fulfilled' ? summary.value : { value: null, failed: true }
      const integrationsValue = integrations.status === 'fulfilled' ? integrations.value : { value: null, failed: true }

      if (!nodes && !health && !maintenance)
        throw new Error('Dashboard metrics are temporarily unavailable.')

      const base = previousSnapshot
      const partialErrors: string[] = []
      if (!nodes)
        partialErrors.push('nodes')
      if (!health)
        partialErrors.push('health')
      if (!maintenance)
        partialErrors.push('maintenance')
      if (summaryValue.failed)
        partialErrors.push('analytics')
      if (integrationsValue.failed)
        partialErrors.push('integrations')

      const dests = health?.destinations ?? []
      const snapshot: TaraDashboardSnapshot = {
        nodeCount: nodes ? nodes.length : (base?.nodeCount ?? 0),
        nodesOnline: nodes ? nodes.filter(n => n.state === 'Online').length : (base?.nodesOnline ?? 0),
        destinationsHealthy: health ? dests.filter(d => d.status === 'Healthy').length : (base?.destinationsHealthy ?? 0),
        destinationsTotal: health ? dests.length : (base?.destinationsTotal ?? 0),
        runtimeStale: health ? health.stale : (base?.runtimeStale ?? false),
        inMaintenance: maintenance ? maintenance.inMaintenance : (base?.inMaintenance ?? false),
        requestCount: summaryValue.value?.requestCount ?? base?.requestCount ?? null,
        availabilityPercent: summaryValue.value?.availabilityPercent ?? base?.availabilityPercent ?? null,
        latencyP95Ms: summaryValue.value?.latencyP95Ms ?? base?.latencyP95Ms ?? null,
        analyticsUnavailable: summaryValue.value === null,
        outboxPending: integrationsValue.value?.outboxPending ?? base?.outboxPending ?? null,
        publishMode: integrationsValue.value?.publishMode ?? base?.publishMode ?? null,
        partialErrors,
      }
      previousSnapshot = snapshot
      return snapshot
    },
    {
      cacheTtlMs: 15_000,
      staleWhileRevalidate: true,
      keepPreviousData: true,
      retry: 1,
    },
  )

  const error = computed(() => {
    const value = asyncState.error.value
    if (!value)
      return null
    if (value instanceof Error)
      return value.message
    return String(value)
  })

  return {
    snapshot: asyncState.data,
    loading: asyncState.loading,
    refreshing: asyncState.refreshing,
    lastUpdated: asyncState.lastUpdated,
    error,
    refresh: asyncState.refresh,
    environmentId,
  }
}
