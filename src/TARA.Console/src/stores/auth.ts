import { defineStore } from 'pinia'

export const useAuthStore = defineStore('tara-auth', () => {
  const accessToken = useCookie<string | null>('accessToken')
  const userRole = useCookie<string | null>('userRole')
  const userName = useCookie<string | null>('userName')

  const isAuthenticated = computed(() => !!accessToken.value)
  const isAdmin = computed(() => userRole.value === 'Admin')

  function setSession(token: string, role: string, displayName: string) {
    accessToken.value = token
    userRole.value = role
    userName.value = displayName
  }

  function clearSession() {
    accessToken.value = null
    userRole.value = null
    userName.value = null
  }

  return {
    accessToken,
    userRole,
    userName,
    isAuthenticated,
    isAdmin,
    setSession,
    clearSession,
  }
})