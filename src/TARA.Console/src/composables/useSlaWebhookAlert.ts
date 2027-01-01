import type { TaraDashboardSnapshot } from '@/composables/useTaraDashboard'
import type { ConsoleSiteSettings } from '@/composables/useConsoleSiteSettings'
import { useDashboardSla } from '@/composables/useDashboardSla'
import { resolveDashboardSla } from '@/composables/useConsoleSiteSettings'

/** Browser fallback when server dispatch is disabled (Admin only). */
export function useSlaWebhookAlert(
  snapshot: Ref<TaraDashboardSnapshot | null>,
  settings: Ref<ConsoleSiteSettings | null | undefined>,
  environmentId: Ref<string | null | undefined>,
  isAdmin: Ref<boolean>,
) {
  const thresholds = computed(() =>
    resolveDashboardSla(settings.value, environmentId.value),
  )
  const sla = useDashboardSla(snapshot, thresholds)
  const critSince = ref<number | null>(null)
  const lastSentKey = ref<string | null>(null)

  const isCrit = computed(() =>
    sla.availabilityLevel.value === 'crit' || sla.latencyLevel.value === 'crit',
  )

  watch([isCrit, snapshot, settings, environmentId], () => {
    const alert = settings.value?.slaAlert
    if (!alert?.enabled || !alert.webhookUrl?.trim() || !environmentId.value) {
      critSince.value = null
      return
    }
    if (isCrit.value) {
      if (critSince.value == null)
        critSince.value = Date.now()
    }
    else {
      critSince.value = null
    }
  })

  async function tick() {
    if (!isAdmin.value || (typeof document !== 'undefined' && document.visibilityState !== 'visible'))
      return
    const alert = settings.value?.slaAlert
    if (alert?.dispatchFromServer !== false)
      return
    const envId = environmentId.value
    if (!alert?.enabled || !alert.webhookUrl?.trim() || !envId || critSince.value == null)
      return
    const minutes = Math.max(1, alert.alertAfterMinutes ?? 5)
    if (Date.now() - critSince.value < minutes * 60_000)
      return
    const storageKey = `tara-sla-webhook:${envId}:${new Date().toISOString().slice(0, 10)}`
    if (sessionStorage.getItem(storageKey) === '1' || lastSentKey.value === storageKey)
      return
    try {
      await fetch(alert.webhookUrl.trim(), {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          source: 'tara-console',
          environmentId: envId,
          availabilityPercent: snapshot.value?.availabilityPercent,
          latencyP95Ms: snapshot.value?.latencyP95Ms,
          atUtc: new Date().toISOString(),
        }),
        mode: 'no-cors',
      })
      sessionStorage.setItem(storageKey, '1')
      lastSentKey.value = storageKey
    }
    catch {
      // webhook delivery is best-effort from the browser
    }
  }

  let timer: ReturnType<typeof setInterval> | undefined
  function startTimer() {
    if (timer || (typeof document !== 'undefined' && document.visibilityState !== 'visible'))
      return
    timer = setInterval(tick, 60_000)
  }
  function stopTimer() {
    if (timer) {
      clearInterval(timer)
      timer = undefined
    }
  }
  function onVisibilityChange() {
    if (document.visibilityState === 'visible') {
      startTimer()
      void tick()
    }
    else {
      stopTimer()
    }
  }
  onMounted(() => {
    document.addEventListener('visibilitychange', onVisibilityChange)
    startTimer()
  })
  onUnmounted(() => {
    document.removeEventListener('visibilitychange', onVisibilityChange)
    stopTimer()
  })
}