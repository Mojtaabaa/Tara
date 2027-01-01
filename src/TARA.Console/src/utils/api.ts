import { ofetch } from 'ofetch'
import { serialize } from 'cookie-es'

const AUTH_COOKIE_NAMES = ['accessToken', 'userRole', 'userName'] as const

function clearSessionCookies() {
  if (typeof document === 'undefined')
    return
  for (const name of AUTH_COOKIE_NAMES) {
    document.cookie = serialize(name, '', { path: '/', maxAge: -1, sameSite: 'lax' })
  }
}

function redirectToLogin() {
  if (typeof window === 'undefined')
    return
  if (window.location.pathname.startsWith('/login'))
    return
  const redirect = `${window.location.pathname}${window.location.search}`
  window.location.assign(`/login?redirect=${encodeURIComponent(redirect)}`)
}

function readAccessToken(): string | null {
  if (typeof document === 'undefined')
    return null
  const prefix = 'accessToken='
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

function correlationId() {
  if (typeof crypto !== 'undefined' && 'randomUUID' in crypto)
    return crypto.randomUUID()
  return `c-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 10)}`
}

function stableQuery(query: unknown): string {
  if (!query)
    return ''
  if (typeof query === 'string')
    return query
  if (typeof query !== 'object')
    return String(query)
  return Object.entries(query as Record<string, unknown>)
    .filter(([, value]) => value !== undefined && value !== null)
    .sort(([a], [b]) => a.localeCompare(b))
    .map(([key, value]) => `${encodeURIComponent(key)}=${encodeURIComponent(String(value))}`)
    .join('&')
}

const rawApi = ofetch.create({
  baseURL: import.meta.env.VITE_API_BASE_URL || '/api/v1',
  // Do not silently replay mutations; safe GET retries are opt-in via withApiRetry/useAsyncData.
  retry: 0,
  timeout: 60_000,
  async onRequest({ options }) {
    const headers = options.headers as Headers
    if (!headers.has('X-Correlation-Id'))
      headers.set('X-Correlation-Id', correlationId())

    const accessToken = useCookie('accessToken').value
    if (accessToken && !headers.has('Authorization'))
      headers.set('Authorization', `Bearer ${accessToken}`)
  },
  onResponseError({ request, response }) {
    const url = typeof request === 'string' ? request : request.url
    // Expired/revoked console session: clear local cookies and return to login once.
    // Auth endpoints (invalid credentials, OIDC callbacks) handle their own errors.
    if (response.status === 401 && !url.includes('/auth/')) {
      clearSessionCookies()
      redirectToLogin()
    }
  },
})

/**
 * Deduplicate identical concurrent safe GET requests while keeping fresh reads on demand.
 * Requests with explicit AbortSignal are never shared so callers keep independent cancellation.
 */
const inflightGets = new Map<string, Promise<unknown>>()

function getDedupeKey(url: string, options: Record<string, unknown>): string | null {
  const method = String(options.method ?? 'GET').toUpperCase()
  if ((method !== 'GET' && method !== 'HEAD') || options.signal || options.body)
    return null
  const query = stableQuery(options.query)
  const token = readAccessToken() ?? ''
  const responseType = String(options.responseType ?? 'json')
  return `${method}|${url}|${query}|${responseType}|${token}`
}

export const $api = new Proxy(rawApi, {
  apply(target, thisArg, args) {
    const [url, options] = args as [string, Record<string, unknown> | undefined]
    const opts = options ?? {}
    const key = getDedupeKey(String(url), opts)
    if (!key)
      return Reflect.apply(target, thisArg, args)

    const existing = inflightGets.get(key)
    if (existing)
      return existing

    const promise = Promise.resolve(Reflect.apply(target, thisArg, args)).finally(() => {
      if (inflightGets.get(key) === promise)
        inflightGets.delete(key)
    })
    inflightGets.set(key, promise)
    return promise
  },
}) as typeof rawApi

interface RetryOptions {
  maxRetries?: number
  baseDelayMs?: number
  maxDelayMs?: number
  signal?: AbortSignal
}

function retryAfterMs(error: unknown): number | null {
  const response = (error as { response?: { headers?: { get?: (name: string) => string | null } } })?.response
  const header = response?.headers?.get?.('retry-after')
  if (!header)
    return null
  const seconds = Number(header)
  if (Number.isFinite(seconds))
    return Math.max(0, seconds * 1000)
  const date = Date.parse(header)
  return Number.isNaN(date) ? null : Math.max(0, date - Date.now())
}

function isRetryableError(error: unknown): boolean {
  if (!error || typeof error !== 'object')
    return false
  const status = (error as { statusCode?: number; status?: number }).statusCode
    ?? (error as { status?: number }).status
    ?? (error as { response?: { status?: number } }).response?.status
  if (status === undefined)
    return true // network/timeout error
  return status === 429 || status >= 500
}

/** Controlled retry for idempotent operations (GET/HEAD) with exponential backoff, jitter and Retry-After. */
export async function withApiRetry<T>(
  operation: () => Promise<T>,
  options: RetryOptions & { maxRetries?: number } = {},
): Promise<T> {
  const maxRetries = options.maxRetries ?? 1
  const baseDelay = options.baseDelayMs ?? 300
  const maxDelay = options.maxDelayMs ?? 4000
  for (let attempt = 0; ; attempt++) {
    try {
      return await operation()
    }
    catch (error) {
      if (options.signal?.aborted || attempt >= maxRetries || !isRetryableError(error))
        throw error
      const retryAfter = retryAfterMs(error)
      const backoff = Math.min(maxDelay, baseDelay * 2 ** attempt)
      const jitter = Math.floor(Math.random() * Math.max(1, backoff * 0.3))
      const delay = retryAfter ?? backoff + jitter
      await new Promise<void>((resolve, reject) => {
        const timer = setTimeout(resolve, delay)
        options.signal?.addEventListener('abort', () => {
          clearTimeout(timer)
          reject(options.signal?.reason ?? new DOMException('Aborted', 'AbortError'))
        }, { once: true })
      })
    }
  }
}
