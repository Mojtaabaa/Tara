import type { RouteLocationNormalizedLoaded } from 'vue-router'
import { iconForRouteName } from '@/composables/taraRouteIcons'
import { useTaraEnvironmentStore } from '@/stores/tara-environment'

/** Route name → i18n key for page title */
const routeTitleKeys: Record<string, string> = {
  root: 'breadcrumb.home',
  clusters: 'clusters.title',
  routes: 'routes.title',
  configuration: 'Configuration',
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

    const sectionKey = routeSectionKeys[name]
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