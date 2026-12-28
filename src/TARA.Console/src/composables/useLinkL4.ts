import { useTaraEnvironmentScope } from '@/composables/useTaraEnvironmentScope'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'
import { parseApiError } from '@/utils/parseApiError'

export interface L4LinkRow { id: string; title: string; shortUrl: string; status: string; applicationId?: string | null; owner?: string | null; campaignId?: string | null; tenantId?: string; tenantExternalKey?: string | null }

export function formatL4Date(value?: string | null) {
  if (!value) return '—'
  const d = new Date(value)
  return Number.isNaN(d.getTime()) ? value : d.toLocaleString()
}

export function toL4Iso(value: string) {
  if (!value) return null
  const d = new Date(value)
  return Number.isNaN(d.getTime()) ? null : d.toISOString()
}

export function toL4Local(value?: string | null) {
  if (!value) return ''
  const d = new Date(value)
  if (Number.isNaN(d.getTime())) return ''
  const pad = (n: number) => `${n}`.padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
}

export function splitL4(value: string) {
  return value.split(',').map(x => x.trim()).filter(Boolean)
}

export function useLinkL4Base() {
  const { t } = useI18n()
  const router = useRouter()
  const linkCaps = useLinkCapabilitiesStore()
  const { environmentId, whenReady, watchEnvironment } = useTaraEnvironmentScope()
  const links = ref<L4LinkRow[]>([])
  const selectedLinkId = ref('')
  const error = ref<string | null>(null)
  const notice = ref<string | null>(null)
  const busy = ref(false)
  const loading = ref(false)

  const linkItems = computed(() => links.value.map(l => ({ title: `${l.title} — ${l.shortUrl}`, value: l.id })))
  const canView = computed(() => linkCaps.can('links.view'))
  const canTenantManage = computed(() => linkCaps.can('links.tenants.manage'))
  const canIntegrations = computed(() => linkCaps.can('links.integrations.manage'))
  const canWebhooks = computed(() => linkCaps.can('links.webhooks.manage'))
  const canCampaigns = computed(() => linkCaps.can('links.campaigns.manage'))
  const canAnalytics = computed(() => linkCaps.can('links.analytics.view'))
  const canExport = computed(() => linkCaps.can('links.analytics.export'))
  const canUpdate = computed(() => linkCaps.can('links.update'))
  const enterprise = computed(() => linkCaps.feature('enterprise'))
  const feature = (name: string) => computed(() => linkCaps.feature(name))
  const envBase = computed(() => `/environments/${environmentId.value}`)
  const linkBase = computed(() => `/environments/${environmentId.value}/links/${selectedLinkId.value}`)

  function showNotice(message: string) {
    notice.value = message
    setTimeout(() => { if (notice.value === message) notice.value = null }, 3500)
  }

  function handleError(e: unknown) { error.value = parseApiError(e) }

  async function loadLinks() {
    if (!environmentId.value) return
    try {
      const response = await $api<{ items: L4LinkRow[] }>(`/environments/${environmentId.value}/links`, { query: { status: 'all', page: 1, pageSize: 100 } })
      links.value = response.items ?? []
      if (!selectedLinkId.value || !links.value.some(l => l.id === selectedLinkId.value))
        selectedLinkId.value = links.value[0]?.id ?? ''
    }
    catch (e) { handleError(e) }
  }

  async function init(extra?: () => Promise<void>) {
    if (!environmentId.value) return
    loading.value = true
    error.value = null
    try {
      await linkCaps.ensureLoaded()
      if (!linkCaps.enabled) return
      await loadLinks()
      if (extra) await extra()
    }
    catch (e) { handleError(e) }
    finally { loading.value = false }
  }

  return {
    t, router, linkCaps, environmentId, whenReady, watchEnvironment, links, selectedLinkId, linkItems,
    error, notice, busy, loading, canView, canTenantManage, canIntegrations, canWebhooks,
    canCampaigns, canAnalytics, canExport, canUpdate, enterprise, feature, envBase, linkBase,
    showNotice, handleError, loadLinks, init,
  }
}
