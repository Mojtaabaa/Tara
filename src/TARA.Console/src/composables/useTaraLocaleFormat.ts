/** Locale-aware date/time formatting for console tables, alerts and pickers. */
import { formatTaraDate, formatTaraDateTime, formatTaraTime } from '@/utils/taraDate'

export function useTaraLocaleFormat() {
  const { locale } = useI18n()

  function formatDate(value: unknown, options: { long?: boolean } = {}) {
    return formatTaraDate(value, locale.value, options)
  }

  function formatDateTime(value: unknown, options: { seconds?: boolean, long?: boolean } = {}) {
    return formatTaraDateTime(value, locale.value, options)
  }

  function formatTime(value: unknown, options: { seconds?: boolean } = {}) {
    return formatTaraTime(value, locale.value, options)
  }

  return { formatDate, formatDateTime, formatTime }
}
