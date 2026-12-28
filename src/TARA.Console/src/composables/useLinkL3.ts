import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

export interface LinkL3LinkRow {
  id: string
  title: string
  shortUrl: string
  status: string
}

export interface LinkL3Destination {
  id: string
  linkId: string
  name: string
  targetUrl: string
  priority: number
  weight: number
  isEnabled: boolean
  isDefault: boolean
  isFallback: boolean
  isPrimary: boolean
  startAtUtc?: string | null
  expiresAtUtc?: string | null
  healthCheckPolicyId?: string | null
  description?: string | null
  tags: string[]
  metadata?: Record<string, string> | null
  healthStatus?: string | null
  healthCheckedUtc?: string | null
  etag?: string | null
}

export interface LinkL3RoutingPolicy {
  linkId: string
  algorithm: string
  healthAware: boolean
  requireHealthy: boolean
  manualDestinationId?: string | null
  etag?: string | null
}

export interface LinkL3DestinationHealth {
  destinationId: string
  linkId: string
  status: string
  consecutiveFailures: number
  consecutiveSuccesses: number
  lastCheckedUtc?: string | null
  lastSuccessUtc?: string | null
  lastFailureUtc?: string | null
  lastLatencyMs?: number | null
  lastError?: string | null
  nextProbeUtc?: string | null
  updatedUtc: string
  lastCheckManual: boolean
}

export interface LinkL3HealthPolicy {
  id: string
  name: string
  enabled: boolean
  method: string
  healthCheckPath?: string | null
  timeoutMs: number
  intervalSeconds: number
  expectedStatusCodes: number[]
  failureThreshold: number
  recoveryThreshold: number
  cooldownSeconds: number
  maxResponseSizeBytes: number
  allowPrivateNetwork: boolean
  allowedPrivateHosts: string[]
  degradedLatencyMs?: number | null
  followRedirects: boolean
  maxRedirects: number
  etag?: string | null
}

export const linkL3Algorithms = [
  'FirstMatch',
  'Priority',
  'RoundRobin',
  'WeightedRandom',
  'WeightedRoundRobin',
  'ConsistentHash',
  'StableVisitor',
  'Percentage',
  'TimeBased',
  'HealthAware',
  'Manual',
]

export function formatL3Date(value?: string | null) {
  if (!value) return '—'
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return value
  return date.toLocaleString()
}

export function toL3Iso(value: string) {
  if (!value) return null
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? null : date.toISOString()
}

export function toL3LocalInput(value?: string | null) {
  if (!value) return ''
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return ''
  const pad = (n: number) => `${n}`.padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`
}

export function splitL3List(value: string) {
  return value.split(',').map(item => item.trim()).filter(Boolean)
}

export function useLinkL3Base() {
  const { t } = useI18n()
  const linkCaps = useLinkCapabilitiesStore()
  const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()
  const links = ref<LinkL3LinkRow[]>([])
  const selectedLinkId = ref('')
  const error = ref<string | null>(null)
  const notice = ref<string | null>(null)

  const linkItems = computed(() => links.value.map(link => ({
    title: `${link.title} — ${link.shortUrl}`,
    value: link.id,
  })))
  const selectedLink = computed(() => links.value.find(link => link.id === selectedLinkId.value) ?? null)
  const canView = computed(() => linkCaps.can('links.routing.view'))
  const canManage = computed(() => linkCaps.can('links.routing.manage'))
  const canPublish = computed(() => linkCaps.can('links.routing.publish'))
  const canAnalytics = computed(() => linkCaps.can('links.analytics.view'))
  const routingEnabled = computed(() => linkCaps.enabled && linkCaps.feature('routing'))
  const experimentsEnabled = computed(() => routingEnabled.value && linkCaps.feature('routingExperiments'))
  const healthEnabled = computed(() => routingEnabled.value && linkCaps.feature('routingHealth'))

  function showNotice(message: string) {
    notice.value = message
    setTimeout(() => { if (notice.value === message) notice.value = null }, 3500)
  }

  function authHeaders(etag?: string | null) {
    return etag ? { 'If-Match': etag } : {}
  }

  async function loadLinks() {
    if (!environmentId.value) return
    error.value = null
    try {
      const response = await $api<{ items: LinkL3LinkRow[] }>(`/environments/${environmentId.value}/links`, {
        query: { status: 'all', page: 1, pageSize: 100 },
      })
      links.value = response.items ?? []
      if (!selectedLinkId.value || !links.value.some(link => link.id === selectedLinkId.value))
        selectedLinkId.value = links.value[0]?.id ?? ''
    }
    catch (e) {
      error.value = parseApiError(e)
    }
  }

  function handleError(e: unknown) {
    error.value = parseApiError(e)
  }

  function linkBase(linkId?: string) {
    return `/environments/${environmentId.value}/links/${linkId ?? selectedLinkId.value}`
  }

  function envBase() {
    return `/environments/${environmentId.value}`
  }

  return {
    t,
    linkCaps,
    environmentId,
    whenReady,
    watchEnvironment,
    links,
    selectedLinkId,
    selectedLink,
    linkItems,
    error,
    notice,
    loading: linkCaps.loading,
    canView,
    canManage,
    canPublish,
    canAnalytics,
    routingEnabled,
    experimentsEnabled,
    healthEnabled,
    showNotice,
    authHeaders,
    loadLinks,
    handleError,
    linkBase,
    envBase,
  }
}
