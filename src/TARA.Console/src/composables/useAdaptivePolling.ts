export interface AdaptivePollingOptions {
  /** Base interval, or a getter for context-dependent intervals (e.g. faster while work is active). */
  intervalMs: number | (() => number)
  /** Optional condition; polling pauses while false without stopping the observer. */
  enabled?: () => boolean
  maxBackoffMs?: number
  immediate?: boolean
}

/**
 * Visibility-aware adaptive polling:
 * - pauses while the browser tab is hidden
 * - runs immediately on return to the tab (when enabled)
 * - prevents overlapping executions
 * - backs off exponentially after errors
 */
export function useAdaptivePolling(task: () => Promise<void | boolean>, options: AdaptivePollingOptions) {
  let timer: ReturnType<typeof setTimeout> | null = null
  let running = false
  let stopped = false
  let failures = 0

  const isVisible = () => typeof document === 'undefined' || document.visibilityState === 'visible'
  const isEnabled = () => options.enabled?.() !== false
  const baseInterval = () => typeof options.intervalMs === 'function' ? options.intervalMs() : options.intervalMs

  function clearTimer() {
    if (timer) {
      clearTimeout(timer)
      timer = null
    }
  }

  function nextDelay() {
    const interval = baseInterval()
    if (failures === 0)
      return interval
    const maxBackoff = options.maxBackoffMs ?? Math.max(interval * 8, 30_000)
    return Math.min(maxBackoff, interval * 2 ** failures)
  }

  function schedule() {
    clearTimer()
    if (stopped || !isVisible() || !isEnabled())
      return
    timer = setTimeout(run, nextDelay())
  }

  async function run() {
    if (stopped || running || !isVisible() || !isEnabled()) {
      schedule()
      return
    }
    running = true
    try {
      const result = await task()
      failures = result === false ? Math.min(failures + 1, 6) : 0
    }
    catch {
      failures = Math.min(failures + 1, 6)
    }
    finally {
      running = false
      schedule()
    }
  }

  function onVisibilityChange() {
    if (isVisible()) {
      if (!running)
        void run()
    }
    else {
      clearTimer()
    }
  }

  function start() {
    stopped = false
    failures = 0
    if (typeof document !== 'undefined')
      document.addEventListener('visibilitychange', onVisibilityChange)
    if (!isVisible())
      return
    if (options.immediate) {
      void run()
    }
    else {
      schedule()
    }
  }

  function stop() {
    stopped = true
    clearTimer()
    if (typeof document !== 'undefined')
      document.removeEventListener('visibilitychange', onVisibilityChange)
  }

  function trigger() {
    if (!running)
      void run()
  }

  watch(
    () => options.enabled?.() !== false,
    (enabled) => {
      if (stopped)
        return
      if (!enabled) {
        clearTimer()
        return
      }
      if (isVisible() && !running) {
        if (options.immediate)
          void run()
        else
          schedule()
      }
    },
  )

  onMounted(start)
  onBeforeUnmount(stop)

  return { start, stop, trigger, isRunning: () => running }
}
