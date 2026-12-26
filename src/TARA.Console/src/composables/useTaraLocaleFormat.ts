/** Locale-aware date/time formatting for console tables and alerts. */
export function useTaraLocaleFormat() {
  const { locale } = useI18n()

  function resolveLocale() {
    return locale.value === 'fa' ? 'fa-IR' : locale.value === 'en' ? 'en-US' : locale.value
  }

  function formatDateTime(value: string | Date | number) {
    return new Date(value).toLocaleString(resolveLocale())
  }

  return { formatDateTime }
}