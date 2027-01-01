import { defineStore } from 'pinia'
import {
  USER_GUIDE_SCENARIO_CUSTOMER_URL,
  USER_GUIDE_URL,
  USER_GUIDE_VIEWER_URL,
} from '@/constants/userGuide'

const STORAGE_KEY = 'tara-console-inbox-v1'
const WELCOME_SEEN_PREFIX = 'tara-welcome-v1:'

export interface TaraInboxNotification {
  id: number
  title: string
  subtitle: string
  time: string
  color?: string
  isSeen: boolean
  icon: string
  href?: string
  routeName?: string
  kind?: 'welcome'
}

function nextId(): number {
  return Date.now() + Math.floor(Math.random() * 1000)
}

export const useTaraInboxStore = defineStore('tara-inbox', () => {
  const notifications = ref<TaraInboxNotification[]>([])

  function hydrate() {
    if (typeof localStorage === 'undefined')
      return
    try {
      const raw = localStorage.getItem(STORAGE_KEY)
      if (raw)
        notifications.value = JSON.parse(raw) as TaraInboxNotification[]
    }
    catch {
      notifications.value = []
    }
  }

  function persist() {
    if (typeof localStorage === 'undefined')
      return
    localStorage.setItem(STORAGE_KEY, JSON.stringify(notifications.value))
  }

  function add(item: Omit<TaraInboxNotification, 'id'> & { id?: number }) {
    const entry: TaraInboxNotification = { ...item, id: item.id ?? nextId() }
    notifications.value = [entry, ...notifications.value].slice(0, 30)
    persist()
  }

  function remove(id: number) {
    notifications.value = notifications.value.filter(n => n.id !== id)
    persist()
  }

  function markRead(ids: number[]) {
    notifications.value.forEach((n) => {
      if (ids.includes(n.id))
        n.isSeen = true
    })
    persist()
  }

  function markUnread(ids: number[]) {
    notifications.value.forEach((n) => {
      if (ids.includes(n.id))
        n.isSeen = false
    })
    persist()
  }

  const unreadCount = computed(() => notifications.value.filter(n => !n.isSeen).length)

  const welcomeUnread = computed(() =>
    notifications.value.find(n => n.kind === 'welcome' && !n.isSeen) ?? null,
  )

  /** @deprecated alias */
  const oidcWelcomeUnread = welcomeUnread

  function welcomeGuideHref(role: string) {
    if (role === 'Admin')
      return USER_GUIDE_SCENARIO_CUSTOMER_URL
    if (role === 'TenantOperator')
      return `${USER_GUIDE_URL}#scenario-viewer-menu`
    return USER_GUIDE_VIEWER_URL
  }

  function welcomeCopy(
    t: (key: string, ...args: unknown[]) => string,
    role: string,
  ): { title: string, subtitle: string } {
    if (role === 'Admin') {
      return {
        title: t('inbox.oidcAdminTitle'),
        subtitle: t('inbox.oidcAdminSubtitle'),
      }
    }
    if (role === 'TenantOperator') {
      return {
        title: t('inbox.tenantTitle'),
        subtitle: t('inbox.tenantSubtitle'),
      }
    }
    return {
      title: t('inbox.oidcViewerTitle'),
      subtitle: t('inbox.oidcViewerSubtitle'),
    }
  }

  /**
   * One-time welcome + role guide after first login on this browser (OIDC or password).
   */
  function maybeEnqueueWelcome(
    t: (key: string, ...args: unknown[]) => string,
    displayName: string,
    role: string,
  ) {
    const seenKey = `${WELCOME_SEEN_PREFIX}${displayName}:${role}`
    if (typeof localStorage !== 'undefined' && localStorage.getItem(seenKey))
      return
    if (typeof localStorage !== 'undefined')
      localStorage.setItem(seenKey, '1')

    const copy = welcomeCopy(t, role)
    add({
      kind: 'welcome',
      icon: role === 'Admin' ? 'ri-map-pin-line' : 'ri-eye-line',
      title: copy.title,
      subtitle: copy.subtitle,
      time: t('inbox.justNow'),
      isSeen: false,
      color: 'primary',
      href: welcomeGuideHref(role),
    })

    add({
      icon: 'ri-book-open-line',
      title: t('inbox.fullGuideTitle'),
      subtitle: t('inbox.fullGuideSubtitle'),
      time: t('inbox.justNow'),
      isSeen: false,
      color: 'info',
      href: USER_GUIDE_URL,
    })
  }

  function maybeEnqueueOidcFirstLogin(
    t: (key: string, ...args: unknown[]) => string,
    displayName: string,
    role: string,
  ) {
    maybeEnqueueWelcome(t, displayName, role)
  }

  function dismissWelcomeOnHome() {
    const welcome = welcomeUnread.value
    if (welcome)
      markRead([welcome.id])
  }

  function dismissOidcWelcomeOnHome() {
    dismissWelcomeOnHome()
  }

  return {
    notifications,
    unreadCount,
    welcomeUnread,
    oidcWelcomeUnread,
    hydrate,
    add,
    remove,
    markRead,
    markUnread,
    maybeEnqueueWelcome,
    maybeEnqueueOidcFirstLogin,
    dismissWelcomeOnHome,
    dismissOidcWelcomeOnHome,
  }
})