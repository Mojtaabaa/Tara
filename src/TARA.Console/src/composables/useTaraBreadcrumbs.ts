import type { RouteLocationNormalizedLoaded } from 'vue-router'
import { iconForRouteName } from '@/composables/taraRouteIcons'
import { useTaraEnvironmentStore } from '@/stores/tara-environment'

/** Route name → i18n key for page title */
const routeTitleKeys: Record<string, string> = {
  root: 'breadcrumb.home',
  clusters: 'clusters.title',
  routes: 'routes.title',
  configuration: 'config.title',
  nodes: 'nodes.title',
  gateway: 'gateway.title',
  releases: 'releases.title',
  analytics: 'analytics.title',
  intelligence: 'intelligence.title',
  maintenance: 'maintenance.title',
  health: 'health.title',
  errors: 'errors.title',
  'errors-index': 'errors.title',
  activities: 'activities.title',
  profile: 'profile.title',
  settings: 'settings.title',
  'login-oidc-callback': 'login.title',
  links: 'links.menu.dashboard',
  'links-id': 'links.menu.detail',
  'links-list': 'links.menu.list',
  'links-create': 'links.menu.create',
  'links-edit': 'links.common.edit',
  'links-domains': 'links.menu.domains',
  'links-categories': 'links.menu.categories',
  'links-tags': 'links.menu.tags',
  'links-secure': 'links.menu.secure',
  'links-qr': 'links.menu.qr',
  'links-smart': 'links.l3.menu.dashboard',
  'links-destinations': 'links.l3.menu.destinations',
  'links-rules': 'links.l3.menu.rules',
  'links-simulator': 'links.l3.menu.simulator',
  'links-experiments': 'links.l3.menu.experiments',
  'links-health': 'links.l3.menu.health',
  'links-routing-history': 'links.l3.menu.history',
  'links-analytics': 'links.menu.analytics',
  'links-import': 'links.menu.import',
  'links-jobs': 'links.menu.jobs',
  'links-moderation': 'links.menu.moderation',
  'links-policies': 'links.menu.policies',
  'links-settings': 'links.menu.settings',
  'links-enterprise-dashboard': 'links.l4.menu.dashboard',
  'links-enterprise-policies': 'links.l4.menu.policies',
  'links-quotas': 'links.l4.menu.quotas',
  'links-applications': 'links.l4.menu.applications',
  'links-api-consumers': 'links.l4.menu.consumers',
  'links-campaigns': 'links.l4.menu.campaigns',
  'links-campaigns-id': 'links.l4.campaigns.detailsTitle',
  'links-utm-builder': 'links.l4.menu.utm',
  'links-conversions': 'links.l4.menu.conversions',
  'links-webhooks': 'links.l4.menu.webhooks',
  'links-webhook-deliveries': 'links.l4.menu.deliveries',
  'links-notification-rules': 'links.l4.menu.notificationRules',
  'links-notification-history': 'links.l4.menu.notificationHistory',
  'links-scheduled-reports': 'links.l4.menu.reports',
  'links-developer-docs': 'links.l4.menu.docs',
}

/** Optional section crumb between Home and page */
const routeSectionKeys: Record<string, string> = {
  clusters: 'breadcrumb.section.routing',
  routes: 'breadcrumb.section.routing',
  configuration: 'breadcrumb.section.routing',
  nodes: 'breadcrumb.section.routing',
  gateway: 'breadcrumb.section.routing',
  releases: 'breadcrumb.section.release',
  intelligence: 'breadcrumb.section.release',
  maintenance: 'breadcrumb.section.release',
  analytics: 'breadcrumb.section.operations',
  activities: 'breadcrumb.section.operations',
  errors: 'breadcrumb.section.operations',
  'errors-index': 'breadcrumb.section.operations',
  health: 'breadcrumb.section.operations',
}

const linkRouteNames = new Set([
  'links', 'links-id', 'links-list', 'links-create', 'links-edit', 'links-domains',
  'links-categories', 'links-tags', 'links-secure', 'links-qr', 'links-smart',
  'links-destinations', 'links-rules', 'links-simulator', 'links-experiments',
  'links-health', 'links-routing-history', 'links-analytics', 'links-import',
  'links-jobs', 'links-moderation', 'links-policies', 'links-settings',
  'links-enterprise-dashboard', 'links-enterprise-policies', 'links-quotas',
  'links-applications', 'links-api-consumers', 'links-campaigns', 'links-campaigns-id',
  'links-utm-builder', 'links-conversions', 'links-webhooks', 'links-webhook-deliveries',
  'links-notification-rules', 'links-notification-history', 'links-scheduled-reports',
  'links-developer-docs',
])

export interface TaraBreadcrumbItem {
  title: string
  icon?: string
  to?: string | { name: string; params?: Record<string, string> }
  disabled?: boolean
}

function translateKey(t: (key: string, ...args: unknown[]) => string, key: string) {
  return key.includes('.') ? t(key) : t(key)
}

export function useTaraBreadcrumbs(route: RouteLocationNormalizedLoaded) {
  const { t } = useI18n()
  const envStore = useTaraEnvironmentStore()

  const environmentLabel = computed(() => {
    if (!envStore.environmentId)
      return null
    const env = envStore.environments.find(e => e.id === envStore.environmentId)
    if (!env)
      return null
    return env.isProduction ? `${env.name} (${t('breadcrumb.productionTag')})` : env.name
  })

  const items = computed((): TaraBreadcrumbItem[] => {
    const crumbs: TaraBreadcrumbItem[] = []
    const name = route.name?.toString() ?? ''
    if (!name || name === 'login' || name === 'login-oidc-callback')
      return crumbs

    if (name === 'root')
      return crumbs

    crumbs.push({
      title: t('breadcrumb.home'),
      icon: iconForRouteName('root'),
      to: { name: 'root' },
    })

    const sectionKey = routeSectionKeys[name] ?? (linkRouteNames.has(name) ? 'links.menu.title' : undefined)
    if (sectionKey) {
      crumbs.push({
        title: t(sectionKey),
        disabled: true,
      })
    }

    if (name === 'errors-public-public-id') {
      crumbs.push({ title: t('breadcrumb.section.operations'), disabled: true })
      crumbs.push({
        title: t('errors.title'),
        icon: iconForRouteName('errors'),
        to: { name: 'errors' },
      })
      crumbs.push({
        title: t('errors.publicBreadcrumb', { id: String(route.params.publicId ?? '') }),
        disabled: true,
      })
      return crumbs
    }

    const titleKey = routeTitleKeys[name]
    if (titleKey) {
      crumbs.push({
        title: translateKey(t, titleKey),
        icon: iconForRouteName(name),
        disabled: true,
      })
    }
    else {
      crumbs.push({ title: name, disabled: true })
    }

    return crumbs
  })

  const currentPageTitle = computed(() => {
    const name = route.name?.toString() ?? ''
    if (name === 'root')
      return t('breadcrumb.home')
    if (name === 'errors-public-public-id')
      return t('errors.publicTitle')
    const titleKey = routeTitleKeys[name]
    return titleKey ? translateKey(t, titleKey) : name
  })

  const currentPageIcon = computed(() => iconForRouteName(route.name?.toString() ?? ''))

  return { items, currentPageTitle, currentPageIcon, environmentLabel }
}