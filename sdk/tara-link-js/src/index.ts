// TARA Link JavaScript/TypeScript SDK — intended for server-side (Node.js/BFF) usage only.
// Machine-to-machine API consumer secrets must never be embedded in browser bundles.

export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  total: number
}

export interface TaraLinkClientOptions {
  baseUrl: string
  /** Preferred for service accounts: returns X-Tara-Api-Key consumer secret. Never log or bundle this value. */
  apiKeyProvider?: (signal?: AbortSignal) => string | Promise<string>
  /** Alternative for user-delegated / OAuth tokens. */
  tokenProvider?: (signal?: AbortSignal) => string | Promise<string>
  defaultHeaders?: Record<string, string>
  timeoutMs?: number
  maxRetries?: number
  fetchImpl?: typeof fetch
}

export class TaraLinkApiError extends Error {
  status: number
  code?: string
  traceId?: string
  errors: Record<string, string[]>

  constructor(status: number, message: string, code?: string, traceId?: string, errors: Record<string, string[]> = {}) {
    super(message)
    this.name = 'TaraLinkApiError'
    this.status = status
    this.code = code
    this.traceId = traceId
    this.errors = errors
  }
}

export interface RequestOptions {
  method?: string
  body?: unknown
  headers?: Record<string, string>
  ifMatch?: string
  idempotencyKey?: string
  correlationId?: string
  signal?: AbortSignal
}

export class TaraLinkClient {
  private readonly options: Required<Pick<TaraLinkClientOptions, 'baseUrl' | 'timeoutMs' | 'maxRetries'>> & TaraLinkClientOptions
  private readonly fetchImpl: typeof fetch

  constructor(options: TaraLinkClientOptions) {
    if (!options.baseUrl) throw new Error('baseUrl is required')
    this.options = {
      ...options,
      baseUrl: options.baseUrl.replace(/\/+$/, ''),
      timeoutMs: options.timeoutMs ?? 30_000,
      maxRetries: options.maxRetries ?? 1,
    }
    this.fetchImpl = options.fetchImpl ?? fetch
  }

  async request<T>(path: string, options: RequestOptions = {}): Promise<T> {
    const method = (options.method ?? 'GET').toUpperCase()
    const safeRetry = method === 'GET' || Boolean(options.idempotencyKey)
    const attempts = safeRetry ? this.options.maxRetries + 1 : 1
    for (let attempt = 1; ; attempt++) {
      if (options.signal?.aborted) {
        const aborted = new Error('The operation was aborted.')
        aborted.name = 'AbortError'
        throw aborted
      }
      const controller = new AbortController()
      const timeout = setTimeout(() => controller.abort(), this.options.timeoutMs)
      const onAbort = () => controller.abort()
      options.signal?.addEventListener('abort', onAbort, { once: true })
      if (options.signal?.aborted) controller.abort()
      try {
        const headers: Record<string, string> = {
          accept: 'application/json',
          ...(this.options.defaultHeaders ?? {}),
          ...(options.headers ?? {}),
        }
        if (options.body !== undefined) headers['content-type'] = 'application/json'
        if (options.ifMatch) headers['if-match'] = options.ifMatch
        if (options.idempotencyKey) headers['idempotency-key'] = options.idempotencyKey
        headers['x-correlation-id'] = options.correlationId ?? crypto.randomUUID()
        if (this.options.apiKeyProvider) {
          const key = await this.options.apiKeyProvider(options.signal)
          if (key) headers['x-tara-api-key'] = key
        } else if (this.options.tokenProvider) {
          const token = await this.options.tokenProvider(options.signal)
          if (token) headers.authorization = `Bearer ${token}`
        }
        const response = await this.fetchImpl(`${this.options.baseUrl}${path}`, {
          method,
          headers,
          body: options.body === undefined ? undefined : JSON.stringify(options.body),
          signal: controller.signal,
          redirect: 'manual',
        })
        if (!response.ok) {
          if ((response.status === 429 || response.status >= 500) && attempt < attempts) {
            await delay(this.backoff(attempt))
            continue
          }
          throw await this.mapError(response)
        }
        if (response.status === 204) return undefined as T
        return await response.json() as T
      } catch (error) {
        if (error instanceof TaraLinkApiError) throw error
        if (attempt < attempts && !controller.signal.aborted) {
          await delay(this.backoff(attempt))
          continue
        }
        throw error
      } finally {
        clearTimeout(timeout)
        options.signal?.removeEventListener('abort', onAbort)
      }
    }
  }

  private backoff(attempt: number) {
    return Math.min(30_000, 200 * 2 ** (attempt - 1) * (0.8 + Math.random() * 0.4))
  }

  private async mapError(response: Response): Promise<TaraLinkApiError> {
    let title = `TARA Link API HTTP ${response.status}`
    let code: string | undefined
    let traceId: string | undefined
    let errors: Record<string, string[]> = {}
    try {
      const body = await response.json() as { title?: string; detail?: string; code?: string; traceId?: string; errors?: Record<string, string[] | string> }
      title = body.detail || body.title || title
      code = body.code
      traceId = body.traceId
      if (body.errors) {
        errors = Object.fromEntries(Object.entries(body.errors).map(([k, v]) => [k, Array.isArray(v) ? v : [String(v)]]))
      }
    } catch { /* non-JSON error */ }
    return new TaraLinkApiError(response.status, title, code, traceId, errors)
  }

  // Links
  getLinks(environmentId: string, page = 1, pageSize = 20, signal?: AbortSignal) {
    return this.request<PagedResult<Record<string, unknown>>>(`/api/v1/environments/${environmentId}/links?page=${page}&pageSize=${pageSize}`, { signal })
  }
  createLink(environmentId: string, body: Record<string, unknown>, idempotencyKey?: string, signal?: AbortSignal) {
    return this.request<Record<string, unknown>>(`/api/v1/environments/${environmentId}/links`, { method: 'POST', body, idempotencyKey, signal })
  }
  updateLink(environmentId: string, linkId: string, body: Record<string, unknown>, ifMatch: string, signal?: AbortSignal) {
    return this.request<Record<string, unknown>>(`/api/v1/environments/${environmentId}/links/${linkId}`, { method: 'PUT', body, ifMatch, signal })
  }
  disableLink(environmentId: string, linkId: string, ifMatch: string, signal?: AbortSignal) {
    return this.request<Record<string, unknown>>(`/api/v1/environments/${environmentId}/links/${linkId}/disable`, { method: 'POST', ifMatch, signal })
  }
  getDomains(environmentId: string, signal?: AbortSignal) {
    return this.request<Array<Record<string, unknown>>>(`/api/v1/environments/${environmentId}/link-domains`, { signal })
  }
  getLinkAnalytics(environmentId: string, linkId: string, fromUtc?: string, toUtc?: string, signal?: AbortSignal) {
    const q = new URLSearchParams()
    if (fromUtc) q.set('fromUtc', fromUtc)
    if (toUtc) q.set('toUtc', toUtc)
    return this.request<Record<string, unknown>>(`/api/v1/environments/${environmentId}/links/${linkId}/analytics?${q}`, { signal })
  }

  // Campaigns / UTM / conversions
  getCampaigns(environmentId: string, signal?: AbortSignal) {
    return this.request<Array<Record<string, unknown>>>(`/api/v1/environments/${environmentId}/link-campaigns`, { signal })
  }
  createCampaign(environmentId: string, body: Record<string, unknown>, signal?: AbortSignal) {
    return this.request<Record<string, unknown>>(`/api/v1/environments/${environmentId}/link-campaigns`, { method: 'POST', body, signal })
  }
  previewUtm(environmentId: string, body: Record<string, unknown>, signal?: AbortSignal) {
    return this.request<Record<string, unknown>>(`/api/v1/environments/${environmentId}/link-campaigns/utm/preview`, { method: 'POST', body, signal })
  }
  recordConversion(environmentId: string, body: Record<string, unknown>, idempotencyKey?: string, signal?: AbortSignal) {
    return this.request<Record<string, unknown>>(`/api/v1/environments/${environmentId}/link-conversions`, { method: 'POST', body, idempotencyKey, signal })
  }

  // Webhooks / developer info
  getWebhooks(environmentId: string, signal?: AbortSignal) {
    return this.request<Array<Record<string, unknown>>>(`/api/v1/environments/${environmentId}/link-webhooks`, { signal })
  }
  createWebhook(environmentId: string, body: Record<string, unknown>, signal?: AbortSignal) {
    return this.request<{ subscription: Record<string, unknown>; secret: string }>(`/api/v1/environments/${environmentId}/link-webhooks`, { method: 'POST', body, signal })
  }
  getWebhookDeliveries(environmentId: string, subscriptionId?: string, status?: string, signal?: AbortSignal) {
    const q = new URLSearchParams()
    if (subscriptionId) q.set('subscriptionId', subscriptionId)
    if (status) q.set('status', status)
    return this.request<Array<Record<string, unknown>>>(`/api/v1/environments/${environmentId}/link-webhooks/deliveries?${q}`, { signal })
  }
  retryWebhookDelivery(environmentId: string, deliveryId: string, signal?: AbortSignal) {
    return this.request<Record<string, unknown>>(`/api/v1/environments/${environmentId}/link-webhooks/deliveries/${deliveryId}/retry`, { method: 'POST', signal })
  }
  getDeveloperInfo(environmentId: string, signal?: AbortSignal) {
    return this.request<Record<string, unknown>>(`/api/v1/environments/${environmentId}/link-enterprise/info`, { signal })
  }
}

function delay(ms: number) {
  return new Promise(resolve => setTimeout(resolve, ms))
}
