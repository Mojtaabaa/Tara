import { actionIcons } from './icons'

export type TaraButtonVariant = 'flat' | 'elevated' | 'tonal' | 'outlined' | 'text' | 'plain'

/**
 * Central semantic operation mapping.
 * Variant and color are intentionally chosen here rather than per page.
 */
export interface ActionSpec {
  variant: TaraButtonVariant
  color: string
  icon: string
  labelKey: string
  confirm?: boolean
  tonal?: boolean
}

const spec = (
  variant: TaraButtonVariant,
  color: string,
  icon: string,
  labelKey: string,
  extra: Partial<ActionSpec> = {},
): ActionSpec => ({ variant, color, icon, labelKey, ...extra })

export const actionMap = {
  create: spec('elevated', 'primary', actionIcons.create, 'actions.create'),
  add: spec('elevated', 'primary', actionIcons.add, 'actions.add'),
  save: spec('elevated', 'primary', actionIcons.save, 'actions.save'),
  submit: spec('elevated', 'primary', actionIcons.submit, 'actions.submit'),
  confirm: spec('elevated', 'primary', actionIcons.confirm, 'actions.confirm'),
  edit: spec('tonal', 'primary', actionIcons.edit, 'actions.edit'),
  view: spec('text', 'primary', actionIcons.view, 'actions.view'),
  delete: spec('elevated', 'error', actionIcons.delete, 'actions.delete', { confirm: true }),
  purge: spec('elevated', 'error', actionIcons.purge, 'actions.purge', { confirm: true }),
  cancel: spec('text', 'secondary', actionIcons.cancel, 'actions.cancel'),
  close: spec('text', 'secondary', actionIcons.close, 'actions.close'),
  back: spec('text', 'secondary', actionIcons.back, 'actions.back'),
  reject: spec('outlined', 'error', actionIcons.reject, 'actions.reject', { confirm: true }),
  warning: spec('tonal', 'warning', actionIcons.warning, 'actions.warning'),
  restore: spec('tonal', 'success', actionIcons.restore, 'actions.restore'),
  archive: spec('tonal', 'secondary', actionIcons.archive, 'actions.archive', { confirm: true }),
  enable: spec('tonal', 'success', actionIcons.enable, 'actions.enable'),
  disable: spec('tonal', 'warning', actionIcons.disable, 'actions.disable'),
  search: spec('tonal', 'primary', actionIcons.search, 'actions.search'),
  reset: spec('text', 'secondary', actionIcons.reset, 'actions.reset'),
  download: spec('tonal', 'primary', actionIcons.download, 'actions.download'),
  export: spec('tonal', 'primary', actionIcons.export, 'actions.export'),
  upload: spec('tonal', 'primary', actionIcons.upload, 'actions.upload'),
  import: spec('tonal', 'primary', actionIcons.import, 'actions.import'),
  refresh: spec('tonal', 'primary', actionIcons.refresh, 'actions.refresh'),
  print: spec('tonal', 'primary', actionIcons.print, 'actions.print'),
  copy: spec('text', 'secondary', actionIcons.copy, 'actions.copy'),
  retry: spec('outlined', 'primary', actionIcons.retry, 'actions.retry'),
  duplicate: spec('tonal', 'primary', actionIcons.duplicate, 'actions.duplicate'),
  preview: spec('tonal', 'primary', actionIcons.preview, 'actions.preview'),
  more: spec('text', 'secondary', actionIcons.more, 'actions.more'),
} as const satisfies Record<string, ActionSpec>

export type TaraAction = keyof typeof actionMap

export interface TaraActionMenuItem {
  key?: string
  title: string
  icon?: string
  color?: string
  danger?: boolean
  disabled?: boolean
  loading?: boolean
  divider?: boolean
  testId?: string
  onClick?: () => void | Promise<void>
  to?: string | Record<string, unknown>
}
