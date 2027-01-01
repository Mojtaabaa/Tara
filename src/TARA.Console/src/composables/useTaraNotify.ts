export type TaraNotifyType = 'success' | 'error' | 'warning' | 'info' | 'progress'

export interface TaraNotifyAction {
  label: string
  onClick: () => void | Promise<void>
}

export interface TaraNotification {
  id: number
  type: TaraNotifyType
  message: string
  title?: string
  timeout: number
  dismissible: boolean
  action?: TaraNotifyAction
}

export interface TaraNotifyOptions {
  title?: string
  timeout?: number
  dismissible?: boolean
  action?: TaraNotifyAction
  dedupeKey?: string
}

const notifications = ref<TaraNotification[]>([])
const timers = new Map<number, ReturnType<typeof setTimeout>>()
const dedupe = new Map<string, number>()
let nextId = 1

function dismiss(id: number) {
  const timer = timers.get(id)
  if (timer)
    clearTimeout(timer)
  timers.delete(id)
  notifications.value = notifications.value.filter(item => item.id !== id)
  for (const [key, value] of dedupe.entries()) {
    if (value === id)
      dedupe.delete(key)
  }
}

function push(type: TaraNotifyType, message: string, options: TaraNotifyOptions = {}) {
  const key = options.dedupeKey ?? (options.title ? `${type}:${options.title}:${message}` : `${type}:${message}`)
  const existing = dedupe.get(key)
  if (existing !== undefined) {
    const current = notifications.value.find(item => item.id === existing)
    if (current) {
      current.message = message
      return existing
    }
  }
  const timeout = options.timeout ?? (type === 'error' ? 8000 : type === 'progress' ? 0 : 4500)
  const item: TaraNotification = {
    id: nextId++,
    type,
    message,
    title: options.title,
    timeout,
    dismissible: options.dismissible ?? true,
    action: options.action,
  }
  notifications.value = [...notifications.value, item]
  dedupe.set(key, item.id)
  if (notifications.value.length > 5)
    dismiss(notifications.value[0].id)
  if (timeout > 0) {
    timers.set(item.id, setTimeout(() => dismiss(item.id), timeout))
  }
  return item.id
}

export function useTaraNotify() {
  return {
    notifications,
    dismiss,
    clear: () => {
      for (const item of [...notifications.value])
        dismiss(item.id)
    },
    success: (message: string, options?: TaraNotifyOptions) => push('success', message, options),
    error: (message: string, options?: TaraNotifyOptions) => push('error', message, options),
    warning: (message: string, options?: TaraNotifyOptions) => push('warning', message, options),
    info: (message: string, options?: TaraNotifyOptions) => push('info', message, options),
    progress: (message: string, options?: TaraNotifyOptions) => push('progress', message, options),
  }
}
