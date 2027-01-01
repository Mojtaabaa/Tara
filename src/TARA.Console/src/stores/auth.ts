import { defineStore } from 'pinia'
import { serialize } from 'cookie-es'
import { clearAsyncDataCache } from '@/composables/useAsyncData'

const ACCESS_TOKEN = 'accessToken'
const USER_ROLE = 'userRole'
const USER_NAME = 'userName'
const REMEMBER_DAYS = 30

function readCookie(name: string): string | null {
  if (typeof document === 'undefined')
    return null
  const prefix = `${name}=`
  const part = document.cookie.split('; ').find(item => item.startsWith(prefix))
  if (!part)
    return null
  try {
    return decodeURIComponent(part.slice(prefix.length))
  }
  catch {
    return part.slice(prefix.length)
  }
}

function writeCookie(name: string, value: string | null, remember: boolean) {
  if (typeof document === 'undefined')
    return
  if (value === null || value === '') {
    document.cookie = serialize(name, '', { path: '/', maxAge: -1, sameSite: 'lax' })
    return
  }
  document.cookie = serialize(name, value, {
    path: '/',
    sameSite: 'lax',
    secure: window.location.protocol === 'https:',
    ...(remember ? { maxAge: 60 * 60 * 24 * REMEMBER_DAYS } : {}),
  })
}

export const useAuthStore = defineStore('tara-auth', () => {
  const accessToken = ref<string | null>(readCookie(ACCESS_TOKEN))
  const userRole = ref<string | null>(readCookie(USER_ROLE))
  const userName = ref<string | null>(readCookie(USER_NAME))

  const isAuthenticated = computed(() => !!accessToken.value)
  const isAdmin = computed(() => userRole.value === 'Admin')
  const isViewer = computed(() => userRole.value === 'Viewer')
  const isTenantOperator = computed(() => userRole.value === 'TenantOperator')
  const canManageGateway = computed(() => isAdmin.value || isTenantOperator.value)
  const canManageLinksAll = computed(() => ['LinkAdministrator', 'LinkManager'].includes(userRole.value ?? ''))

  function setSession(token: string, role: string, displayName: string, remember = true) {
    clearAsyncDataCache()
    accessToken.value = token
    userRole.value = role
    userName.value = displayName
    writeCookie(ACCESS_TOKEN, token, remember)
    writeCookie(USER_ROLE, role, remember)
    writeCookie(USER_NAME, displayName, remember)
  }

  function clearSession() {
    clearAsyncDataCache()
    accessToken.value = null
    userRole.value = null
    userName.value = null
    writeCookie(ACCESS_TOKEN, null, false)
    writeCookie(USER_ROLE, null, false)
    writeCookie(USER_NAME, null, false)
  }

  return {
    accessToken,
    userRole,
    userName,
    isAuthenticated,
    isAdmin,
    isViewer,
    isTenantOperator,
    canManageGateway,
    canManageLinksAll,
    setSession,
    clearSession,
  }
})
