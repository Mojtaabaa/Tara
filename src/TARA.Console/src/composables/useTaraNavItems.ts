import type { VerticalNavItems } from '@layouts/types'
import horizontalSource from '@/navigation/horizontal'
import verticalSource from '@/navigation/vertical'
import { useAuthStore } from '@/stores/auth'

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

function filterItems(items: VerticalNavItems, allowed: Set<string> | null): VerticalNavItems {
  if (!allowed)
    return items
  return items.filter((item) => {
    if ('children' in item && item.children)
      return true
    const to = 'to' in item ? item.to : null
    if (!to || typeof to !== 'object' || !('name' in to))
      return true
    return allowed.has(String(to.name))
  })
}

export function useTaraNavItems() {
  const auth = useAuthStore()

  const allowedNames = computed(() => {
    if (auth.isAdmin)
      return null
    if (auth.isTenantOperator)
      return tenantOperatorRoutes
    return null
  })

  const verticalNavItems = computed(() => filterItems(verticalSource, allowedNames.value))
  const horizontalNavItems = computed(() => filterItems(horizontalSource as VerticalNavItems, allowedNames.value))

  return { verticalNavItems, horizontalNavItems }
}