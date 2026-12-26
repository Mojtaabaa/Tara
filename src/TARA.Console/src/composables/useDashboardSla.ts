import type { TaraDashboardSnapshot } from '@/composables/useTaraDashboard'
import type { DashboardSlaThresholds } from '@/composables/useConsoleSiteSettings'

export type SlaLevel = 'ok' | 'warn' | 'crit'

const fallbackThresholds: DashboardSlaThresholds = {
  availabilityWarnPercent: 99,
  availabilityCritPercent: 95,
  latencyP95WarnMs: 800,
  latencyP95CritMs: 2000,
}

export function useDashboardSla(
  snapshot: Ref<TaraDashboardSnapshot | null>,
  thresholds: Ref<DashboardSlaThresholds | undefined> = ref(fallbackThresholds),
) {
  const t = computed(() => thresholds.value ?? fallbackThresholds)

  const nodesLevel = computed((): SlaLevel => {
    const s = snapshot.value
    if (!s || s.nodeCount === 0)
      return 'ok'
    if (s.nodesOnline === 0)
      return 'crit'
    if (s.nodesOnline < s.nodeCount)
      return 'warn'
    return 'ok'
  })

  const destinationsLevel = computed((): SlaLevel => {
    const s = snapshot.value
    if (!s || s.destinationsTotal === 0)
      return 'ok'
    if (s.destinationsHealthy === 0)
      return 'crit'
    if (s.destinationsHealthy < s.destinationsTotal)
      return 'warn'
    return 'ok'
  })

  const availabilityLevel = computed((): SlaLevel => {
    const s = snapshot.value
    if (!s || s.analyticsUnavailable || s.availabilityPercent == null)
      return 'ok'
    if (s.availabilityPercent < t.value.availabilityCritPercent)
      return 'crit'
    if (s.availabilityPercent < t.value.availabilityWarnPercent)
      return 'warn'
    return 'ok'
  })

  const latencyLevel = computed((): SlaLevel => {
    const s = snapshot.value
    if (!s || s.analyticsUnavailable || s.latencyP95Ms == null)
      return 'ok'
    if (s.latencyP95Ms > t.value.latencyP95CritMs)
      return 'crit'
    if (s.latencyP95Ms > t.value.latencyP95WarnMs)
      return 'warn'
    return 'ok'
  })

  const maintenanceLevel = computed((): SlaLevel => {
    return snapshot.value?.inMaintenance ? 'warn' : 'ok'
  })

  const staleLevel = computed((): SlaLevel => {
    return snapshot.value?.runtimeStale ? 'warn' : 'ok'
  })

  function levelColor(level: SlaLevel): string | undefined {
    if (level === 'crit')
      return 'error'
    if (level === 'warn')
      return 'warning'
    return undefined
  }

  const hasAlert = computed(() =>
    [nodesLevel, destinationsLevel, availabilityLevel, latencyLevel].some(
      l => l.value === 'warn' || l.value === 'crit',
    ),
  )

  return {
    nodesLevel,
    destinationsLevel,
    availabilityLevel,
    latencyLevel,
    maintenanceLevel,
    staleLevel,
    levelColor,
    hasAlert,
  }
}