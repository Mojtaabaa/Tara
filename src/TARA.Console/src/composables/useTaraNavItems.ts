import type { HorizontalNavItems, NavGroup, NavLink, NavSectionTitle, VerticalNavItems } from '@layouts/types'
import horizontalSource from '@/navigation/horizontal'
import verticalSource from '@/navigation/vertical'
import { useAuthStore } from '@/stores/auth'
import { useLinkCapabilitiesStore } from '@/stores/linkCapabilities'

/** Tenant operators manage gateway + reports; not full routing/publish. */
const tenantOperatorRoutes = new Set([
  'root',
  'nodes',
  'gateway',
  'analytics',
  'errors',
  'activities',
  'health',
])

type NavEntry = NavLink | NavGroup | NavSectionTitle
type NavLinkOrGroup = NavLink | NavGroup

function isSectionTitle(item: NavEntry): item is NavSectionTitle {
  return 'heading' in item
}

function isGroup(item: NavEntry): item is NavGroup {
  return !isSectionTitle(item) && 'children' in item && Array.isArray(item.children)
}

function linkNavItems(can: (permission: string) => boolean, feature: (name: string) => boolean): NavLinkOrGroup[] {
  const items: NavLinkOrGroup[] = []
  const push = (title: string, route: string, icon: string) => {
    items.push({ title, to: { name: route } as NavLink['to'], icon: { icon } })
  }
  const l4 = (name: string, permission: string, title: string, route: string, icon: string) => {
    if (feature('enterprise') && feature(name) && can(permission))
      push(title, route, icon)
  }

  if (can('links.view'))
    push('links.menu.dashboard', 'links', 'ri-dashboard-3-line')
  if (can('links.view'))
    push('links.menu.list', 'links-list', 'ri-link')
  if (can('links.create'))
    push('links.menu.create', 'links-create', 'ri-add-circle-line')
  if (can('links.domains.view'))
    push('links.menu.domains', 'links-domains', 'ri-global-line')
  if (can('links.view')) {
    push('links.menu.categories', 'links-categories', 'ri-price-tag-2-line')
    push('links.menu.tags', 'links-tags', 'ri-hashtag')
  }
  if (can('links.update'))
    push('links.menu.secure', 'links-secure', 'ri-shield-keyhole-line')
  if (can('links.qrcode.generate'))
    push('links.menu.qr', 'links-qr', 'ri-qr-code-line')
  if (can('links.routing.view')) {
    push('links.l3.menu.dashboard', 'links-smart', 'ri-route-line')
    push('links.l3.menu.destinations', 'links-destinations', 'ri-shuffle-line')
    push('links.l3.menu.rules', 'links-rules', 'ri-git-branch-line')
    push('links.l3.menu.simulator', 'links-simulator', 'ri-play-circle-line')
    push('links.l3.menu.experiments', 'links-experiments', 'ri-flask-line')
    push('links.l3.menu.health', 'links-health', 'ri-heart-pulse-line')
    push('links.l3.menu.history', 'links-routing-history', 'ri-history-line')
  }
  if (can('links.analytics.view'))
    push('links.menu.analytics', 'links-analytics', 'ri-bar-chart-box-line')
  if (can('links.bulk.manage')) {
    push('links.menu.import', 'links-import', 'ri-upload-2-line')
    push('links.menu.jobs', 'links-jobs', 'ri-history-line')
  }
  if (can('links.security.manage'))
    push('links.menu.moderation', 'links-moderation', 'ri-shield-user-line')
  if (can('links.settings.manage')) {
    push('links.menu.policies', 'links-policies', 'ri-shield-check-line')
    push('links.menu.settings', 'links-settings', 'ri-settings-4-line')
  }
  l4('enterpriseDashboard', 'links.view', 'links.l4.menu.dashboard', 'links-enterprise-dashboard', 'ri-speed-up-line')
  l4('enterprisePolicies', 'links.tenants.manage', 'links.l4.menu.policies', 'links-enterprise-policies', 'ri-shield-star-line')
  l4('enterprisePolicies', 'links.tenants.manage', 'links.l4.menu.quotas', 'links-quotas', 'ri-donut-chart-line')
  l4('applications', 'links.view', 'links.l4.menu.applications', 'links-applications', 'ri-apps-2-line')
  l4('apiConsumers', 'links.integrations.manage', 'links.l4.menu.consumers', 'links-api-consumers', 'ri-key-2-line')
  l4('campaigns', 'links.campaigns.manage', 'links.l4.menu.campaigns', 'links-campaigns', 'ri-megaphone-line')
  l4('campaigns', 'links.campaigns.manage', 'links.l4.menu.utm', 'links-utm-builder', 'ri-link-m')
  l4('conversions', 'links.analytics.view', 'links.l4.menu.conversions', 'links-conversions', 'ri-line-chart-line')
  l4('webhooks', 'links.webhooks.manage', 'links.l4.menu.webhooks', 'links-webhooks', 'ri-webhook-line')
  l4('webhooks', 'links.webhooks.manage', 'links.l4.menu.deliveries', 'links-webhook-deliveries', 'ri-send-plane-line')
  l4('notifications', 'links.integrations.manage', 'links.l4.menu.notificationRules', 'links-notification-rules', 'ri-notification-3-line')
  l4('notifications', 'links.integrations.manage', 'links.l4.menu.notificationHistory', 'links-notification-history', 'ri-history-line')
  l4('scheduledReports', 'links.analytics.view', 'links.l4.menu.reports', 'links-scheduled-reports', 'ri-calendar-schedule-line')
  l4('enterprise', 'links.view', 'links.l4.menu.docs', 'links-developer-docs', 'ri-book-open-line')
  return items
}

function allowedRoute(item: NavEntry, allowed: Set<string>): boolean {
  if (isGroup(item))
    return item.children.some(child => allowedRoute(child, allowed))
  if (isSectionTitle(item))
    return true
  const to = item.to
  if (!to || typeof to !== 'object' || !('name' in to))
    return true
  return allowed.has(String(to.name))
}

function filterItems(items: NavEntry[], allowed: Set<string> | null): NavEntry[] {
  if (!allowed)
    return items
  const result: NavEntry[] = []
  for (const item of items) {
    if (isGroup(item)) {
      const children = item.children.filter(child => allowedRoute(child, allowed))
      if (children.length)
        result.push({ ...item, children })
      continue
    }
    if (allowedRoute(item, allowed))
      result.push(item)
  }
  return result
}

function buildSource(source: NavEntry[], auth: ReturnType<typeof useAuthStore>, linkCaps: ReturnType<typeof useLinkCapabilitiesStore>): NavEntry[] {
  const linkChildren = linkNavItems(linkCaps.can, linkCaps.feature)
  const withLinks: NavEntry[] = [...source]
  if (linkCaps.enabled && linkChildren.length > 0) {
    const index = withLinks.findIndex(item => !isSectionTitle(item) && item.title === 'Clusters')
    const group: NavGroup = {
      title: 'links.menu.title',
      icon: { icon: 'ri-links-line' },
      children: linkChildren,
    }
    withLinks.splice(index >= 0 ? index : withLinks.length, 0, group)
  }

  const allowedNames = auth.isAdmin || auth.canManageLinksAll
    ? null
    : auth.isTenantOperator
      ? tenantOperatorRoutes
      : null
  return filterItems(withLinks, allowedNames)
}

export function useTaraNavItems() {
  const auth = useAuthStore()
  const linkCaps = useLinkCapabilitiesStore()
  void linkCaps.ensureLoaded()

  const verticalNavItems = computed<VerticalNavItems>(() =>
    buildSource(verticalSource as NavEntry[], auth, linkCaps),
  )
  const horizontalNavItems = computed<HorizontalNavItems>(() =>
    buildSource(horizontalSource as NavEntry[], auth, linkCaps).filter((item): item is NavLinkOrGroup => !isSectionTitle(item)),
  )

  return { verticalNavItems, horizontalNavItems }
}
