import { statusIcons } from './icons'

export type StatusTone = 'success' | 'warning' | 'error' | 'info' | 'neutral'

export interface StatusSpec {
  tone: StatusTone
  color: string
  icon: string
  labelKey: string
}

const statusSpec = (tone: StatusTone, icon: string, labelKey: string): StatusSpec => {
  const colors: Record<StatusTone, string> = {
    success: 'success',
    warning: 'warning',
    error: 'error',
    info: 'info',
    neutral: 'default',
  }
  return { tone, color: colors[tone], icon, labelKey }
}

/** Maps module-specific status strings to shared semantic tones. */
export const statusMap: Record<string, StatusSpec> = {
  active: statusSpec('success', statusIcons.active, 'status.active'),
  enabled: statusSpec('success', statusIcons.active, 'status.enabled'),
  healthy: statusSpec('success', statusIcons.active, 'status.healthy'),
  online: statusSpec('success', statusIcons.active, 'status.online'),
  applied: statusSpec('success', statusIcons.active, 'status.applied'),
  published: statusSpec('success', statusIcons.active, 'status.published'),
  completed: statusSpec('success', statusIcons.active, 'status.completed'),
  approved: statusSpec('success', statusIcons.active, 'status.approved'),
  verified: statusSpec('success', statusIcons.active, 'status.verified'),
  success: statusSpec('success', statusIcons.success, 'status.success'),
  pending: statusSpec('warning', statusIcons.pending, 'status.pending'),
  inprogress: statusSpec('warning', statusIcons.pending, 'status.inProgress'),
  draining: statusSpec('warning', statusIcons.warning, 'status.draining'),
  degraded: statusSpec('warning', statusIcons.warning, 'status.degraded'),
  warning: statusSpec('warning', statusIcons.warning, 'status.warning'),
  unknown: statusSpec('info', statusIcons.info, 'status.unknown'),
  draft: statusSpec('info', statusIcons.info, 'status.draft'),
  upcoming: statusSpec('info', statusIcons.info, 'status.upcoming'),
  failed: statusSpec('error', statusIcons.error, 'status.failed'),
  error: statusSpec('error', statusIcons.error, 'status.error'),
  unhealthy: statusSpec('error', statusIcons.error, 'status.unhealthy'),
  offline: statusSpec('error', statusIcons.error, 'status.offline'),
  rejected: statusSpec('error', statusIcons.error, 'status.rejected'),
  expired: statusSpec('error', statusIcons.error, 'status.expired'),
  disabled: statusSpec('neutral', statusIcons.neutral, 'status.disabled'),
  inactive: statusSpec('neutral', statusIcons.neutral, 'status.inactive'),
  cancelled: statusSpec('neutral', statusIcons.neutral, 'status.cancelled'),
  archived: statusSpec('neutral', statusIcons.neutral, 'status.archived'),
}

export function resolveStatus(status?: string | null): StatusSpec {
  const key = String(status ?? '').replace(/[\s_-]/g, '').toLowerCase()
  return statusMap[key] ?? statusSpec('neutral', statusIcons.info, 'status.unknown')
}
