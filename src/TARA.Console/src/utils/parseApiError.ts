/** Normalizes ofetch / ASP.NET Problem+JSON bodies for console alerts. */
export function parseApiError(e: unknown): string {
  if (e && typeof e === 'object' && 'data' in e) {
    const data = (e as { data?: Record<string, unknown> }).data
    if (data) {
      const errors = data.errors
      if (Array.isArray(errors) && errors.length)
        return `${data.title ?? 'Error'}: ${errors.join('; ')}`
      if (errors && typeof errors === 'object') {
        const parts = Object.entries(errors as Record<string, string[]>)
          .flatMap(([key, msgs]) => msgs.map(m => `${key}: ${m}`))
        if (parts.length)
          return `${data.title ?? 'Validation failed'}: ${parts.join('; ')}`
      }
      if (typeof data.detail === 'string' && data.detail)
        return data.detail
      if (typeof data.title === 'string' && data.title) {
        const deps = data.dependencies
        if (deps && typeof deps === 'object') {
          const parts = Object.entries(deps as Record<string, number>)
            .filter(([, n]) => Number(n) > 0)
            .map(([k, n]) => `${k}: ${n}`)
          if (parts.length)
            return `${data.title} (${parts.join(', ')})`
        }
        return data.title
      }
    }
  }
  if (e && typeof e === 'object' && 'message' in e && typeof (e as Error).message === 'string')
    return (e as Error).message
  return String(e)
}