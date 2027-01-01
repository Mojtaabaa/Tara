import type { MaybeRefOrGetter } from 'vue'
import { withApiRetry } from '@/utils/api'

interface CacheEntry {
  data: unknown
  updatedAt: number
  ttl: number
}

export interface UseAsyncDataOptions<T> {
  initialValue?: T | null
  /** In-memory client cache TTL. 0 disables caching (default). */
  cacheTtlMs?: number
  /** When true (default), stale cache is shown while refreshing in background. */
  staleWhileRevalidate?: boolean
  /** Retries for safe/idempotent loaders (default 1). */
  retry?: number
  immediate?: boolean
  keepPreviousData?: boolean
}

const cache = new Map<string, CacheEntry>()
const inflight = new Map<string, Promise<unknown>>()

/** Clear client cache/inflight entries on login/logout/user switch to avoid stale cross-user data. */
export function clearAsyncDataCache() {
  cache.clear()
  inflight.clear()
}

export function useAsyncData<T>(
  key: MaybeRefOrGetter<string | null | undefined>,
  fetcher: (context: { signal: AbortSignal }) => Promise<T>,
  options: UseAsyncDataOptions<T> = {},
) {
  const data = ref<T | null>((options.initialValue ?? null) as T | null) as Ref<T | null>
  const error = ref<unknown>(null)
  const loading = ref(false)
  const refreshing = ref(false)
  const lastUpdated = ref<number | null>(null)
  const cacheHit = ref(false)

  let controller: AbortController | null = null
  let sequence = 0
  let disposed = false
  let lastKey = ''

  const resolveKey = () => {
    const value = typeof key === 'function' ? key() : unref(key)
    return value ?? ''
  }

  function cancel() {
    sequence++
    controller?.abort()
    controller = null
    loading.value = false
    refreshing.value = false
  }

  async function execute(executeOptions: { force?: boolean; silent?: boolean } = {}) {
    const currentKey = resolveKey()
    if (!currentKey || disposed) {
      data.value = null
      return null
    }

    const seq = ++sequence
    controller?.abort()
    const ctrl = new AbortController()
    controller = ctrl
    const now = Date.now()
    const cached = cache.get(currentKey)
    cacheHit.value = false
    const keyChanged = currentKey !== lastKey
    lastKey = currentKey

    if (!executeOptions.force && cached) {
      data.value = cached.data as T
      lastUpdated.value = cached.updatedAt
      cacheHit.value = true
      if (cached.ttl > 0 && now - cached.updatedAt < cached.ttl) {
        error.value = null
        loading.value = false
        refreshing.value = false
        return cached.data as T
      }
      if (options.staleWhileRevalidate !== false)
        refreshing.value = true
    }
    else if (keyChanged) {
      // Never show data belonging to a previous environment/scope while a new key loads.
      data.value = (options.initialValue ?? null) as T | null
      lastUpdated.value = null
      error.value = null
    }

    const hasData = data.value !== null && data.value !== undefined
    if (hasData)
      refreshing.value = true
    else
      loading.value = true
    if (!options.keepPreviousData && !cacheHit.value)
      error.value = null

    const pending = inflight.get(currentKey) as Promise<T> | undefined
    const run = async () => {
      try {
        const result = await withApiRetry(
          () => fetcher({ signal: ctrl.signal }),
          { maxRetries: options.retry ?? 1, signal: ctrl.signal },
        )
        if (seq !== sequence || disposed)
          return result
        data.value = result
        error.value = null
        lastUpdated.value = Date.now()
        if (options.cacheTtlMs && options.cacheTtlMs > 0) {
          cache.set(currentKey, {
            data: result,
            updatedAt: lastUpdated.value,
            ttl: options.cacheTtlMs,
          })
        }
        return result
      }
      catch (err) {
        if (seq === sequence && !ctrl.signal.aborted)
          error.value = err
        return null
      }
      finally {
        if (seq === sequence) {
          loading.value = false
          refreshing.value = false
        }
      }
    }

    let request: Promise<T>
    if (pending && !executeOptions.force) {
      request = pending
    }
    else {
      request = run() as Promise<T>
      inflight.set(currentKey, request)
    }

    try {
      return await request
    }
    finally {
      if (inflight.get(currentKey) === request)
        inflight.delete(currentKey)
    }
  }

  if (options.immediate !== false) {
    watch(
      () => resolveKey(),
      (value) => {
        if (value)
          void execute()
      },
      { immediate: true },
    )
  }

  onScopeDispose(() => {
    disposed = true
    cancel()
  })

  return {
    data,
    error,
    loading,
    refreshing,
    lastUpdated,
    cacheHit,
    execute,
    refresh: () => execute({ force: true }),
    cancel,
  }
}
