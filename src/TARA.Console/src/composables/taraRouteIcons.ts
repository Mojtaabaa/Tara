/** Route name → Remix Icon for breadcrumbs and headers (aligned with vertical nav). */
export const taraRouteIcons: Record<string, string> = {
  root: 'ri-home-smile-2-line',
  clusters: 'ri-server-line',
  routes: 'ri-route-line',
  configuration: 'ri-git-commit-line',
  nodes: 'ri-radar-line',
  gateway: 'ri-shield-keyhole-line',
  releases: 'ri-percent-line',
  analytics: 'ri-bar-chart-line',
  intelligence: 'ri-brain-line',
  maintenance: 'ri-tools-line',
  health: 'ri-heart-pulse-line',
  errors: 'ri-error-warning-line',
  'errors-index': 'ri-error-warning-line',
  activities: 'ri-history-line',
  profile: 'ri-user-line',
  settings: 'ri-settings-3-line',
}

export function iconForRouteName(name: string | undefined): string | undefined {
  if (!name)
    return undefined
  return taraRouteIcons[name]
}