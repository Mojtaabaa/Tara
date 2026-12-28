import type { VerticalNavItems } from '@layouts/types'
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

type NavEntry = Record<string, any>

function linkNavItems(can: (permission: string) => boolean): NavEntry[] {
  const items: NavEntry[] = []
  if (can('links.view')) {
    items.push({
      title: 'links.menu.dashboard',
      to: { name: 'links' },
      icon: { icon: 'ri-dashboard-3-line' },
    })
  }
  if (can('links.view')) {
    items.push({
      title: 'links.menu.list',
      to: { name: 'links-list' },
      icon: { icon: 'ri-link' },
    })
  }
  if (can('links.create')) {
    items.push({
      title: 'links.menu.create',
      to: { name: 'links-create' },
      icon: { icon: 'ri-add-circle-line' },
    })
  }
  if (can('links.domains.view')) {
    items.push({
      title: 'links.menu.domains',
      to: { name: 'links-domains' },
      icon: { icon: 'ri-global-line' },
    })
  }
  if (can('links.view')) {
    items.push(
      {
        title: 'links.menu.categories',
        to: { name: 'links-categories' },
        icon: { icon: 'ri-price-tag-2-line' },
      },
      {
        title: 'links.menu.tags',
        to: { name: 'links-tags' },
        icon: { icon: 'ri-hashtag' },
      },
    )
  }
  if (can('links.update')) {
    items.push({
      title: 'links.menu.secure',
      to: { name: 'links-secure' },
      icon: { icon: 'ri-shield-keyhole-line' },
    })
  }
  if (can('links.qrcode.generate')) {
    items.push({
      title: 'links.menu.qr',
      to: { name: 'links-qr' },
      icon: { icon: 'ri-qr-code-line' },
    })
  }
  if (can('links.routing.view')) {
    items.push(
      {
        title: 'links.l3.menu.dashboard',
        to: { name: 'links-smart' },
        icon: { icon: 'ri-route-line' },
      },
      {
        title: 'links.l3.menu.destinations',
        to: { name: 'links-destinations' },
        icon: { icon: 'ri-shuffle-line' },
      },
      {
        title: 'links.l3.menu.rules',
        to: { name: 'links-rules' },
        icon: { icon: 'ri-git-branch-line' },
      },
      {
        title: 'links.l3.menu.simulator',
        to: { name: 'links-simulator' },
        icon: { icon: 'ri-play-circle-line' },
      },
      {
        title: 'links.l3.menu.experiments',
        to: { name: 'links-experiments' },
        icon: { icon: 'ri-flask-line' },
      },
      {
        title: 'links.l3.menu.health',
        to: { name: 'links-health' },
        icon: { icon: 'ri-heart-pulse-line' },
      },
      {
        title: 'links.l3.menu.history',
        to: { name: 'links-routing-history' },
        icon: { icon: 'ri-history-line' },
      },
    )
  }
  if (can('links.analytics.view')) {
    items.push({
      title: 'links.menu.analytics',
      to: { name: 'links-analytics' },
      icon: { icon: 'ri-bar-chart-box-line' },
    })
  }
  if (can('links.bulk.manage')) {
    items.push(
      {
        title: 'links.menu.import',
        to: { name: 'links-import' },
        icon: { icon: 'ri-upload-2-line' },
      },
      {
        title: 'links.menu.jobs',
        to: { name: 'links-jobs' },
        icon: { icon: 'ri-history-line' },
      },
    )
  }
  if (can('links.security.manage')) {
    items.push({
      title: 'links.menu.moderation',
      to: { name: 'links-moderation' },
      icon: { icon: 'ri-shield-user-line' },
    })
  }
  if (can('links.settings.manage')) {
    items.push(
      {
        title: 'links.menu.policies',
        to: { name: 'links-policies' },
        icon: { icon: 'ri-shield-check-line' },
      },
      {
        title: 'links.menu.settings',
        to: { name: 'links-settings' },
        icon: { icon: 'ri-settings-4-line' },
      },
    )
  }
  return items
}

function buildSource(source: NavEntry[], auth: ReturnType<typeof useAuthStore>, linkCaps: ReturnType<typeof useLinkCapabilitiesStore>) {
  const linkChildren = linkNavItems(linkCaps.can)
  const withLinks: NavEntry[] = [...source]
  if (linkCaps.enabled && linkChildren.length > 0) {
    const index = withLinks.findIndex(item => item.title === 'Clusters')
    const group = {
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

function filterItems(items: VerticalNavItems, allowed: Set<string> | null): VerticalNavItems {
  if (!allowed)
    return items
  return items.filter((item) => {
    if ('children' in item && item.children) {
      const filteredChildren = item.children.filter((child: any) => {
        const to = child?.to
        if (!to || typeof to !== 'object' || !('name' in to))
          return true
        return allowed.has(String(to.name))
      })
      if (filteredChildren.length === 0)
        return false
      item.children = filteredChildren as any
      return true
    }
    const to = 'to' in item ? item.to : null
    if (!to || typeof to !== 'object' || !('name' in to))
      return true
    return allowed.has(String(to.name))
  })
}

export function useTaraNavItems() {
  const auth = useAuthStore()
  const linkCaps = useLinkCapabilitiesStore()
  void linkCaps.ensureLoaded()

  const verticalNavItems = computed(() =>
    buildSource(verticalSource as NavEntry[], auth, linkCaps) as VerticalNavItems,
  )
  const horizontalNavItems = computed(() =>
    buildSource(horizontalSource as unknown as NavEntry[], auth, linkCaps) as VerticalNavItems,
  )

  return { verticalNavItems, horizontalNavItems }
}
