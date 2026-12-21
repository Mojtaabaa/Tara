import type { Router } from 'vue-router'

export function setupAuthGuards(router: Router) {
  router.beforeEach(to => {
    if (to.meta.public)
      return true

    const token = useCookie('accessToken').value
    if (!token)
      return { name: 'login', query: { redirect: to.fullPath } }

    return true
  })
}