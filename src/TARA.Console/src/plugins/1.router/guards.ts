import type { Router } from 'vue-router'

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

export function setupAuthGuards(router: Router) {
  router.beforeEach(to => {
    if (to.meta.public)
      return true

    const token = useCookie('accessToken').value
    if (!token)
      return { name: 'login', query: { redirect: to.fullPath } }

    if (to.meta.requiresAdmin && readCookie('userRole') !== 'Admin')
      return { name: 'root' }

    return true
  })
}