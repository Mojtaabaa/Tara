export interface DashboardSlaThresholds {
  availabilityWarnPercent: number
  availabilityCritPercent: number
  latencyP95WarnMs: number
  latencyP95CritMs: number
}

export interface SlaAlertSettings {
  enabled: boolean
  webhookUrl?: string | null
  webhookSecret?: string | null
  dispatchFromServer?: boolean
  alertAfterMinutes: number
}

export interface ConsoleSiteSettings {
  registrationEnabled: boolean
  dashboardSla: DashboardSlaThresholds
  environmentDashboardSla?: Record<string, DashboardSlaThresholds>
  slaAlert?: SlaAlertSettings
}

const defaults: ConsoleSiteSettings = {
  registrationEnabled: false,
  dashboardSla: {
    availabilityWarnPercent: 99,
    availabilityCritPercent: 95,
    latencyP95WarnMs: 800,
    latencyP95CritMs: 2000,
  },
  environmentDashboardSla: {},
  slaAlert: {
    enabled: false,
    webhookUrl: '',
    webhookSecret: '',
    dispatchFromServer: true,
    alertAfterMinutes: 5,
  },
}

const cache = ref<ConsoleSiteSettings | null>(null)
const loading = ref(false)

export function resolveDashboardSla(
  settings: ConsoleSiteSettings | null | undefined,
  environmentId: string | null | undefined,
): DashboardSlaThresholds {
  const base = settings?.dashboardSla ?? defaults.dashboardSla
  if (!environmentId || !settings?.environmentDashboardSla?.[environmentId])
    return { ...defaults.dashboardSla, ...base }
  return {
    ...defaults.dashboardSla,
    ...base,
    ...settings.environmentDashboardSla[environmentId],
  }
}

export function useConsoleSiteSettings() {
  async function load(force = false) {
    if (cache.value && !force)
      return cache.value
    loading.value = true
    try {
      const data = await $api<Partial<ConsoleSiteSettings>>('/console/settings')
      cache.value = {
        registrationEnabled: data.registrationEnabled ?? defaults.registrationEnabled,
        dashboardSla: { ...defaults.dashboardSla, ...data.dashboardSla },
        environmentDashboardSla: { ...defaults.environmentDashboardSla, ...data.environmentDashboardSla },
        slaAlert: {
          ...defaults.slaAlert!,
          ...data.slaAlert,
          alertAfterMinutes: data.slaAlert?.alertAfterMinutes ?? defaults.slaAlert!.alertAfterMinutes,
        },
      }
      return cache.value
    }
    catch {
      cache.value = JSON.parse(JSON.stringify(defaults)) as ConsoleSiteSettings
      return cache.value
    }
    finally {
      loading.value = false
    }
  }

  function invalidate() {
    cache.value = null
  }

  return { settings: cache, loading, load, invalidate, defaults, resolveDashboardSla }
}